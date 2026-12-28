using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LangSwitcher.App.Localization;
using LangSwitcher.App.Tray;
using LangSwitcher.Core;

namespace LangSwitcher.App.Hints;

/// <summary>
/// The hint popup (CONTEXT; ADR-0077, ticket 099): shows each typo hint once, by the tray, where the user turned it on, until the
/// hint ends or its time is up. The app's events come on their own threads and are only posted to the UI thread, where the hint is
/// read anew. It holds typed content only while it is shown.
/// </summary>
internal sealed class HintPopup : ObservableObject, IDisposable
{
    /// <summary>How long a hint that stays pending is shown.</summary>
    internal static readonly TimeSpan Duration = TimeSpan.FromSeconds(5);

    private readonly ITrayHost _host;
    private readonly Action<Action> _post;
    private readonly TimeProvider _time;
    private readonly CultureInfo _systemCulture;
    private readonly Func<bool> _isPlaceTaken;
    private TypoHint? _latest;
    private ITimer? _timeIsUp;

    /// <summary>Creates the popup on the UI thread; it follows the app until it is disposed.</summary>
    /// <param name="host">The running app.</param>
    /// <param name="post">Runs work on the UI thread, later; called from any thread.</param>
    /// <param name="time">The clock a hint's time is up by.</param>
    /// <param name="systemCulture">The system's UI language.</param>
    /// <param name="isPlaceTaken">Whether the addition window is open, which comes first.</param>
    internal HintPopup(ITrayHost host, Action<Action> post, TimeProvider time, CultureInfo systemCulture, Func<bool> isPlaceTaken)
    {
        _host = host;
        _post = post;
        _time = time;
        _systemCulture = systemCulture;
        _isPlaceTaken = isPlaceTaken;
        _host.Changed += OnChanged;
    }

    /// <summary>The window's title.</summary>
    public string TitleText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>What the window says; empty while nothing is shown.</summary>
    public string Text { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Whether the window is to be open; a hint in place of another closes it first.</summary>
    public bool IsShown { get; private set => SetProperty(ref field, value); }

    /// <summary>Closes for the addition window; the hint stays on the tray icon.</summary>
    internal void GiveWay() => Hide();

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        _host.Changed -= OnChanged;
        _timeIsUp?.Dispose();
    }

    private void OnChanged(object? sender, EventArgs e) => _post(Refresh);

    private void Refresh()
    {
        TypoHint? hint = _host.TypoHint;

        // Told apart by the object: the engine publishes a new one for each hint, though it may say the same.
        bool isNew = !ReferenceEquals(hint, _latest);
        _latest = hint;
        if (isNew || !_host.Settings.HintPopup)
        {
            Hide();
        }

        if (isNew && hint is not null && _host.Settings.HintPopup && !_isPlaceTaken())
        {
            Show(hint);
        }
    }

    private void Show(TypoHint hint)
    {
        UiTexts texts = UiTexts.For(_host.Settings.UiLanguage, _systemCulture);
        TitleText = texts[TextKey.AppName];
        Text = HintTexts.Of(texts, hint, _host.Settings.HideHintText);
        IsShown = true;
        _timeIsUp = _time.CreateTimer(_ => _post(() => EndTimeOf(hint)), state: null, Duration, Timeout.InfiniteTimeSpan);
    }

    /// <summary>A time that was up before the UI thread took the next hint is not the next one's.</summary>
    private void EndTimeOf(TypoHint hint)
    {
        if (ReferenceEquals(hint, _latest))
        {
            Hide();
        }
    }

    private void Hide()
    {
        _timeIsUp?.Dispose();
        _timeIsUp = null;
        Text = string.Empty;
        IsShown = false;
    }
}
