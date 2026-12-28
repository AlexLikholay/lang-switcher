using LangSwitcher.App.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// The composition root of the product (ARCHITECTURE §3, §4.1; ticket 090): it loads the data (<see cref="AppData"/>),
/// composes every port of Platform.Windows and the engine, runs the engine on a thread of its own, and stops it all in
/// order. Start order (tickets 070–075): the layout service, the keyboard source made with it (the hooks), the focus
/// provider with the verifier and the selection reader that read through it, the clipboard bridge, the injector; the
/// decision path warmed on a throwaway engine; then the engine, whose run arms the gate.
/// </summary>
/// <remarks>
/// Fail-open (ADR-0016): data that cannot be loaded makes the engine Degraded (<see cref="AppData"/>); a platform part that
/// cannot start fails <see cref="Start"/> after everything started is disposed, so no hook stays and input is never held;
/// a fault of the engine's run leaves the gate disarmed (pass-through) and completes <see cref="EngineRun"/> faulted, and
/// the process then stops (decision of the user, 2026-12-17).
/// </remarks>
internal sealed class AppHost : IDisposable
{
    /// <summary>How long disposing waits for the engine's run to end; it ends as soon as the keyboard events do.</summary>
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(5);

    private readonly AppOptions _options;
    private readonly DiagnosticsLog _log;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly AppData _data;
    private readonly Autostart? _autostart;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _engineRun = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<IDisposable> _platform = [];
    private LanguagesPause? _languagesPause;
    private WritingPause? _writingPause;
    private Thread? _engineThread;
    private int _disposed;

    private AppHost(AppOptions options, DiagnosticsLog log, IDiagnosticsSink diagnostics, AppData data)
    {
        _options = options;
        _log = log;
        _diagnostics = diagnostics;
        _data = data;
        if (options.AutostartKey is { } key && Environment.ProcessPath is { } executable)
        {
            _autostart = new Autostart(key, executable, diagnostics);
        }
    }

    /// <summary>The engine.</summary>
    internal Engine Engine { get; private set; } = null!;

    /// <summary>The engine's run: completes when it returns, faulted with what it threw.</summary>
    internal Task EngineRun => _engineRun.Task;

    /// <summary>The engine's state (ARCHITECTURE §4.2).</summary>
    internal EngineState State => Engine.State;

    /// <summary>The keyboard source: the hooks and the input gate.</summary>
    internal WindowsKeyboardSource Keyboard { get; private set; } = null!;

    /// <summary>The layout service.</summary>
    internal WindowsLayoutService Layouts { get; private set; } = null!;

    /// <summary>The focus context provider.</summary>
    internal WindowsFocusContextProvider Focus { get; private set; } = null!;

    /// <summary>The text verifier.</summary>
    internal WindowsTextVerifier Verifier { get; private set; } = null!;

    /// <summary>The settings store.</summary>
    internal SettingsStore Settings => _data.Settings;

    /// <summary>The user store.</summary>
    internal SqliteUserStore UserStore => _data.UserStore;

    /// <summary>The thresholds the engine decides with: <see cref="Thresholds.Unavailable"/> when the file was missing or invalid.</summary>
    internal Thresholds Thresholds => _data.Thresholds;

    /// <summary>The packs that could not be loaded, by language.</summary>
    internal IReadOnlyDictionary<string, PackRejection> PackFailures => _data.Packs.LoadFailures;

    /// <summary>The languages with a pack loaded whole: the ones the settings may enable (ticket 093).</summary>
    internal IReadOnlyList<string> PackLanguages => _data.PackLanguages;

    /// <summary>The facts of a language's pack; null for a language without one.</summary>
    internal ILanguageInfo? LanguageInfoFor(string language) => _data.Packs.LanguageInfoFor(language);

    /// <summary>The manifest of a language's pack, with its sources and licences; null for a language without one.</summary>
    internal PackManifest? PackManifestFor(string language) => _data.Packs.ManifestFor(language);

    /// <summary>Whether the app holds the engine paused, as the settings enable no language (ticket 093).</summary>
    internal bool IsPausedForNoLanguage => _languagesPause?.IsPausing ?? false;

    /// <summary>When the hooks were installed (UTC): the end of the cold start (ARCHITECTURE §11.2).</summary>
    internal DateTimeOffset HooksInstalledAt { get; private set; }

    /// <summary>Loads the data, composes the platform and the engine, and starts the engine on a thread of its own.</summary>
    /// <param name="options">Where the data is, and how the app runs.</param>
    /// <param name="log">The diagnostics log, which every component reports to.</param>
    /// <param name="hooks">What a test changes: the keyboard source's test input, faulty lexicons, a recording sink.</param>
    /// <returns>The running host.</returns>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not install a hook or set a WinEvent hook; nothing stays started.</exception>
    internal static AppHost Start(AppOptions options, DiagnosticsLog log, AppHostHooks? hooks = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(log);
        hooks ??= AppHostHooks.None;
        IDiagnosticsSink diagnostics = hooks.AlsoReportTo is { } recording ? new TeeDiagnostics(log, recording) : log;
        AppData data = AppData.Load(options, diagnostics);
        foreach ((string language, PackRejection rejection) in data.Packs.LoadFailures)
        {
            log.PackRejected(language, rejection);
        }

        var host = new AppHost(options, log, diagnostics, data);
        try
        {
            host.Compose(hooks);
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    /// <summary>
    /// "Delete all my data" (ticket 062): the log file is closed, so that its folder can be deleted, and opened again
    /// after. The stores go on, empty and at the defaults. The correction journal, in memory only, is emptied too (ticket 096).
    /// </summary>
    internal DeleteAllResult DeleteAllMyData()
    {
        Engine.ClearJournal();
        _log.Close();
        try
        {
            return UserDataEraser.DeleteAll(_options.DataDirectory, _data.UserStore, _data.Settings);
        }
        finally
        {
            _log.Open();
        }
    }

    /// <summary>Whether the user writes a word for one of the settings' lists (ticket 096): the engine is paused meanwhile.</summary>
    internal void PauseForWriting(bool isWriting) => _writingPause?.Follow(isWriting);

    /// <summary>
    /// Stops the engine and removes the hooks (what the gate holds is replayed), stops the platform's threads, and persists
    /// the user store's queued writes; the packs are unmapped once the engine has stopped.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _data.Settings.Changed -= OnSettingsChanged;
        _stop.Cancel();

        // The keyboard source first: it replays what the gate holds and ends the keyboard events, which ends the engine's run.
        Keyboard?.Dispose();
        bool engineStopped = _engineThread is null || !_engineThread.IsAlive || _engineThread.Join(_stopTimeout);
        for (int i = _platform.Count - 1; i >= 0; i--)
        {
            _platform[i].Dispose();
        }

        if (engineStopped)
        {
            _data.Dispose();
            _stop.Dispose();
        }
        else
        {
            // An engine still running may read the packs: they stay mapped until the process ends. Queued writes are persisted.
            _data.UserStore.Dispose();
        }
    }

    private void Compose(AppHostHooks hooks)
    {
        UserSettings settings = _data.Settings.Current;
        _ = _autostart?.Apply(settings.Autostart);

        Layouts = Track(new WindowsLayoutService());
        Keyboard = new WindowsKeyboardSource(
            _diagnostics, new KeyEventClassifier(acceptsTestInput: hooks.AcceptsTestInput || _options.TestMode), time: null, Layouts);
        HooksInstalledAt = DateTimeOffset.UtcNow;
        Focus = Track(new WindowsFocusContextProvider(_diagnostics));
        Verifier = new WindowsTextVerifier(Focus);
        var selection = new WindowsSelectionReader(Focus);
        WindowsClipboardBridge clipboard = Track(new WindowsClipboardBridge(_diagnostics));
        var injector = new WindowsTextInjector(Keyboard);

        ILexiconProvider lexicons = hooks.Lexicons?.Invoke(_data.Packs) ?? _data.Packs;
        HashSet<string> enabled = EngineConfiguration.EnabledLanguages(settings);
        EngineSettings engineSettings = EngineConfiguration.For(settings, _diagnostics);

        long warmUpStart = TimeProvider.System.GetTimestamp();
        _ = DecisionWarmUp.Run(lexicons, _data.Thresholds, enabled, Layouts.Installed, engineSettings, _diagnostics);
        _diagnostics.RecordDuration(AppMetric.DecisionWarmUp, TimeProvider.System.GetElapsedTime(warmUpStart));

        Engine = new Engine(
            Keyboard,
            Layouts,
            Focus,
            injector,
            Verifier,
            selection,
            clipboard,
            lexicons,
            _data.UserStore,
            enabled,
            _data.Thresholds,
            _diagnostics,
            TimeProvider.System,
            engineSettings);
        SetHotkeys(settings);
        _languagesPause = new LanguagesPause(Engine.Pause, Engine.Resume);
        _languagesPause.Follow(settings);
        _writingPause = new WritingPause(() => Engine.State == EngineState.Paused, Engine.Pause, () =>
        {
            if (!IsPausedForNoLanguage)
            {
                Engine.Resume();
            }
        });
        _data.Settings.Changed += OnSettingsChanged;
        _engineThread = new Thread(RunEngine) { IsBackground = true, Name = "Engine" };
        _engineThread.Start();
    }

    private T Track<T>(T component)
        where T : IDisposable
    {
        _platform.Add(component);
        return component;
    }

    /// <summary>
    /// The settings changed (the settings window saves them, on its thread): the hotkey chords change live, autostart follows
    /// (ticket 074's note), the engine's part is applied to the engine as an engine input, and no enabled language keeps the
    /// engine paused (ticket 093).
    /// </summary>
    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        SetHotkeys(e.Current);
        if (e.Current.Autostart != e.Previous.Autostart)
        {
            _ = _autostart?.Apply(e.Current.Autostart);
        }

        if (EngineConfiguration.Changed(e.Previous, e.Current))
        {
            try
            {
                Engine.ApplySettings(EngineConfiguration.EnabledLanguages(e.Current), EngineConfiguration.For(e.Current, _diagnostics));
            }
            catch (ArgumentException)
            {
                // The store keeps valid settings only; settings it allows that the engine refuses are counted.
                _diagnostics.Count(AppDiagnostic.EngineSettingsInvalid);
            }
        }

        _languagesPause?.Follow(e.Current);
    }

    private void SetHotkeys(UserSettings settings)
    {
        try
        {
            Keyboard.SetHotkeys(HotkeyBindings.For(settings.Hotkeys).Bindings);
        }
        catch (ArgumentException)
        {
            // The store keeps valid chords only; a chord its rules allow that the keyboard source refuses is counted.
            _diagnostics.Count(AppDiagnostic.HotkeysInvalid);
        }
    }

    /// <summary>The engine thread (ARCHITECTURE §4.1): runs the engine until it stops; the engine then disarms the gate for good.</summary>
    private void RunEngine()
    {
        try
        {
            Engine.Run(_stop.Token);
            _ = _engineRun.TrySetResult();
        }
        catch (Exception exception)
        {
            _diagnostics.Count(AppDiagnostic.EngineStopped);
            _log.Crash("engine-stopped", exception, Engine.State);
            _ = _engineRun.TrySetException(exception);
        }
    }
}

/// <summary>What a test changes in the composition (ticket 090); the product passes <see cref="None"/>.</summary>
/// <param name="AcceptsTestInput">Whether the keyboard source takes the test's injected input as typed.</param>
/// <param name="Lexicons">Wraps the packs, to inject faults.</param>
/// <param name="AlsoReportTo">A sink every component reports to beside the log.</param>
internal sealed record AppHostHooks(
    bool AcceptsTestInput = false, Func<ILexiconProvider, ILexiconProvider>? Lexicons = null, IDiagnosticsSink? AlsoReportTo = null)
{
    /// <summary>No change.</summary>
    internal static AppHostHooks None { get; } = new();
}
