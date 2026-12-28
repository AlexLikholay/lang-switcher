using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tray;

/// <summary>
/// The running app as the tray sees it (ticket 091): the engine's events, raised on the engine thread, the layout service's,
/// on the thread pool, and the settings store's, on the saving thread, as one <see cref="Changed"/>; the tray reads the rest
/// when it needs it, the typo hint as the engine published it last (ticket 087).
/// </summary>
internal sealed class AppTrayHost : ITrayHost, IDisposable
{
    /// <summary>The class names of Avalonia's windows start so: the tray's menu, the journal and the settings window (tickets 091–093).</summary>
    private const string AvaloniaWindowClass = "Avalonia-";

    /// <summary>
    /// Windows 11 22H2, where Windows keeps no tooltip but the one an icon was first added with: measured on build 26300;
    /// an older Windows may keep the last one in the registry (ADR-0046).
    /// </summary>
    private const int FirstBuildKeepingOnlyTheFirstToolTip = 22621;

    private readonly AppHost _app;
    private readonly Func<IReadOnlyCollection<nint>> _userWindows;
    private readonly UsersWindow _usersWindow = new();
    private volatile TypoHint? _typoHint;

    /// <summary>Follows an app until it is disposed.</summary>
    /// <param name="app">The app.</param>
    /// <param name="userWindows">The handles of the user's windows of the app, as the journal and the settings (tickets 093, 036); read on the UI thread.</param>
    internal AppTrayHost(AppHost app, Func<IReadOnlyCollection<nint>> userWindows)
    {
        _app = app;
        _userWindows = userWindows;
        _app.Engine.StateChanged += OnStateChanged;
        _app.Engine.Corrected += OnCorrected;
        _app.Engine.TypoHintChanged += OnTypoHintChanged;
        _app.Layouts.Changed += OnLayoutChanged;
        _app.Layouts.InstalledChanged += OnInstalledChanged;
        _app.Settings.Changed += OnSettingsChanged;
        _app.Focus.Changed += OnFocusChanged;
        _usersWindow.Note(ForegroundWindow.Read());
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public event EventHandler? Corrected;

    /// <inheritdoc/>
    public EngineState State => _app.State;

    /// <inheritdoc/>
    public string? CurrentLanguage
    {
        get
        {
            LayoutId current = _app.Layouts.Current;
            return _app.Layouts.Installed.FirstOrDefault(layout => layout.Id == current)?.Language;
        }
    }

    /// <inheritdoc/>
    public bool IsTrayInForeground => IsTray(ForegroundWindow.Read(), _userWindows());

    /// <inheritdoc/>
    public IReadOnlyList<string> LanguagesWithoutPack =>
        [.. _app.PackFailures.Keys.Intersect(_app.Settings.Current.EnabledLanguages, StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public UserSettings Settings => _app.Settings.Current;

    /// <inheritdoc/>
    public TypoHint? TypoHint => _typoHint;

    /// <inheritdoc/>
    public bool CanToolTipHoldTypedText { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, FirstBuildKeepingOnlyTheFirstToolTip);

    /// <inheritdoc/>
    public void AdoptCurrentLayout() => WindowsLayoutService.AdoptCurrent(WindowsLayoutService.InputMethodPerAppWindow);

    /// <inheritdoc/>
    public void Pause() => _app.Engine.Pause();

    /// <inheritdoc/>
    public void Resume() => _app.Engine.Resume();

    /// <inheritdoc/>
    public void AddLastWordToDictionary() => _app.Engine.AddLastWordToDictionary();

    /// <inheritdoc/>
    /// <remarks>
    /// The engine reads the selection once the focus is back in the user's field (ADR-0073), where Windows does not bring it by
    /// itself after a click on the icon (<see cref="UsersWindow"/>).
    /// </remarks>
    public void AddSelectionToDictionary()
    {
        IReadOnlyCollection<nint> userWindows = _userWindows();
        _usersWindow.Find(window => IsTray(window, userWindows))?.Restore();
        _app.Engine.AddSelectionToDictionary();
    }

    /// <summary>
    /// Whether a window is the tray's: the taskbar of the main or another monitor, the overflow of hidden icons on Windows 10
    /// or 11, or the tray's menu, an Avalonia window of the process that is none of the user's (tickets 093, 036).
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="userWindows">The handles of the user's windows of the app.</param>
    internal static bool IsTray(ForegroundWindow window, IReadOnlyCollection<nint> userWindows) => window.IsOwn
        ? window.ClassName.StartsWith(AvaloniaWindowClass, StringComparison.Ordinal) && !userWindows.Contains(window.Handle)
        : window.ClassName is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland";

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        _app.Engine.StateChanged -= OnStateChanged;
        _app.Engine.Corrected -= OnCorrected;
        _app.Engine.TypoHintChanged -= OnTypoHintChanged;
        _app.Layouts.Changed -= OnLayoutChanged;
        _app.Layouts.InstalledChanged -= OnInstalledChanged;
        _app.Settings.Changed -= OnSettingsChanged;
        _app.Focus.Changed -= OnFocusChanged;
    }

    private void OnFocusChanged(object? sender, FocusSnapshot e) => _usersWindow.Note(ForegroundWindow.Read());

    private void OnStateChanged(object? sender, EngineState e) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnCorrected(object? sender, CorrectionKind e) => Corrected?.Invoke(this, EventArgs.Empty);

    private void OnTypoHintChanged(object? sender, TypoHint? e)
    {
        _typoHint = e;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnLayoutChanged(object? sender, LayoutChanged e) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnInstalledChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
