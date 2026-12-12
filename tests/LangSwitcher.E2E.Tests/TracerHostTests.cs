using System.Globalization;
using LangSwitcher.App.Tracer;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using Xunit.Sdk;
using Xunit.v3;

// The tests type into the session: they run one at a time (and, through the test run lock, with no other test project
// beside them).
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The tracer bullet end to end (ticket 015): the tracer host composes the real hook and gate, the engine, the injector
/// and the layout switch; keys typed as test input into a test window's Edit control on US are corrected there. The
/// tests install global hooks and type into the session: run them in an unlocked session and keep hands off the
/// keyboard and mouse (ADR-0020).
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class TracerHostTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>The boundary delay the tracer aims at without UIA verification (ticket 015): reported, not asserted.</summary>
    private static readonly TimeSpan _boundaryDelayTarget = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task GhbdtnAndSpace_BecomesPrivetAndASpace_AndTheLayoutSwitchesToRussian()
    {
        await using TracerSession session = TracerSession.Start();

        session.Type("ghbdtn ");

        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
        Assert.Single(session.WaitForDurations(EngineMetric.LayoutSwitch, 1));
    }

    [Fact]
    public async Task Ghbdtn_DoubleRightCtrl_BecomesPrivet()
    {
        // Ticket 074: Right Ctrl reaches the engine as keystrokes, which detects the double tap (ADR-0040).
        await using TracerSession session = TracerSession.Start();
        var rightCtrl = new ScanCode(0x1D, IsExtended: true);

        session.Type("ghbdtn");
        TestInput.Send(session.Window, [.. TestKey.Tap(rightCtrl), .. TestKey.Tap(rightCtrl)]);

        Assert.Equal("привет", session.Window.WaitForEditText("привет", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
    }

    [Fact]
    public async Task Ghbdtn_ThePauseChord_BecomesPrivet_AndPauseReachesNoWindow()
    {
        // Ticket 074: Pause as the manual conversion chord is swallowed and reported in order with the keys (ADR-0040).
        await using TracerSession session = TracerSession.Start();
        var pause = new ScanCode(0x45, IsExtended: false);
        session.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.ManualConversion, new KeyChord(ModifierState.None, pause))]);

        session.Type("ghbdtn");
        TestInput.Send(session.Window, TestKey.Tap(pause));

        Assert.Equal("привет", session.Window.WaitForEditText("привет", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
    }

    [Fact]
    public async Task AClickInTheMiddleOfAWord_LeavesItAsTyped()
    {
        // From 015: without the mouse reset the tracer took the keys before and after a click for one word. The click
        // resets the token, so dtn is decided alone, and no word of the tracer's.
        await using TracerSession session = TracerSession.Start();

        session.Type("ghb");
        TestInput.Click(session.Window);
        session.Type("dtn ");

        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task GhbdtnAndSpace_InAControlOnAThreadOfItsOwn_IsCorrected_AndThatThreadsLayoutSwitches()
    {
        // As in Notepad on Windows 11 (ADR-0031): the text control runs on a thread of its own, which the user switched to
        // US, while the window's own thread stayed on Russian.
        await using TracerSession session = TracerSession.Start(edit: TestEdit.SingleLineOnItsOwnThread);
        _ = session.Window.ActivateLayout(session.RussianHkl.Handle);
        _ = session.Window.ActivateEditLayout(session.UsHkl.Handle);
        output.WriteLine($"The window's thread: {session.Window.ActiveLayout}; the Edit control's thread: {session.Window.EditLayout}.");

        session.Type("ghbdtn ");

        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
        Assert.Equal(session.RussianHkl, session.Window.EditLayout);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3000, false)]
    [InlineData(3000, true)]
    public async Task AWordTypedSlowly_IsCorrectedToItsOwnLetters(int pauseBeforeSpaceMs, bool editOnItsOwnThread)
    {
        // Reported by the user in Notepad: доброе typed on US key by key, a pause, then Space came out as ееееее.
        await using TracerSession session = TracerSession.Start(edit: editOnItsOwnThread ? TestEdit.SingleLineOnItsOwnThread : TestEdit.SingleLine);
        _ = session.Window.ActivateEditLayout(session.UsHkl.Handle);

        await session.TypeSlowlyAsync("lj,hjt", TimeSpan.FromMilliseconds(150));
        await Task.Delay(pauseBeforeSpaceMs, TestContext.Current.CancellationToken);
        session.Type(" ");

        Assert.Equal("доброе ", session.Window.WaitForEditText("доброе ", _timeout));
    }

    [Fact]
    public async Task RuddshchAndSpace_OnRussian_BecomesHello_AndTheLayoutSwitchesToUs()
    {
        await using TracerSession session = TracerSession.Start();

        // A second English layout (US-International, which some programs load into the session) renders hello too: one
        // text candidate with two layouts, so hello is typed but the layout is not switched (ADR-0026, ticket 023) unless
        // the same-script tie-break tells them apart, by the last manual layout of the Latin script (ticket 025).
        Assert.True(
            session.Layouts.Installed.Count(layout => layout.Language == "en") == 1,
            "The session has more than one English layout; unload US-International (F0010409) or sign out and in.");
        _ = session.Window.ActivateEditLayout(session.RussianHkl.Handle);

        session.Type("hello ");

        Assert.Equal("hello ", session.Window.WaitForEditText("hello ", _timeout));
        Assert.Equal(session.Us.Id, session.WaitForCurrentLayout(session.Us.Id));
    }

    [Fact]
    public async Task AWordTypedSlowly_AfterAWordTypedOnRussian_IsCorrectedToItsOwnLetters()
    {
        // The user's report: it happened after an attempt at руддщ → hello.
        await using TracerSession session = TracerSession.Start();
        // EXPERIMENT (ticket 007, reverted): switch by request instead of ActivateKeyboardLayout.
        _ = await session.Layouts.SwitchToAsync(session.Russian.Id, TimeSpan.FromSeconds(1));
        await session.TypeSlowlyAsync("hello ", TimeSpan.FromMilliseconds(150));
        string first = session.Window.WaitForEditText("hello ", TimeSpan.FromSeconds(2));
        _ = await session.Layouts.SwitchToAsync(session.Us.Id, TimeSpan.FromSeconds(1));
        output.WriteLine($"After the Russian word: {first.Length} characters.");

        await session.TypeSlowlyAsync("lj,hjt", TimeSpan.FromMilliseconds(150));
        await Task.Delay(3000, TestContext.Current.CancellationToken);
        session.Type(" ");

        _ = SpinWait.SpinUntil(() => session.Window.EditText.EndsWith("доброе ", StringComparison.Ordinal), _timeout);
        Assert.EndsWith("доброе ", session.Window.EditText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelloAndSpace_IsLeftAlone_AndTheLayoutStaysUs()
    {
        await using TracerSession session = TracerSession.Start();

        session.Type("hello ");

        Assert.Equal("hello ", session.Window.WaitForEditText("hello ", _timeout));

        // The Space was held and decided on (no action), then replayed: not passed unheld.
        Assert.Single(session.WaitForDurations(KeyboardHookMetric.GateClosed, 1));
        Assert.Single(session.Log.DurationsOf(EngineMetric.Decision));
        Assert.Empty(session.Log.DurationsOf(EngineMetric.Injection));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task GhbdtnRfrTypedFast_BecomesPrivetKak_AndTheLayoutEndsInRussian()
    {
        await using TracerSession session = TracerSession.Start();

        // One batch: rfr and the second Space come while the first Space is held, so rfr is replayed under Russian.
        session.Type("ghbdtn rfr ");

        Assert.Equal("привет как ", session.Window.WaitForEditText("привет как ", _timeout));
        Assert.Equal(2, session.WaitForDurations(KeyboardHookMetric.GateClosed, 2).Count);
        Assert.Equal(2, session.Log.DurationsOf(EngineMetric.Decision).Count);
        Assert.Single(session.Log.DurationsOf(EngineMetric.Injection));
        Assert.Equal(session.Russian.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task InAProcessThatIsNotOnTheAllowlist_NothingIsHeldOrChanged()
    {
        await using TracerSession session = TracerSession.Start(TracerAllowlist.Notepad);

        session.Type("ghbdtn ");

        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.False(session.Host.IsArmed);
        Assert.Empty(session.Log.DurationsOf(KeyboardHookMetric.GateClosed));
        Assert.Empty(session.Log.DurationsOf(EngineMetric.Decision));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task WhenADecisionFaults_TheEngineOpensTheGate_AndGoesOn_AndNoKeyStaysDown()
    {
        await using TracerSession session = TracerSession.Start(lexicons: new ThrowingLexicons());

        // Every decision that reads the lexicons throws (ticket 026: fail-open per input, ADR-0016). The engine opens each
        // closing itself, at once, so the watchdog never has to; the token after a fault is incomplete and decided without
        // a lexicon. The engine goes on running, and keeps the gate armed.
        session.Type("ghbdtn rfr ");

        Assert.Equal("ghbdtn rfr ", session.Window.WaitForEditText("ghbdtn rfr ", _timeout));
        Assert.Equal(2, session.WaitForDurations(KeyboardHookMetric.GateClosed, 2).Count);
        Assert.False(session.Host.EngineRun.IsCompleted);
        Assert.True(session.Host.IsArmed);

        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn rfr ghbdtn ", session.Window.WaitForEditText("ghbdtn rfr ghbdtn ", _timeout));
        Assert.Equal(3, session.WaitForDurations(KeyboardHookMetric.GateClosed, 3).Count);
        Assert.Equal(0, session.Log.CountOf(KeyboardHookDiagnostic.GateForceOpened));
        Assert.False(session.Host.EngineRun.IsCompleted);
        AssertNoKeyIsDown(0x20, 0x47, 0x48, 0x42, 0x44, 0x54, 0x4E, 0x52, 0x46); // Space, G, H, B, D, T, N, R, F
    }

    /// <summary>
    /// Measures the tracer's latency over corrections and boundaries without action and reports it (ticket 015). The
    /// rounds must all come out right; the durations are printed, with the boundary delay against its target, but not
    /// asserted (decision of 2026-11-29): on a shared CI runner, with other test processes alongside, they measure the
    /// runner's load (RISKS R22); the perf gates are tickets 053 and 054.
    /// </summary>
    [Fact]
    public async Task Latency_OfCorrectionsAndNoActions_IsMeasured()
    {
        const int Rounds = 15;
        await using TracerSession session = TracerSession.Start();
        string expected = string.Empty;

        for (int round = 0; round < Rounds; round++)
        {
            session.Type("ghbdtn ");
            expected += "привет ";
            Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
            Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
            await session.SwitchBackToUsAsync();

            session.Type("hello ");
            expected += "hello ";
            Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
        }

        IReadOnlyList<TimeSpan> boundaryDelays = session.WaitForDurations(KeyboardHookMetric.GateClosed, 2 * Rounds);
        output.WriteLine(session.Log.Summary(session.Keyboard.CallbackTimings));

        // Each round holds a correction's boundary, then a boundary without action; the first round pays the JIT.
        output.WriteLine(Describe("Boundary delay, corrections", [.. boundaryDelays.Where((_, index) => index % 2 == 0)]));
        output.WriteLine(Describe("Boundary delay, no action", [.. boundaryDelays.Where((_, index) => index % 2 == 1)]));
        output.WriteLine(Describe("Boundary delay after the first round", [.. boundaryDelays.Skip(2)]));
        output.WriteLine(Describe("Decision after the first round", [.. session.Log.DurationsOf(EngineMetric.Decision).Skip(2)]));
        TimeSpan p95 = LatencyLog.Percentile(boundaryDelays, 0.95);
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Boundary delay p95 {p95.TotalMilliseconds:F3} ms; the target is under {_boundaryDelayTarget.TotalMilliseconds} ms: {(p95 < _boundaryDelayTarget ? "met" : "missed")}."));

        Assert.Equal(2 * Rounds, boundaryDelays.Count);
        Assert.Equal(Rounds, session.Log.DurationsOf(EngineMetric.Injection).Count);
    }

    private static string Describe(string what, TimeSpan[] durations) => string.Create(
        CultureInfo.InvariantCulture,
        $"{what}: n={durations.Length}, p50 {LatencyLog.Percentile(durations, 0.5).TotalMilliseconds:F3} ms, "
        + $"p95 {LatencyLog.Percentile(durations, 0.95).TotalMilliseconds:F3} ms, max {durations.Max().TotalMilliseconds:F3} ms");

    private static void AssertNoKeyIsDown(params int[] virtualKeys) =>
        Assert.All(virtualKeys, vk => Assert.False((TestInterop.GetAsyncKeyState(vk) & 0x8000) != 0, $"Virtual key 0x{vk:X2} is still down."));
}
