using LangSwitcher.Platform.Abstractions;
using static LangSwitcher.Platform.Windows.Tests.HookKey;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The input gate's logic (ticket 012; ADR-0008, ADR-0021, ADR-0030) without a hook: key events shaped like Windows'
/// reports go through the real classifier, and the replays, the watchdog timer and the clock are fakes.
/// </summary>
public sealed class InputGateTests
{
    private static readonly TimeSpan _watchdog = TimeSpan.FromMilliseconds(150);

    // --- The warm-up (ticket 075) ---

    [Fact]
    public void TheWarmUp_LeavesNoTrace_AndTheGateWorksAfterIt()
    {
        // It runs the paths on a gate of its own: nothing reaches the engine, the target or the diagnostics, and the
        // gate then reports, replays and counts as a gate that was never warmed up.
        var warmed = new GateHarness();
        var cold = new GateHarness();

        warmed.Gate.WarmUp();
        Assert.Empty(warmed.Events.Events);
        foreach (GateHarness gate in new[] { warmed, cold })
        {
            gate.Arm();
            _ = gate.Send([.. A.Tap, .. B.Tap]);
            gate.Open(gate.HoldBoundary());
        }

        Assert.Equal(cold.EventSummaries(), warmed.EventSummaries());
        Assert.Equal(cold.ReplaySummaries(), warmed.ReplaySummaries());
        Assert.Empty(warmed.Diagnostics.CountedEvents);
        Assert.Equal(cold.Diagnostics.RecordedMetrics, warmed.Diagnostics.RecordedMetrics);
    }

    // --- Holding a boundary ---

    [Fact]
    public void AnUnarmedBoundary_PassesAndIsReportedAsAKeystroke()
    {
        var gate = new GateHarness();

        HookAction[] actions = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap, .. Space.Tap]);

        Assert.All(actions, action => Assert.Equal(HookAction.Pass, action));
        Assert.Equal("0x0039 Space Down None", gate.EventSummaries()[6]);
        Assert.Empty(gate.Replayer.Batches);
        Assert.False(gate.Timer.IsRunning);
    }

    [Fact]
    public void AnArmedBoundary_IsHeldOnlyAfterTwoPrintableKeys()
    {
        // ADR-0049 (amending ADR-0021): from 2 keys, so that a listed short word is decided.
        var gate = new GateHarness();
        gate.Arm();

        _ = gate.Send([.. A.Tap]);
        HookAction afterOne = gate.Send(Space.Down);
        _ = gate.Send([Space.Up, .. A.Tap, .. B.Tap]);
        HookAction afterTwo = gate.Send(Space.Down);

        Assert.Equal((HookAction.Pass, HookAction.Swallow), (afterOne, afterTwo));
        Assert.Equal("BoundaryHeld 1 0x0039", gate.EventSummaries()[^1]);
        Assert.Single(gate.Events.Events, e => e is BoundaryHeld);
    }

    [Fact]
    public void AnArmedBoundary_IsHeldAfterOneKey_OnlyForTheKeysPublished()
    {
        // ADR-0081: `ы` and `э` on the Russian layout; the keys are the current layout's, so a new publication replaces them.
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: false) { OneKeyWords = [D.Code, B.Code] });

        HookAction afterAnother = gate.Send([.. A.Tap, Space.Down])[^1];
        HookAction afterTheKey = gate.Send([Space.Up, .. B.Tap, Space.Down])[^1];
        gate.Open(Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]).Epoch, replayClosingKey: true);
        gate.Arm();
        HookAction withdrawn = gate.Send([Space.Up, .. B.Tap, Space.Down])[^1];

        Assert.Equal((HookAction.Pass, HookAction.Swallow, HookAction.Pass), (afterAnother, afterTheKey, withdrawn));
    }

    [Fact]
    public void OneKeyLeftByBackspaces_IsTheTokensFirst()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: false) { OneKeyWords = [B.Code] });

        HookAction theSecond = gate.Send([.. A.Tap, .. B.Tap, .. Backspace.Tap, Space.Down])[^1];
        HookAction theFirst = gate.Send([Space.Up, .. B.Tap, .. A.Tap, .. Backspace.Tap, Space.Down])[^1];

        Assert.Equal((HookAction.Pass, HookAction.Swallow), (theSecond, theFirst));
    }

    [Fact]
    public void UnarmedOrWithAShortcut_OneKeyHoldsNothing()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: false) { OneKeyWords = [B.Code] });
        HookAction unarmed = gate.Send([.. B.Tap, Space.Down])[^1];
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: false) { OneKeyWords = [B.Code] });
        gate.WindowsState = KeyStates.LeftCtrl;
        _ = gate.Send([Space.Up, .. B.Tap]);
        gate.WindowsState = KeyStates.None;
        HookAction afterAShortcut = gate.Send(Space.Down);

        Assert.Equal((HookAction.Pass, HookAction.Pass), (unarmed, afterAShortcut));
    }

    [Theory]
    [InlineData((int)KeyStates.LeftCtrl)]
    [InlineData((int)KeyStates.RightCtrl)]
    [InlineData((int)KeyStates.LeftAlt)]
    [InlineData((int)KeyStates.LeftWin)]
    public void AShortcutBoundary_PassesAndResetsTheCount(int held)
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        gate.WindowsState = (KeyStates)held;
        HookAction shortcut = gate.Send(Space.Down);
        _ = gate.Send(Space.Up);
        gate.WindowsState = KeyStates.None;
        HookAction plainSpace = gate.Send(Space.Down);

        Assert.Equal((HookAction.Pass, HookAction.Pass), (shortcut, plainSpace));
        Assert.DoesNotContain(gate.Events.Events, e => e is BoundaryHeld);
    }

    [Fact]
    public void AShiftedBoundary_IsHeld()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);
        gate.WindowsState = KeyStates.LeftShift;

        Assert.Equal(HookAction.Swallow, gate.Send(Space.Down));
    }

    [Fact]
    public void AHeldBoundary_IsReportedWithItsEpochAndStartsTheWatchdog()
    {
        var gate = new GateHarness();

        GateEpoch epoch = gate.HoldBoundary();

        Assert.Equal(1, epoch.Value);
        Assert.True(gate.Timer.IsRunning);
        Assert.Equal(_watchdog, gate.Timer.Due);
        Assert.Empty(gate.Replayer.Batches);
    }

    [Fact]
    public void WhileClosed_PhysicalKeysAreSwallowedAndReportedAtOnce()
    {
        var gate = new GateHarness();
        _ = gate.HoldBoundary();
        gate.Events.Clear();

        HookAction[] actions = gate.Send(Space.Up, D.Down, D.Down, D.Up, LeftShift.Down, E.Down, E.Up, LeftShift.Up, Left.Down, Left.Up);

        Assert.All(actions, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Equal(
            [
                "0x0039 Space Up None", "0x0020 Printable Down None", "0x0020 Printable Down None", "0x0020 Printable Up None",
                "0x002A LeftShift Down None", "0x0012 Printable Down Shift", "0x0012 Printable Up Shift", "0x002A LeftShift Up Shift",
                "0xE04B Navigation Down None", "0xE04B Navigation Up None",
            ],
            gate.EventSummaries());
    }

    [Fact]
    public void WhileClosed_OwnInputPasses_AndForeignInputPassesAndIsReported()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Events.Clear();

        HookAction[] actions =
        [
            gate.Send(D.Down.InjectedWith(InputMarkers.Replay)),
            gate.Send(D.Down.InjectedWith(InputMarkers.Correction)),
            gate.Send(E.Down.InjectedWith(marker: 0x1234)),
        ];
        gate.Open(epoch);

        Assert.All(actions, action => Assert.Equal(HookAction.Pass, action));
        Assert.Equal(["ForeignInput"], gate.EventSummaries());
        Assert.Equal(["0x0039 Down vk 20"], gate.ReplaySummaries());
    }

    // --- Opening ---

    [Fact]
    public void Open_ReplaysTheClosingKeyThenTheQueuedKeysInOrder_AndOpensTheGate()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send([Space.Up, .. D.Tap, .. E.Tap]);

        gate.Open(epoch);

        Assert.Single(gate.Replayer.Batches);
        Assert.Equal(
            ["0x0039 Down vk 20", "0x0039 Up vk 20", "0x0020 Down", "0x0020 Up", "0x0012 Down", "0x0012 Up"],
            gate.ReplaySummaries());
        Assert.False(gate.Timer.IsRunning);
        Assert.Equal(HookAction.Pass, gate.Send(F.Down));
    }

    [Fact]
    public void Open_WithoutTheClosingKey_SkipsItAndItsKeyUp()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Down, Space.Up, D.Up);

        gate.Open(epoch, replayClosingKey: false);

        Assert.Equal(["0x0020 Down", "0x0020 Up"], gate.ReplaySummaries());
    }

    [Fact]
    public void Open_WithoutTheClosingKey_DropsItsLaterKeyUp_UnlessTheKeyIsPressedAgainFirst()
    {
        var gate = new GateHarness();
        gate.Open(gate.HoldBoundary(), replayClosingKey: false);

        // The correction re-emitted the boundary, press and release: the physical release would be one too many.
        HookAction release = gate.Send(Space.Up);
        string reported = gate.EventSummaries()[^1];

        // Held down until it repeats: the release belongs to the repeated presses, which reached the target.
        gate.Open(gate.HoldBoundary(), replayClosingKey: false);
        HookAction[] repeated = gate.Send(Space.Down, Space.Up);

        Assert.Equal((HookAction.Swallow, "0x0039 Space Up None"), (release, reported));
        Assert.Equal([HookAction.Pass, HookAction.Pass], repeated);
    }

    [Fact]
    public void Open_WithTheClosingKey_LetsItsLaterKeyUpPass()
    {
        var gate = new GateHarness();
        gate.Open(gate.HoldBoundary());

        Assert.Equal(HookAction.Pass, gate.Send(Space.Up));
    }

    [Fact]
    public void Open_OfAStaleEpoch_DoesNothing()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Tap);

        gate.Open(new GateEpoch(epoch.Value + 1));
        bool replayedForAnEpochNeverIssued = gate.Replayer.Batches.Count > 0;
        HookAction stillClosed = gate.Send(E.Down);
        gate.Open(epoch);
        int replayed = gate.Replayer.Keys.Count();
        gate.Open(epoch);

        Assert.False(replayedForAnEpochNeverIssued);
        Assert.Equal(HookAction.Swallow, stillClosed);
        Assert.Equal(replayed, gate.Replayer.Keys.Count());
    }

    [Fact]
    public void Open_StopsTheWatchdog_AndRecordsHowLongTheGateWasClosed()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Time.Advance(TimeSpan.FromMilliseconds(37));

        gate.Open(epoch);

        Assert.False(gate.Timer.IsRunning);
        Assert.Equal([TimeSpan.FromMilliseconds(37)], gate.Diagnostics.DurationsOf(KeyboardHookMetric.GateClosed));
    }

    // --- Replay (ADR-0030) ---

    [Fact]
    public void Replay_SendsTextByScanCode_AndEveryOtherKeyAsWindowsReportedIt()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(
        [
            .. A.Tap, LeftCtrl.Down, C.Down, C.Up, LeftCtrl.Up, .. Pause.Tap, .. NumLock.Tap, .. Numpad0.Tap, .. RightShift.Tap,
            .. Left.Tap, .. Enter.Tap,
        ]);

        gate.Open(epoch);

        Assert.Equal(
            [
                "0x0039 Down vk 20",
                "0x001E Down", "0x001E Up",
                "0x001D Down vk A2", "0x002E Down vk 43", "0x002E Up vk 43", "0x001D Up vk A2",
                "0x0045 Down vk 13", "0x0045 Up vk 13",
                "0xE045 Down vk 90", "0xE045 Up vk 90",
                "0x0052 Down vk 60", "0x0052 Up vk 60",
                "0x0036 Down vk A1", "0x0036 Up vk A1",
                "0xE04B Down vk 25", "0xE04B Up vk 25",
                "0x001C Down vk 0D", "0x001C Up vk 0D",
            ],
            gate.ReplaySummaries());
    }

    [Fact]
    public void Replay_KeysTypedWhileItPlays_FollowItInAnotherBatch()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Tap);
        HookAction[] during = [];
        gate.Replayer.During = () => during = gate.Send(E.Tap);

        gate.Open(epoch);

        Assert.Equal([HookAction.Swallow, HookAction.Swallow], during);
        Assert.Equal(2, gate.Replayer.Batches.Count);
        Assert.Equal(["0x0039 Down vk 20", "0x0020 Down", "0x0020 Up"], gate.Replayer.Batches[0].Select(GateHarness.Summary));
        Assert.Equal(["0x0012 Down", "0x0012 Up"], gate.Replayer.Batches[1].Select(GateHarness.Summary));
        Assert.Equal(HookAction.Pass, gate.Send(F.Down));
    }

    [Fact]
    public void Replay_ThatWindowsInsertsOnlyPartly_IsCounted_AndTheGateStillOpens()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Tap);
        gate.Replayer.Inserts = 1;

        gate.Open(epoch);

        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.ReplayIncomplete));
        Assert.Equal(HookAction.Pass, gate.Send(E.Down));
    }

    // --- A closing key typed while the gate is closed (decision of 2026-11-29) ---

    [Fact]
    public void ABoundaryTypedWhileClosed_IsHeldInTurn()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        gate.Events.Clear();

        HookAction[] actions = gate.Send([Space.Up, .. D.Tap, .. E.Tap, .. F.Tap, Space.Down, Space.Up, .. G.Tap]);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events[7]).Epoch;
        gate.Open(first);
        string[] firstReplay = gate.ReplaySummaries();
        bool secondWatched = gate.Timer.IsRunning;
        HookAction stillClosed = gate.Send(A.Down);
        gate.Open(second);

        Assert.All(actions, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Equal(first.Value + 1, second.Value);
        Assert.Equal(
            ["0x0039 Down vk 20", "0x0039 Up vk 20", "0x0020 Down", "0x0020 Up", "0x0012 Down", "0x0012 Up", "0x0021 Down", "0x0021 Up"],
            firstReplay);
        Assert.True(secondWatched);
        Assert.Equal(HookAction.Swallow, stillClosed);
        Assert.Equal(
            ["0x0039 Down vk 20", "0x0039 Up vk 20", "0x0022 Down", "0x0022 Up", "0x001E Down"],
            gate.Replayer.Batches[^1].Select(GateHarness.Summary));
        Assert.Equal(HookAction.Pass, gate.Send(A.Up));
    }

    [Fact]
    public void ABoundaryTypedWhileClosed_Gets150MsFromWhenTheEarlierClosingOpens()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        gate.Time.Advance(TimeSpan.FromMilliseconds(100));
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down]);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]).Epoch;
        gate.Time.Advance(TimeSpan.FromMilliseconds(40));

        gate.Open(first);
        TimeSpan? due = gate.Timer.Due;
        gate.Time.Advance(TimeSpan.FromMilliseconds(110));
        gate.Gate.OnTimer();
        bool forcedEarly = gate.Events.Events.Any(e => e is GateForceOpened);
        TimeSpan? rest = gate.Timer.Due;
        gate.Time.Advance(TimeSpan.FromMilliseconds(40));
        gate.Gate.OnTimer();

        Assert.Equal(_watchdog, due);
        Assert.False(forcedEarly);
        Assert.Equal(TimeSpan.FromMilliseconds(40), rest);
        Assert.Equal($"GateForceOpened {second.Value}", gate.EventSummaries()[^1]);
    }

    [Fact]
    public void Open_OfALaterClosing_WaitsForTheEarlierOnes()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down, Space.Up, .. G.Tap]);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events.Last(e => e is BoundaryHeld)).Epoch;

        gate.Open(second, replayClosingKey: false);
        bool replayedEarly = gate.Replayer.Batches.Count > 0;
        gate.Open(first);

        Assert.False(replayedEarly);
        Assert.Equal(
            ["0x0039 Down vk 20", "0x0020 Down", "0x0020 Up", "0x0012 Down", "0x0012 Up", "0x0021 Down", "0x0021 Up", "0x0022 Down", "0x0022 Up"],
            gate.ReplaySummaries());
        Assert.False(gate.Timer.IsRunning);
        Assert.Equal(HookAction.Pass, gate.Send(A.Down));
    }

    [Fact]
    public void ABoundaryTypedWhileTheReplayPlays_IsHeld_AndTheReplayStopsBeforeIt()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap]);
        gate.Replayer.During = () => gate.Send(Space.Down, G.Down);

        gate.Open(first);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events.Last(e => e is BoundaryHeld)).Epoch;
        int batches = gate.Replayer.Batches.Count;
        bool secondWatched = gate.Timer.IsRunning;
        gate.Open(second);

        Assert.Equal((first.Value + 1, 1, true), (second.Value, batches, secondWatched));
        Assert.Equal(["0x0039 Down vk 20", "0x0022 Down"], gate.Replayer.Batches[^1].Select(GateHarness.Summary));
    }

    // --- Watchdog ---

    [Fact]
    public void Watchdog_ForceOpensAfter150Ms_ReplayingEveryHeldKeyClosingKeyFirst()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send([Space.Up, .. D.Tap]);

        gate.Time.Advance(_watchdog);
        gate.Gate.OnTimer();

        Assert.Equal($"GateForceOpened {epoch.Value}", gate.EventSummaries()[^1]);
        Assert.Equal(["0x0039 Down vk 20", "0x0039 Up vk 20", "0x0020 Down", "0x0020 Up"], gate.ReplaySummaries());
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.GateForceOpened));
        Assert.Equal([_watchdog], gate.Diagnostics.DurationsOf(KeyboardHookMetric.GateClosed));
        Assert.Equal(HookAction.Pass, gate.Send(E.Down));
    }

    [Fact]
    public void Watchdog_MakesTheEpochStale_AndTheNextClosingGetsTheNextEpoch()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Time.Advance(_watchdog);
        gate.Gate.OnTimer();
        int replayed = gate.Replayer.Keys.Count();

        gate.Open(epoch);
        GateEpoch next = gate.HoldBoundary();

        Assert.Equal(replayed, gate.Replayer.Keys.Count());
        Assert.Equal(epoch.Value + 1, next.Value);
    }

    [Fact]
    public void Watchdog_ThatFiresEarly_WaitsForTheRest()
    {
        var gate = new GateHarness();
        _ = gate.HoldBoundary();
        gate.Time.Advance(TimeSpan.FromMilliseconds(100));

        gate.Gate.OnTimer();

        Assert.Empty(gate.Replayer.Batches);
        Assert.True(gate.Timer.IsRunning);
        Assert.Equal(TimeSpan.FromMilliseconds(50), gate.Timer.Due);
    }

    [Fact]
    public void Watchdog_WithNothingHeld_DoesNothing()
    {
        var gate = new GateHarness();

        gate.Gate.OnTimer();

        Assert.Empty(gate.Events.Events);
        Assert.Empty(gate.Replayer.Batches);
    }

    [Fact]
    public void Watchdog_ThatCannotStart_LetsTheBoundaryPassUnheld()
    {
        var gate = new GateHarness();
        gate.Timer.StartFails = true;
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        Assert.Equal(HookAction.Pass, gate.Send(Space.Down));
        Assert.Equal("0x0039 Space Down None", gate.EventSummaries()[^1]);
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.WatchdogUnavailable));
    }

    // --- Undo pending (decision of 2026-11-29) ---

    [Fact]
    public void UndoPending_HoldsTheNextBackspaceAsAnUndoRequest()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        HookAction[] actions = gate.Send(Backspace.Down, Backspace.Up);
        UndoRequested undo = Assert.IsType<UndoRequested>(gate.Events.Events[0]);
        bool watched = gate.Timer.IsRunning;
        gate.Open(undo.Epoch, replayClosingKey: false);

        Assert.Equal([HookAction.Swallow, HookAction.Swallow], actions);
        Assert.Equal((1, true), (undo.Epoch.Value, watched));
        Assert.Empty(gate.Replayer.Keys);
        Assert.Equal(HookAction.Pass, gate.Send(A.Down));
    }

    [Fact]
    public void UndoPending_HoldsExactlyOneBackspace()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        _ = gate.Send([.. Backspace.Tap, .. Backspace.Tap]);
        gate.Open(Assert.Single(gate.Events.Events.OfType<UndoRequested>()).Epoch, replayClosingKey: false);

        Assert.Equal(["0x000E Down vk 08", "0x000E Up vk 08"], gate.ReplaySummaries());
        Assert.Equal(HookAction.Pass, gate.Send(Backspace.Down));
    }

    [Theory]
    [InlineData("letter")]
    [InlineData("shortcut Backspace")]
    [InlineData("Space")]
    [InlineData("navigation")]
    public void UndoPending_EndsWithAnyOtherNonModifierKey(string key)
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        switch (key)
        {
            case "letter":
                Assert.Equal(HookAction.Pass, gate.Send(A.Down));
                break;
            case "shortcut Backspace":
                gate.WindowsState = KeyStates.LeftCtrl;
                Assert.Equal(HookAction.Pass, gate.Send(Backspace.Down));
                gate.WindowsState = KeyStates.None;
                break;
            case "Space":
                Assert.Equal(HookAction.Pass, gate.Send(Space.Down));
                break;
            case "navigation":
                Assert.Equal(HookAction.Pass, gate.Send(Left.Down));
                break;
        }

        Assert.Equal(HookAction.Pass, gate.Send(Backspace.Down));
        Assert.DoesNotContain(gate.Events.Events, e => e is UndoRequested);
    }

    [Fact]
    public void UndoPending_SurvivesModifierOnlyPresses()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        HookAction[] modifiers = gate.Send(LeftShift.Down, LeftShift.Up);

        Assert.Equal([HookAction.Pass, HookAction.Pass], modifiers);
        Assert.Equal(HookAction.Swallow, gate.Send(Backspace.Down));
        Assert.IsType<UndoRequested>(gate.Events.Events[^1]);
    }

    [Fact]
    public void UndoPending_EndsWithForeignInput()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        _ = gate.Send(A.Down.InjectedWith(marker: 0x1234));

        Assert.Equal(HookAction.Pass, gate.Send(Backspace.Down));
    }

    [Fact]
    public void UndoPending_IsArmedAgainByANewPublication_AndWithdrawnByOneWithout()
    {
        var gate = new GateHarness();
        var undoPending = new GateArming(IsArmed: false, IsUndoPending: true);
        gate.Gate.SetArming(undoPending);
        _ = gate.Send(A.Tap);

        gate.Gate.SetArming(undoPending);
        HookAction armedAgain = gate.Send(Backspace.Down);
        gate.Open(Assert.IsType<UndoRequested>(gate.Events.Events[^1]).Epoch, replayClosingKey: false);
        _ = gate.Send(Backspace.Up);
        gate.Gate.SetArming(undoPending);
        gate.Gate.SetArming(default);
        HookAction withdrawn = gate.Send(Backspace.Down);

        Assert.Equal((HookAction.Swallow, HookAction.Pass), (armedAgain, withdrawn));
    }

    [Fact]
    public void UndoPending_WhileClosed_HoldsTheBackspaceInTurn()
    {
        var gate = new GateHarness();
        GateEpoch boundary = gate.HoldBoundary();
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));

        HookAction backspace = gate.Send(Backspace.Down);
        UndoRequested undo = Assert.IsType<UndoRequested>(gate.Events.Events[^1]);
        gate.Open(boundary, replayClosingKey: false);
        bool undoWatched = gate.Timer.IsRunning;
        gate.Open(undo.Epoch, replayClosingKey: false);

        Assert.Equal((HookAction.Swallow, boundary.Value + 1, true), (backspace, undo.Epoch.Value, undoWatched));
        Assert.Empty(gate.Replayer.Keys);
        Assert.Equal(HookAction.Pass, gate.Send(A.Down));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void AnUndosOpening_CountsTheKeysOfTheTokenItPutBack(int tokenKeys, bool held)
    {
        // ADR-0050: the Space right after the undo ends that token.
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));
        _ = gate.Send(Backspace.Tap);
        GateEpoch undo = Assert.Single(gate.Events.Events.OfType<UndoRequested>()).Epoch;

        gate.Gate.Open(new GateRelease(undo, ReplayClosingKey: false, Layout: null, tokenKeys));

        Assert.Equal(held ? HookAction.Swallow : HookAction.Pass, gate.Send(Space.Down));
    }

    [Theory]
    [InlineData("a letter", true)]
    [InlineData("navigation", false)]
    [InlineData("a boundary", false)]
    [InlineData("foreign input", false)]
    public void KeysDuringAnUndo_CountAfterItsToken_UnlessOneStartedTheCountAgain(string during, bool held)
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));
        _ = gate.Send(Backspace.Tap);
        GateEpoch undo = Assert.Single(gate.Events.Events.OfType<UndoRequested>()).Epoch;
        _ = during switch
        {
            "a letter" => gate.Send(A.Tap),
            "navigation" => gate.Send(Left.Tap),
            "a boundary" => gate.Send(Space.Tap),
            _ => [gate.Send(A.Down.InjectedWith(marker: 0x1234))],
        };

        gate.Gate.Open(new GateRelease(undo, ReplayClosingKey: false, Layout: null, TokenKeys: 1));
        _ = gate.Send(during == "a letter" ? [] : A.Tap);

        Assert.Equal(held ? HookAction.Swallow : HookAction.Pass, gate.Send(Space.Down));
    }

    [Fact]
    public void AStaleOpening_CountsNothing()
    {
        // The watchdog opened the undo's closing first: the Backspace reached the target, and no token is back.
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));
        _ = gate.Send(Backspace.Tap);
        GateEpoch undo = Assert.Single(gate.Events.Events.OfType<UndoRequested>()).Epoch;
        gate.Time.Advance(_watchdog);
        gate.Gate.OnTimer();

        gate.Gate.Open(new GateRelease(undo, ReplayClosingKey: false, Layout: null, TokenKeys: 6));

        Assert.Equal(HookAction.Pass, gate.Send(Space.Down));
    }

    // --- Modifiers of keys typed while the gate is closed (from ticket 011) ---

    [Fact]
    public void QueuedKeys_TakeTheirModifiersFromTheStateAtClosingAndTheQueuedModifierKeys()
    {
        var gate = new GateHarness();
        gate.Arm();
        gate.WindowsState = KeyStates.LeftShift;
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);
        Assert.Equal(HookAction.Swallow, gate.Send(Space.Down));
        gate.Events.Clear();

        // Windows never sees these, so its key state keeps Left Shift down.
        _ = gate.Send(D.Down, LeftShift.Up, E.Down, RightShift.Down, F.Down, RightShift.Up, G.Down);

        Assert.Equal(
            [
                "0x0020 Printable Down Shift", "0x002A LeftShift Up Shift", "0x0012 Printable Down None",
                "0x0036 RightShift Down None", "0x0021 Printable Down Shift", "0x0036 RightShift Up Shift", "0x0022 Printable Down None",
            ],
            gate.EventSummaries());
    }

    [Fact]
    public void QueuedKeys_SeeCapsLockToggledByAQueuedPress_ButNotByItsRepeat()
    {
        var gate = new GateHarness();
        _ = gate.HoldBoundary();
        gate.Events.Clear();

        _ = gate.Send(CapsLock.Down, A.Down, CapsLock.Down, A.Down, CapsLock.Up, CapsLock.Down, A.Down, CapsLock.Up);

        Assert.Equal(
            [ModifierState.CapsLock, ModifierState.CapsLock, ModifierState.None],
            gate.Events.Events.OfType<KeystrokeEvent>()
                .Where(e => e.Keystroke.Kind == KeyKind.Printable && e.Keystroke.Direction == KeyDirection.Down)
                .Select(e => e.Keystroke.Modifiers));
    }

    [Fact]
    public void QueuedKeys_DoNotReadWindowsKeyState()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        int reads = gate.KeyStateReads;

        _ = gate.Send([.. D.Tap, .. E.Tap]);
        int whileClosed = gate.KeyStateReads;
        gate.Open(epoch);
        _ = gate.Send(F.Down);

        Assert.Equal((reads, reads + 1), (whileClosed, gate.KeyStateReads));
    }

    [Fact]
    public void AltGrTypedWhileClosed_IsReportedAsAltGr_AndReplayedWithoutItsLeftCtrl()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Events.Clear();

        HookAction[] actions = gate.Send(AltGrLeftCtrl.Down, RightAlt.Down, Ghe.Down, Ghe.Up, AltGrLeftCtrl.Up, RightAlt.Up);
        gate.Open(epoch);

        Assert.All(actions, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Equal(
            ["0xE038 RightAlt Down None", "0x0016 Printable Down AltGr", "0x0016 Printable Up AltGr", "0xE038 RightAlt Up AltGr"],
            gate.EventSummaries());
        Assert.Equal(["0x0039 Down vk 20", "0xE038 Down vk A5", "0x0016 Down", "0x0016 Up", "0xE038 Up vk A5"], gate.ReplaySummaries());
    }

    [Fact]
    public void AltGrReleasedWhileClosed_LeavesNoCtrlOnTheFollowingKeys()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send(AltGrLeftCtrl.Down);
        gate.WindowsState = KeyStates.LeftCtrl;
        _ = gate.Send(RightAlt.Down);
        gate.WindowsState = KeyStates.LeftCtrl | KeyStates.RightAlt;
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);
        Assert.Equal(HookAction.Swallow, gate.Send(Space.Down));
        gate.Events.Clear();

        _ = gate.Send(AltGrLeftCtrl.Up, RightAlt.Up, D.Down);

        Assert.Equal(["0xE038 RightAlt Up AltGr", "0x0020 Printable Down None"], gate.EventSummaries());
    }

    [Fact]
    public void AnInjectedAltGrLeftCtrl_PassesWhileClosed()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        HookAction[] during = [];
        gate.Replayer.During = () => during = gate.Send(AltGrLeftCtrl.Down.InjectedWith(), RightAlt.Down.InjectedWith(InputMarkers.Replay));

        // Windows' Left Ctrl for a Right Alt that another program (or a test) injected, then for our replayed one.
        HookAction[] foreign = gate.Send(AltGrLeftCtrl.Down.InjectedWith(), AltGrLeftCtrl.Up.InjectedWith());
        gate.Open(epoch);

        Assert.Equal([HookAction.Pass, HookAction.Pass], foreign);
        Assert.Equal([HookAction.Pass, HookAction.Pass], during);
        Assert.Equal(["0x0039 Down vk 20"], gate.ReplaySummaries());
    }

    // --- Injecting a correction (ticket 013) ---

    [Fact]
    public void Inject_UnderTheFirstClosing_SendsTheBatchOnce_AndKeepsTheGateClosed()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();

        InjectionResult result = gate.Inject(epoch, events: 26);

        Assert.Equal((InjectionStatus.Applied, 26, 26), (result.Status, result.RequestedEvents, result.InsertedEvents));
        Assert.Equal(26, Assert.Single(gate.Corrections.Batches).Length);
        Assert.Empty(gate.Replayer.Batches);
        Assert.True(gate.Timer.IsRunning);
        Assert.Equal(HookAction.Swallow, gate.Send(D.Down));
    }

    [Fact]
    public void Inject_RecordsHowLongWindowsTookToInsertTheCorrection()
    {
        // Ticket 006: one injection took 467 ms on windows-latest; this tells Windows' part from the wait for the hook thread.
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Corrections.During = () => gate.Time.Advance(TimeSpan.FromMilliseconds(23));

        _ = gate.Inject(epoch);

        Assert.Equal([TimeSpan.FromMilliseconds(23)], gate.Diagnostics.DurationsOf(KeyboardHookMetric.InjectionSent));
    }

    [Fact]
    public void Inject_RecordsNoDuration_WhenNothingIsSent()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Open(epoch);

        _ = gate.Inject(epoch);

        Assert.Empty(gate.Diagnostics.DurationsOf(KeyboardHookMetric.InjectionSent));
    }

    [Fact]
    public void Inject_ReplacesTheClosingKey_SoOpeningReplaysOnlyTheKeysTypedMeanwhile()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send([Space.Up, .. D.Tap]);
        _ = gate.Inject(epoch);

        // Asked to replay the closing key, as after no action: the correction already sent the boundary.
        gate.Open(epoch, replayClosingKey: true);

        Assert.Equal(["0x0020 Down", "0x0020 Up"], gate.ReplaySummaries());
    }

    [Fact]
    public void Inject_ThenTheWatchdog_ForceOpensWithoutReplayingTheClosingKeyOrItsKeyUp()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Tap);
        _ = gate.Inject(epoch);

        gate.Time.Advance(_watchdog);
        gate.Gate.OnTimer();
        bool reported = gate.Events.Events[^1] is GateForceOpened { Epoch: var forced } && forced == epoch;
        HookAction release = gate.Send(Space.Up);

        Assert.True(reported);
        Assert.Equal(["0x0020 Down", "0x0020 Up"], gate.ReplaySummaries());
        Assert.Equal(HookAction.Swallow, release);
    }

    [Fact]
    public void OnStopping_AfterAnInjection_ReplaysTheHeldKeysWithoutTheClosingKey()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Tap);
        _ = gate.Inject(epoch);

        gate.Gate.OnStopping();

        Assert.Equal(["0x0020 Down", "0x0020 Up"], gate.ReplaySummaries());
    }

    [Fact]
    public void Inject_UnderAnUndoRequest_ReplacesTheBackspace()
    {
        var gate = new GateHarness();
        gate.Gate.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));
        _ = gate.Send(Backspace.Down);
        GateEpoch undo = Assert.IsType<UndoRequested>(gate.Events.Events[0]).Epoch;
        _ = gate.Send(Backspace.Up);

        InjectionResult result = gate.Inject(undo);
        gate.Time.Advance(_watchdog);
        gate.Gate.OnTimer();

        Assert.Equal(InjectionStatus.Applied, result.Status);
        Assert.Empty(gate.Replayer.Keys);
    }

    [Fact]
    public void Inject_UnderAStaleEpoch_SendsNothing_AndReportsGateTimeout()
    {
        var gate = new GateHarness();
        GateEpoch forced = gate.HoldBoundary();
        gate.Time.Advance(_watchdog);
        gate.Gate.OnTimer();
        GateEpoch opened = gate.HoldBoundary();
        gate.Open(opened);

        InjectionResult afterForcedOpening = gate.Inject(forced);
        InjectionResult afterOpening = gate.Inject(opened);
        InjectionResult neverIssued = gate.Inject(new GateEpoch(opened.Value + 1));

        Assert.Equal(
            (InjectionStatus.GateTimeout, 4, 0),
            (afterForcedOpening.Status, afterForcedOpening.RequestedEvents, afterForcedOpening.InsertedEvents));
        Assert.Equal((InjectionStatus.GateTimeout, InjectionStatus.GateTimeout), (afterOpening.Status, neverIssued.Status));
        Assert.Empty(gate.Corrections.Batches);
    }

    [Fact]
    public void Inject_UnderALaterClosing_SendsNothing_AndLeavesItHeld()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down]);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]).Epoch;

        InjectionResult result = gate.Inject(second);
        gate.Open(first);
        gate.Open(second);

        Assert.Equal((InjectionStatus.NotInserted, 4, 0), (result.Status, result.RequestedEvents, result.InsertedEvents));
        Assert.Empty(gate.Corrections.Batches);
        Assert.Equal(["0x0039 Down vk 20"], gate.Replayer.Batches[^1].Select(GateHarness.Summary));
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedLaterClosing));
    }

    [Fact]
    public void Inject_WithoutAHeldGate_SendsAtOnce()
    {
        var gate = new GateHarness();

        InjectionResult result = gate.Inject(heldGate: null);

        Assert.Equal(InjectionStatus.Applied, result.Status);
        Assert.Single(gate.Corrections.Batches);
    }

    [Fact]
    public void Inject_AfterForeignInputWhileClosed_SendsNothing_UntilTheGateHoldsNothing()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        _ = gate.Send(D.Down.InjectedWith(marker: 0x1234));
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap, Space.Down]);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]).Epoch;

        InjectionResult underFirst = gate.Inject(first);
        gate.Open(first);
        InjectionResult underSecond = gate.Inject(second);
        gate.Open(second);
        GateEpoch third = gate.HoldBoundary();
        InjectionResult underThird = gate.Inject(third);

        Assert.Equal(
            (InjectionStatus.NotInserted, InjectionStatus.NotInserted, InjectionStatus.Applied),
            (underFirst.Status, underSecond.Status, underThird.Status));
        Assert.Single(gate.Corrections.Batches);
        Assert.Equal(2, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedForeignInput));
    }

    [Fact]
    public void Inject_AfterForeignInputWhileClosed_LeavesTheClosingKeyToTheOpening()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Down.InjectedWith(marker: 0x1234));

        _ = gate.Inject(epoch);
        gate.Open(epoch, replayClosingKey: true);

        Assert.Equal(["0x0039 Down vk 20"], gate.ReplaySummaries());
    }

    [Fact]
    public void Inject_AfterForeignInputWhileOpen_IsSent()
    {
        var gate = new GateHarness();
        _ = gate.Send(D.Down.InjectedWith(marker: 0x1234));
        GateEpoch epoch = gate.HoldBoundary();

        Assert.Equal(InjectionStatus.Applied, gate.Inject(epoch).Status);
    }

    [Fact]
    public void Inject_AfterAClassifierFaultWhileClosed_SendsNothing()
    {
        var classifier = new FaultyClassifier();
        var gate = new GateHarness(classifier);
        GateEpoch epoch = gate.HoldBoundary();

        // The key passed on as foreign input, ahead of the held ones.
        classifier.Fails = true;
        _ = gate.Send(D.Down);
        classifier.Fails = false;

        Assert.Equal(InjectionStatus.NotInserted, gate.Inject(epoch).Status);
        Assert.Empty(gate.Corrections.Batches);
    }

    [Fact]
    public void Inject_WhenTheForegroundWindowChangedSinceTheClosing_SendsNothing()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Corrections.Foreground = 2;

        InjectionResult result = gate.Inject(epoch);

        Assert.Equal(InjectionStatus.NotInserted, result.Status);
        Assert.Empty(gate.Corrections.Batches);
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedForegroundChanged));
    }

    [Fact]
    public void Inject_WithoutAForegroundWindowAtTheClosing_SendsNothing()
    {
        var gate = new GateHarness();
        gate.Corrections.Foreground = 0;
        GateEpoch epoch = gate.HoldBoundary();

        Assert.Equal(InjectionStatus.NotInserted, gate.Inject(epoch).Status);
        Assert.Empty(gate.Corrections.Batches);
    }

    [Fact]
    public void Inject_ComparesTheForegroundWindowAtItsOwnClosing()
    {
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();
        gate.Corrections.Foreground = 2;
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down]);
        GateEpoch second = Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]).Epoch;

        InjectionResult underFirst = gate.Inject(first);
        gate.Open(first);
        InjectionResult underSecond = gate.Inject(second);

        Assert.Equal((InjectionStatus.NotInserted, InjectionStatus.Applied), (underFirst.Status, underSecond.Status));
    }

    [Fact]
    public void Inject_WhileCtrlAltOrWinIsDown_SendsNothing_AlsoWithoutAHeldGate()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Corrections.ShortcutModifierDown = true;

        InjectionResult underTheClosing = gate.Inject(epoch);
        InjectionResult withoutAHeldGate = gate.Inject(heldGate: null);

        Assert.Equal((InjectionStatus.NotInserted, InjectionStatus.NotInserted), (underTheClosing.Status, withoutAHeldGate.Status));
        Assert.Empty(gate.Corrections.Batches);
        Assert.Equal(2, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedShortcutModifier));
    }

    [Fact]
    public void Inject_ThatWindowsInsertsOnlyPartly_IsPartial_AndTheClosingKeyIsNotReplayed()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Corrections.Inserts = 3;

        InjectionResult result = gate.Inject(epoch, events: 26);
        gate.Open(epoch, replayClosingKey: true);

        Assert.Equal((InjectionStatus.Partial, 26, 3), (result.Status, result.RequestedEvents, result.InsertedEvents));
        Assert.Empty(gate.Replayer.Keys);
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionIncomplete));
    }

    [Fact]
    public void Inject_ThatWindowsBlocks_IsNotInserted_AndTheOpeningStillReplaysTheClosingKey()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        gate.Corrections.Inserts = 0;

        InjectionResult result = gate.Inject(epoch);
        gate.Open(epoch, replayClosingKey: true);

        Assert.Equal((InjectionStatus.NotInserted, 4, 0), (result.Status, result.RequestedEvents, result.InsertedEvents));
        Assert.Equal(["0x0039 Down vk 20"], gate.ReplaySummaries());
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionIncomplete));
    }

    [Fact]
    public void KeysTypedDuringTheInjection_AreHeld_AndFollowIt()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        HookAction[] during = [];
        gate.Corrections.During = () => during = gate.Send([.. E.Tap]);

        _ = gate.Inject(epoch);
        gate.Open(epoch, replayClosingKey: false);

        Assert.Equal([HookAction.Swallow, HookAction.Swallow], during);
        Assert.Equal(["0x0012 Down", "0x0012 Up"], gate.ReplaySummaries());
    }

    // --- Counting ---

    [Fact]
    public void ForeignInput_ResetsTheCount()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap, D.Down.InjectedWith(marker: 0x1234)]);

        Assert.Equal(HookAction.Pass, gate.Send(Space.Down));
    }

    [Fact]
    public async Task SetArming_FromAnotherThread_IsSeenByTheNextKeyEvent()
    {
        var gate = new GateHarness();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        await Task.Run(() => gate.Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: false)), TestContext.Current.CancellationToken);

        Assert.Equal(HookAction.Swallow, gate.Send(Space.Down));
    }

    // --- Faults and stopping (fail-open, ADR-0016) ---

    [Fact]
    public void AClassifierFault_PassesTheKeyAndReportsForeignInput_AlsoWhileClosed()
    {
        var classifier = new FaultyClassifier();
        var gate = new GateHarness(classifier);

        classifier.Fails = true;
        HookAction open = gate.Send(A.Down);
        string reported = gate.EventSummaries()[^1];
        classifier.Fails = false;
        GateEpoch epoch = gate.HoldBoundary();
        classifier.Fails = true;
        HookAction closed = gate.Send(D.Down);
        classifier.Fails = false;
        gate.Open(epoch);

        Assert.Equal((HookAction.Pass, "ForeignInput", HookAction.Pass), (open, reported, closed));
        Assert.Equal(2, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.CallbackFault));
        Assert.Equal(["0x0039 Down vk 20"], gate.ReplaySummaries());
    }

    [Fact]
    public void OnStopping_ReplaysEveryClosingInTurn_ReportingEachAsForceOpened()
    {
        var gate = new GateHarness();
        _ = gate.HoldBoundary();
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down, .. G.Tap]);

        gate.Gate.OnStopping();

        Assert.Equal(["GateForceOpened 1", "GateForceOpened 2"], gate.Events.Events.OfType<GateForceOpened>().Select(GateHarness.Summary));
        Assert.Equal(
            [
                "0x0039 Down vk 20", "0x0020 Down", "0x0020 Up", "0x0012 Down", "0x0012 Up", "0x0021 Down", "0x0021 Up",
                "0x0039 Down vk 20", "0x0022 Down", "0x0022 Up",
            ],
            gate.ReplaySummaries());
        Assert.False(gate.Timer.IsRunning);
        Assert.Equal(HookAction.Pass, gate.Send(A.Down));
    }

    [Fact]
    public void OnFault_ReplaysWhatIsHeld_AndCountsTheFault()
    {
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(D.Tap);

        gate.Gate.OnFault();

        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.GateFault));
        Assert.Equal($"GateForceOpened {epoch.Value}", gate.EventSummaries()[^1]);
        Assert.Equal(["0x0039 Down vk 20", "0x0020 Down", "0x0020 Up"], gate.ReplaySummaries());
        Assert.Equal(HookAction.Pass, gate.Send(E.Down));
    }
}
