using LangSwitcher.Platform.Abstractions;
using static LangSwitcher.Platform.Windows.Tests.HookKey;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The gate's buffer reset triggers that are no keys (ticket 073): a mouse button down and the user's layout switch reset
/// the printable-key count and end undo pending, as foreign input does; a mouse button down while keys are held refuses
/// corrections until the gate holds nothing (from 013). A chord that could switch the layout, held with the keys after it,
/// leaves the boundaries after it unheld until the gate holds nothing (decision of 2026-12-11).
/// </summary>
public sealed class InputGateResetTests
{
    private static readonly LayoutId _russian = new("00000419");

    private static readonly Dictionary<string, HookKeyEvent[]> _switchChords = new()
    {
        ["Alt+Shift"] = [LeftAlt.Down, LeftShift.Down, LeftShift.Up, LeftAlt.Up],
        ["Shift+Alt"] = [LeftShift.Down, LeftAlt.Down, LeftAlt.Up, LeftShift.Up],
        ["Ctrl+Shift"] = [LeftCtrl.Down, LeftShift.Down, LeftShift.Up, LeftCtrl.Up],
        ["Win+Space"] = [LeftWin.Down, Space.Down, Space.Up, LeftWin.Up],
        ["Ctrl+Shift+1"] = [LeftCtrl.Down, LeftShift.Down, .. new HookKey(0x31, 0x02).Tap, LeftShift.Up, LeftCtrl.Up],
        ["the grave accent, where Windows switches with it"] = Grave.Tap,
    };

    private static readonly Dictionary<string, HookKeyEvent[]> _noSwitchChords = new()
    {
        ["a capital letter"] = [LeftShift.Down, .. G.Tap, LeftShift.Up],
        ["Shift alone"] = LeftShift.Tap,
        ["Caps Lock"] = CapsLock.Tap,
        ["the grave accent, where Windows does not switch with it"] = Grave.Tap,
    };

    public static TheoryData<string> SwitchChords => [.. _switchChords.Keys];

    public static TheoryData<string> NoSwitchChords => [.. _noSwitchChords.Keys];

    // --- Mouse button down ---

    [Fact]
    public void AMouseButtonDown_IsReported_AndResetsTheCount()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        gate.Gate.OnMouseButtonDown();
        HookAction space = gate.Send(Space.Down);

        Assert.Equal(HookAction.Pass, space);
        Assert.IsType<MouseDown>(gate.Events.Events[^2]);
        Assert.DoesNotContain(gate.Events.Events, e => e is BoundaryHeld);
    }

    [Fact]
    public void TheMouseButtonsUp_IsReported_AndResetsNothing()
    {
        // Ticket 034: only the press is a buffer reset trigger.
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        gate.Gate.OnMouseButtonsUp();
        HookAction space = gate.Send(Space.Down);

        Assert.Equal(HookAction.Swallow, space);
        Assert.IsType<MouseUp>(gate.Events.Events[^2]);
        Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]);
    }

    [Fact]
    public void AMouseButtonDown_EndsUndoPending()
    {
        var gate = new GateHarness();
        gate.Arm(undoPending: true);

        gate.Gate.OnMouseButtonDown();
        HookAction backspace = gate.Send(Backspace.Down);

        Assert.Equal(HookAction.Pass, backspace);
        Assert.DoesNotContain(gate.Events.Events, e => e is UndoRequested);
    }

    [Fact]
    public void AMouseButtonDownWhileKeysAreHeld_RefusesTheCorrection_UntilTheGateHoldsNothing()
    {
        // The click may have moved the caret before the correction lands (from 013).
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();

        gate.Gate.OnMouseButtonDown();
        InjectionResult refused = gate.Inject(first);
        gate.Open(first);
        GateEpoch second = gate.HoldBoundary();
        InjectionResult applied = gate.Inject(second);

        Assert.Equal(InjectionStatus.NotInserted, refused.Status);
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedMouseDown));
        Assert.Equal(InjectionStatus.Applied, applied.Status);
    }

    [Fact]
    public void AMouseButtonDownWhileTheGateHoldsNothing_RefusesNoCorrection()
    {
        var gate = new GateHarness();
        gate.Gate.OnMouseButtonDown();
        GateEpoch epoch = gate.HoldBoundary();

        Assert.Equal(InjectionStatus.Applied, gate.Inject(epoch).Status);
    }

    // --- Input the hooks missed (ticket 075) ---

    [Fact]
    public void InputTheHooksMissed_IsReportedAsForeignInput_AndResetsTheCount()
    {
        // The engine never saw those keys: its buffer no longer matches the text (decision of 2026-12-13).
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        gate.Gate.OnInputMissed();
        HookAction space = gate.Send(Space.Down);

        Assert.Equal(HookAction.Pass, space);
        Assert.IsType<ForeignInput>(gate.Events.Events[^2]);
        Assert.DoesNotContain(gate.Events.Events, e => e is BoundaryHeld);
    }

    [Fact]
    public void InputTheHooksMissed_EndsUndoPending()
    {
        var gate = new GateHarness();
        gate.Arm(undoPending: true);

        gate.Gate.OnInputMissed();
        HookAction backspace = gate.Send(Backspace.Down);

        Assert.Equal(HookAction.Pass, backspace);
        Assert.DoesNotContain(gate.Events.Events, e => e is UndoRequested);
    }

    [Fact]
    public void InputTheHooksMissedWhileKeysAreHeld_RefusesTheCorrection_UntilTheGateHoldsNothing()
    {
        // The missed keys reached the target ahead of the held ones, as foreign input does (from 013).
        var gate = new GateHarness();
        GateEpoch first = gate.HoldBoundary();

        gate.Gate.OnInputMissed();
        InjectionResult refused = gate.Inject(first);
        gate.Open(first);
        GateEpoch second = gate.HoldBoundary();
        InjectionResult applied = gate.Inject(second);

        Assert.Equal(InjectionStatus.NotInserted, refused.Status);
        Assert.Equal(1, gate.Diagnostics.CountOf(KeyboardHookDiagnostic.InjectionRefusedForeignInput));
        Assert.Equal(InjectionStatus.Applied, applied.Status);
    }

    // --- The layout of the input with the keyboard focus ---

    [Fact]
    public void TheUsersLayoutSwitch_IsReportedBeforeTheKeyAtWhichTheGateSawIt_AndResetsTheCount()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send(A.Tap);

        // The switch resets the count at B, so B alone counts: 1 key, under the 2 the gate holds from (ADR-0049).
        gate.Layouts.Next = new LayoutChanged(_russian, IsUserInitiated: true);
        _ = gate.Send(B.Tap);
        HookAction space = gate.Send(Space.Down);

        Assert.Equal(
            ["0x001E Printable Down None", "0x001E Printable Up None", "LayoutChanged", "0x0030 Printable Down None"],
            gate.EventSummaries()[..4]);
        Assert.Equal(HookAction.Pass, space);
    }

    [Fact]
    public void ALayoutChangeThatIsNotTheUsers_IsReported_AndKeepsTheCount()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap]);

        gate.Layouts.Next = new LayoutChanged(_russian, IsUserInitiated: false);
        _ = gate.Send(C.Tap);
        HookAction space = gate.Send(Space.Down);

        Assert.Contains(gate.Events.Events, e => e is LayoutChanged { IsUserInitiated: false });
        Assert.Equal(HookAction.Swallow, space);
    }

    [Fact]
    public void TheUsersLayoutSwitch_EndsUndoPending()
    {
        var gate = new GateHarness();
        gate.Arm(undoPending: true);

        gate.Layouts.Next = new LayoutChanged(_russian, IsUserInitiated: true);
        HookAction backspace = gate.Send(Backspace.Down);

        Assert.Equal(HookAction.Pass, backspace);
        Assert.DoesNotContain(gate.Events.Events, e => e is UndoRequested);
    }

    [Fact]
    public void TheLayout_IsCheckedAtPhysicalKeyDownsOnly()
    {
        var gate = new GateHarness();

        _ = gate.Send(A.Down, A.Up, B.Down.InjectedWith(InputMarkers.Replay), B.Down.InjectedWith(marker: 0x1234), LeftShift.Down, LeftShift.Up);

        // A and Left Shift: key-ups, own input and foreign input are not checked.
        Assert.Equal(2, gate.Layouts.Checks);
    }

    [Fact]
    public void TheLayout_IsCheckedOnEveryTick()
    {
        var gate = new GateHarness();
        gate.Arm();
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);

        gate.Layouts.Next = new LayoutChanged(_russian, IsUserInitiated: true);
        gate.Gate.OnTick();
        HookAction space = gate.Send(Space.Down);

        Assert.IsType<LayoutChanged>(gate.Events.Events[^2]);
        Assert.Equal(HookAction.Pass, space);
    }

    // --- A chord that could switch the layout, held ---

    [Fact]
    public void AltShiftHeldWithTheKeysAfterIt_LeavesTheBoundariesAfterItUnheld_UntilTheGateHoldsNothing()
    {
        // The switch happens in the target only when the gate replays the chord: a token typed after it must not be
        // decided in the layout read before the switch (from 057; decision of 2026-12-11).
        var gate = new GateHarness();
        GateEpoch epoch = gate.HoldBoundary();
        _ = gate.Send(Space.Up, LeftAlt.Down, LeftShift.Down, LeftShift.Up, LeftAlt.Up);

        HookAction[] typed = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down, Space.Up]);
        gate.Open(epoch);
        _ = gate.Send([.. A.Tap, .. B.Tap, .. C.Tap]);
        HookAction afterOpening = gate.Send(Space.Down);

        Assert.All(typed, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Single(gate.Events.Events, e => e is BoundaryHeld { Epoch.Value: 1 });
        Assert.Contains("0x0039 Space Down None", gate.EventSummaries());
        Assert.Equal(2, gate.ReplaySummaries().Count(key => key == "0x0039 Down vk 20"));
        Assert.Equal(HookAction.Swallow, afterOpening);
        Assert.Equal("BoundaryHeld 2 0x0039", gate.EventSummaries()[^1]);
    }

    [Theory]
    [MemberData(nameof(SwitchChords))]
    public void AChordThatCouldSwitchTheLayout_LeavesTheNextBoundaryUnheld(string chord)
    {
        var gate = new GateHarness(graveKeySwitchesLayouts: true);
        _ = gate.HoldBoundary();
        _ = gate.Send(Space.Up);

        _ = gate.Send(_switchChords[chord]);
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down]);

        Assert.Single(gate.Events.Events, e => e is BoundaryHeld);
    }

    [Theory]
    [MemberData(nameof(NoSwitchChords))]
    public void KeysThatCannotSwitchTheLayout_LeaveTheNextBoundaryHeld(string keys)
    {
        var gate = new GateHarness();
        _ = gate.HoldBoundary();
        _ = gate.Send(Space.Up);

        _ = gate.Send(_noSwitchChords[keys]);
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap, Space.Down]);

        Assert.Equal(2, gate.Events.Events.Count(e => e is BoundaryHeld));
    }

    [Fact]
    public void AltShiftWhileTheGateHoldsNothing_LeavesTheNextBoundaryHeld()
    {
        // The switch reaches the target at once; the hook sees it at the next key-down.
        var gate = new GateHarness();
        gate.Arm();

        _ = gate.Send(LeftAlt.Down, LeftShift.Down, LeftShift.Up, LeftAlt.Up);
        _ = gate.Send([.. D.Tap, .. E.Tap, .. F.Tap]);

        Assert.Equal(HookAction.Swallow, gate.Send(Space.Down));
    }
}
