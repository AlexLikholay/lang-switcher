using LangSwitcher.App.Tracer;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// One run of the tracer host against a test window (ticket 015): US and exactly one Russian layout installed (Russian
/// is loaded where none is), a test window with an Edit control in the foreground on US, and the host started on a
/// keyboard source that takes test input as physical, with the test process on its allowlist unless the test gives
/// another one. Disposing it stops the host, switches the test process back to US with a request (which every thread of
/// the process follows, ticket 013), and unloads US if it loaded it.
/// </summary>
/// <remarks>
/// A Russian layout the session loaded stays loaded until the Windows session ends (ticket 007, decision of the user,
/// 2026-12-12): after an E2E process had unloaded the Russian layout it loaded and used, Windows sometimes ignored the
/// Alt+Shift switch hotkey in a later test process that loaded it again (Platform.Windows.Tests'
/// <c>TheUsersSwitchHotkey_…</c>: 22–27 of 100 CI runs of the solution, 0 of 80 with Russian left loaded). Where Russian is
/// installed, as on the dev machine, nothing changes; the CI runner's session ends with its job.
/// </remarks>
internal sealed class TracerSession : IAsyncDisposable
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly ScanCode _space = new(0x39, IsExtended: false);

    private readonly TemporaryKeyboardLayout _us;
    private readonly nint _previousLayout;

    /// <summary>The process's garbage collections and their pauses when the session started (ticket 006).</summary>
    private readonly (TimeSpan Pause, int Gen0, int Gen1, int Gen2) _collectionsAtStart = Collections();

    private TracerSession(
        TemporaryKeyboardLayout us, TracerAllowlist? allowlist, ILexiconProvider lexicons, TestEdit edit)
    {
        _us = us;
        Layouts = new WindowsLayoutService();
        Us = Assert.Single(Layouts.Installed, layout => layout.Id == new LayoutId("00000409"));

        // The tracer converts only when exactly one other layout renders a word (ticket 014's rule).
        Russian = Assert.Single(Layouts.Installed, layout => layout.Language == "ru");
        RussianHkl = Hkl.Installed().Single(hkl => LanguageTags.PackLanguageOf(hkl.LanguageId) == "ru");

        Window = TestWindow.Open(edit);
        try
        {
            _previousLayout = Window.ActivateLayout(us.Hkl.Handle);
            Keyboard = new WindowsKeyboardSource(Log, new KeyEventClassifier(acceptsTestInput: true), time: null, Layouts);

            // The host owns the keyboard source from here on, and disposes it if it cannot start.
            Host = TracerHost.Start(Keyboard, Layouts, lexicons, allowlist ?? TestProcess, Log);
        }
        catch
        {
            Window.Dispose();
            Layouts.Dispose();
            throw;
        }
    }

    /// <summary>An allowlist with the test process, which owns the test window.</summary>
    internal static TracerAllowlist TestProcess { get; } = new(Path.GetFileName(Environment.ProcessPath!));

    internal TestWindow Window { get; }

    /// <summary>The host's latency log, which the keyboard source and the engine report to.</summary>
    internal LatencyLog Log { get; } = new();

    internal WindowsKeyboardSource Keyboard { get; }

    internal TracerHost Host { get; }

    /// <summary>The test's own view of the layouts: the active one, and switching back to US.</summary>
    internal WindowsLayoutService Layouts { get; }

    internal LayoutInfo Us { get; }

    internal LayoutInfo Russian { get; }

    /// <summary>The US layout's handle, to activate it on a thread of the test window.</summary>
    internal Hkl UsHkl => _us.Hkl;

    /// <summary>The Russian layout's handle, to activate it on a thread of the test window.</summary>
    internal Hkl RussianHkl { get; }

    /// <summary>Starts a session; with the test process on the allowlist, it returns once the host has armed the gate.</summary>
    /// <param name="allowlist">The host's allowlist; the test process by default.</param>
    /// <param name="lexicons">The engine's lexicons; the tracer lexicon by default.</param>
    /// <param name="edit">The test window's Edit control: on the window's thread by default.</param>
    internal static TracerSession Start(TracerAllowlist? allowlist = null, ILexiconProvider? lexicons = null, TestEdit edit = TestEdit.SingleLine)
    {
        TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        try
        {
            // A second Russian layout would be a second candidate: load one only where none is installed (the CI runner).
            // It is never unloaded (see the remarks).
            using var layouts = new WindowsLayoutService();
            if (!layouts.Installed.Any(layout => layout.Language == "ru"))
            {
                _ = TemporaryKeyboardLayout.Load("00000419");
            }
        }
        catch
        {
            us.Dispose();
            throw;
        }

        TracerSession session;
        try
        {
            session = new TracerSession(us, allowlist, lexicons ?? TracerLexicon.Instance, edit);
        }
        catch
        {
            us.Dispose();
            throw;
        }

        if (allowlist is null && !SpinWait.SpinUntil(() => session.Host.IsArmed, _timeout))
        {
            string state = session.Describe();
            session.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Assert.Fail($"The host did not arm the gate for the test window. {state}");
        }

        return session;
    }

    /// <summary>Types text on US keys into the test window in one batch, as fast as input can come: each key pressed and released.</summary>
    /// <param name="text">Letters of the US layout and spaces.</param>
    internal void Type(string text) => TestInput.Send(Window, [.. text.SelectMany(character => TestKey.Tap(KeyOnUs(character)))]);

    /// <summary>
    /// Types text on US keys as a person does: each key pressed and released on its own, with a pause after it, so that
    /// the engine waits for every event (ticket 015: the user saw a word typed slowly corrected wrongly).
    /// </summary>
    /// <param name="text">Letters of the US layout and spaces.</param>
    /// <param name="pause">The pause after each key.</param>
    internal async Task TypeSlowlyAsync(string text, TimeSpan pause)
    {
        foreach (char character in text)
        {
            TestInput.Send(Window, TestKey.Tap(KeyOnUs(character)));
            await Task.Delay(pause);
        }
    }

    /// <summary>Waits until the foreground window's layout is <paramref name="expected"/>; the layout then, or at the timeout.</summary>
    internal LayoutId WaitForCurrentLayout(LayoutId expected)
    {
        _ = SpinWait.SpinUntil(() => Layouts.Current == expected, _timeout);
        return Layouts.Current;
    }

    /// <summary>Waits until <paramref name="count"/> durations of a metric were recorded; the durations then, or at the timeout.</summary>
    internal IReadOnlyList<TimeSpan> WaitForDurations<TMetric>(TMetric metric, int count)
        where TMetric : struct, Enum
    {
        _ = SpinWait.SpinUntil(() => Log.DurationsOf(metric).Count >= count, _timeout);
        return Log.DurationsOf(metric);
    }

    /// <summary>Switches the test process back to US with a request, as the user's own switch would.</summary>
    internal async Task SwitchBackToUsAsync() => Assert.True(await Layouts.SwitchToAsync(Us.Id, _timeout), "The switch back to US was not confirmed.");

    /// <summary>
    /// The session's state, content-free (ticket 005): the foreground window and its process, whether the gate is armed and
    /// the engine runs, the layouts of the test window's threads and the current one, the process's garbage collections
    /// during the session (ticket 006), the machine's busiest processes (ticket 009), and the latency log's summary (closings held, decisions, injections and how long
    /// Windows took to insert them, the watchdog's openings). No typed text.
    /// </summary>
    internal string Describe()
    {
        nint foreground = TestInterop.GetForegroundWindow();
        return string.Join(
            Environment.NewLine,
            $"Session (content-free): foreground is the test window: {foreground == Window.Handle}, "
            + $"foreground process: {ForegroundProcessWatcher.ReadForegroundProcessName() ?? "none"}; armed: {Host.IsArmed}, "
            + $"engine run: {Host.EngineRun.Status}; layouts: window thread {Window.ActiveLayout}, Edit thread {Window.EditLayout}, "
            + $"current {Layouts.Current}.",
            CollectionsDuringTheSession(),
            $"{MachineActivity.Recent(TimeSpan.FromSeconds(15), services: false)}.",
            Log.Summary(Keyboard.CallbackTimings));
    }

    private static (TimeSpan Pause, int Gen0, int Gen1, int Gen2) Collections() =>
        (GC.GetTotalPauseDuration(), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));

    /// <summary>
    /// The process's garbage collections during the session and how long they paused it (ticket 006: one injection took
    /// 467 ms with no other test process beside it).
    /// </summary>
    private string CollectionsDuringTheSession()
    {
        (TimeSpan pause, int gen0, int gen1, int gen2) = Collections();
        return $"Collections during the session (gen 0, 1, 2): {gen0 - _collectionsAtStart.Gen0}, {gen1 - _collectionsAtStart.Gen1}, "
            + $"{gen2 - _collectionsAtStart.Gen2}; paused {(pause - _collectionsAtStart.Pause).TotalMilliseconds:F1} ms.";
    }

    /// <summary>Writes the session's state to the test's output (ticket 005), then ends the session.</summary>
    public async ValueTask DisposeAsync()
    {
        TestContext.Current.TestOutputHelper?.WriteLine(Describe());
        try
        {
            Host.Dispose();
            _ = await Layouts.SwitchToAsync(Us.Id, TimeSpan.FromSeconds(1));
            _ = Window.ActivateLayout(_previousLayout);
            Window.Dispose();
        }
        finally
        {
            Layouts.Dispose();
            _us.Dispose();
        }
    }

    private ScanCode KeyOnUs(char character) => character == ' '
        ? _space
        : Us.Map.Entries.Single(entry => entry.Modifiers == ModifierState.None && entry.Text == character.ToString()).Code;
}
