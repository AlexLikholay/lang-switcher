using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tray;

/// <summary>
/// The tray's view model (ARCHITECTURE §4.2, §10, ticket 091): the icon's look, the tooltip and the menu's texts and
/// commands, from the engine's state, the current layout, the typo hint and the settings. The app's events come on their own
/// threads and are only posted to the UI thread, where everything is read anew, so what the tray shows is always the latest.
/// </summary>
internal sealed class TrayViewModel : ObservableObject, IDisposable
{
    /// <summary>How long the icon flashes for a correction.</summary>
    internal static readonly TimeSpan FlashDuration = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// How often the language is read again while the tray is in the foreground: no change is raised when it gives way to a
    /// window of the same layout.
    /// </summary>
    internal static readonly TimeSpan TrayInForegroundPoll = TimeSpan.FromMilliseconds(250);

    /// <summary>The most of each of a hint's two words the tooltip shows: Windows cuts a tooltip at 127 characters.</summary>
    private const int MaxHintWordLength = 40;

    private readonly ITrayHost _host;
    private readonly Action<Action> _post;
    private readonly CultureInfo _systemCulture;
    private readonly Action _playSound;
    private readonly ITimer _flashEnd;
    private readonly ITimer _trayLeft;
    private string _label = string.Empty;
    private bool _isFlashing;

    /// <summary>Creates the view model on the UI thread; it follows the app until it is disposed.</summary>
    /// <param name="host">The running app.</param>
    /// <param name="post">Runs work on the UI thread, later; called from any thread.</param>
    /// <param name="time">The clock of the flash.</param>
    /// <param name="systemCulture">The system's UI language.</param>
    /// <param name="playSound">Plays the correction sound and returns at once.</param>
    /// <param name="openJournal">Opens the correction journal's window.</param>
    /// <param name="openSettings">Opens the settings window (ticket 093).</param>
    /// <param name="exit">Stops the app.</param>
    internal TrayViewModel(
        ITrayHost host,
        Action<Action> post,
        TimeProvider time,
        CultureInfo systemCulture,
        Action playSound,
        Action openJournal,
        Action openSettings,
        Action exit)
    {
        _host = host;
        _post = post;
        _systemCulture = systemCulture;
        _playSound = playSound;
        _flashEnd = time.CreateTimer(_ => _post(EndFlash), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _trayLeft = time.CreateTimer(_ => _post(Refresh), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        // While no language is enabled the app holds the engine paused (ticket 093): the settings window resumes it.
        TogglePauseCommand = new RelayCommand(TogglePause, () => _host.Settings.EnabledLanguages.Count > 0);
        AddLastWordCommand = new RelayCommand(_host.AddLastWordToDictionary);
        AddSelectionCommand = new RelayCommand(_host.AddSelectionToDictionary);
        OpenJournalCommand = new RelayCommand(openJournal);
        OpenSettingsCommand = new RelayCommand(openSettings);
        ExitCommand = new RelayCommand(exit);

        _host.Changed += OnChanged;
        _host.Corrected += OnCorrected;

        // The icon is added with what is shown first, and Windows keeps that tooltip in the registry: no hint in it (ADR-0046).
        Show(hint: null);
    }

    /// <summary>What the icon shows.</summary>
    public TrayIconLook Look { get; private set => SetProperty(ref field, value); }

    /// <summary>The icon's tooltip.</summary>
    public string ToolTip { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The item that pauses the engine, or resumes a paused one.</summary>
    public string PauseText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The item that adds the last word to the user lexicon.</summary>
    public string AddLastWordText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The item that adds the selected word to the user lexicon.</summary>
    public string AddSelectionText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The correction journal's item.</summary>
    public string JournalText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The settings' item.</summary>
    public string SettingsText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The item that stops the app.</summary>
    public string ExitText { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Pauses the engine, or resumes a paused one.</summary>
    public IRelayCommand TogglePauseCommand { get; }

    /// <summary>Adds the last word to the user lexicon.</summary>
    public IRelayCommand AddLastWordCommand { get; }

    /// <summary>Adds the word selected in the window the user came from to the user lexicon (ticket 115).</summary>
    public IRelayCommand AddSelectionCommand { get; }

    /// <summary>Opens the correction journal's window.</summary>
    public IRelayCommand OpenJournalCommand { get; }

    /// <summary>Opens the settings window.</summary>
    public IRelayCommand OpenSettingsCommand { get; }

    /// <summary>Stops the app.</summary>
    public IRelayCommand ExitCommand { get; }

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        _host.Changed -= OnChanged;
        _host.Corrected -= OnCorrected;
        _flashEnd.Dispose();
        _trayLeft.Dispose();
    }

    /// <summary>The label of a language on the icon: its code in capitals, <c>?</c> for one Windows cannot name.</summary>
    private static string LabelOf(string language) => language == "und" ? "?" : language.ToUpperInvariant();

    private void OnChanged(object? sender, EventArgs e) => _post(Refresh);

    private void OnCorrected(object? sender, EventArgs e) => _post(GiveFeedback);

    private void TogglePause()
    {
        if (_host.State == EngineState.Paused)
        {
            _host.Resume();
        }
        else
        {
            _host.Pause();
        }
    }

    private void Refresh()
    {
        Show(_host.TypoHint);
        TogglePauseCommand.NotifyCanExecuteChanged();
    }

    private void Show(TypoHint? hint)
    {
        EngineState state = _host.State;

        // None between two foreground windows: the last one stays, so that the icon does not blink at every change of window.
        // The tray's own layout is not the user's either: it is shown only before any other is known, and read again until
        // the tray is left. Asked after the language, so that a menu opening in between does not pass for an app.
        string? language = _host.CurrentLanguage;
        bool isTray = _host.IsTrayInForeground;
        if (language is not null && (!isTray || _label.Length == 0))
        {
            _label = LabelOf(language);
        }

        if (isTray)
        {
            _ = _trayLeft.Change(TrayInForegroundPoll, Timeout.InfiniteTimeSpan);
        }
        else
        {
            _host.AdoptCurrentLayout();
        }

        UiTexts texts = UiTexts.For(_host.Settings.UiLanguage, _systemCulture);

        Look = new TrayIconLook(state, _label, _isFlashing, HasHint: hint is not null);
        string status = hint is null ? StatusText(texts, state) : HintText(texts, hint);
        ToolTip = string.Join('\n', texts[TextKey.AppName], status);
        PauseText = texts[state == EngineState.Paused ? TextKey.MenuResume : TextKey.MenuPause];
        AddLastWordText = texts[TextKey.MenuAddLastWord];
        AddSelectionText = texts[TextKey.MenuAddSelection];
        JournalText = texts[TextKey.MenuJournal];
        SettingsText = texts[TextKey.MenuSettings];
        ExitText = texts[TextKey.MenuExit];
    }

    private static string Shorten(string word) => word.Length <= MaxHintWordLength ? word : $"{word[..(MaxHintWordLength - 1)]}…";

    private string HintText(UiTexts texts, TypoHint hint) => _host.Settings.HideHintText || !_host.CanToolTipHoldTypedText
        ? texts[TextKey.TooltipTypoHintWithoutWords]
        : texts.Format(TextKey.TooltipTypoHint, Shorten(hint.AsTyped), Shorten(hint.Suggestion));

    private string StatusText(UiTexts texts, EngineState state) => _label.Length == 0
        ? StateText(texts, state)
        : $"{StateText(texts, state)}\n{texts.Format(TextKey.TooltipLayout, _label)}";

    private string StateText(UiTexts texts, EngineState state) => state switch
    {
        EngineState.Paused => texts[TextKey.StatePaused],
        EngineState.Excluded => texts[TextKey.StateExcluded],
        EngineState.PasswordField => texts[TextKey.StatePasswordField],
        EngineState.Unsupported => texts[TextKey.StateUnsupported],
        EngineState.Degraded when _host.LanguagesWithoutPack is { Count: > 0 } languages =>
            texts.Format(TextKey.StateDegradedNoDictionary, string.Join(", ", languages.Select(LabelOf))),
        EngineState.Degraded => texts[TextKey.StateDegraded],
        _ => texts[TextKey.StateActive],
    };

    private void GiveFeedback()
    {
        FeedbackSettings feedback = _host.Settings.Feedback;
        if (feedback.Flash)
        {
            ShowFlash(isFlashing: true);
            _ = _flashEnd.Change(FlashDuration, Timeout.InfiniteTimeSpan);
        }

        if (feedback.Sound)
        {
            _playSound();
        }
    }

    private void EndFlash() => ShowFlash(isFlashing: false);

    private void ShowFlash(bool isFlashing)
    {
        _isFlashing = isFlashing;
        Look = Look with { IsFlashing = isFlashing };
    }
}
