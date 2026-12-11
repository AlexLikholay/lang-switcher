using LangSwitcher.Platform.Abstractions;
using static LangSwitcher.Platform.Windows.Tests.HookKey;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Hotkey chords and the key capture in the input gate (ADR-0040, ticket 074). The key of an assigned chord pressed with
/// exactly its modifiers is swallowed with its auto-repeat and release, never reported as a keystroke, and reported as
/// <see cref="HotkeyPressed"/> once the chord's keys are up; it leaves the printable-key count and undo pending as they
/// were. While a fired chord's Ctrl, Alt or Win is down, a mask key goes to the target. A key capture swallows every
/// physical key and hands it over with the modifiers held; no chord fires meanwhile.
/// </summary>
public sealed class InputGateHotkeyTests
{
    private static readonly KeyChord _ctrlK = new(ModifierState.Ctrl, K.Code);
    private static readonly KeyChord _altK = new(ModifierState.Alt, K.Code);
    private static readonly KeyChord _pause = new(ModifierState.None, Pause.Code);

    private static readonly Dictionary<string, (KeyStates State, HookKeyEvent[] Keys)> _ordinaryChords = new()
    {
        ["an unassigned chord"] = (KeyStates.LeftCtrl, [LeftCtrl.Down, .. J.Tap, LeftCtrl.Up]),
        ["the key alone"] = (KeyStates.None, K.Tap),
        ["the key with one more modifier"] = (KeyStates.LeftCtrl | KeyStates.LeftShift, [LeftCtrl.Down, LeftShift.Down, .. K.Tap, LeftShift.Up, LeftCtrl.Up]),
        ["the key with another modifier"] = (KeyStates.LeftAlt, [LeftAlt.Down, .. K.Tap, LeftAlt.Up]),
    };

    public static TheoryData<string> OrdinaryChords => [.. _ordinaryChords.Keys];

    [Fact]
    public void AnAssignedChord_IsSwallowed_WithItsRepeatAndRelease_AndReportedOnceItsKeysAreUp()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ConvertSelection, _ctrlK));

        HookAction ctrlDown = gate.Send(LeftCtrl.Down);
        gate.WindowsState = KeyStates.LeftCtrl;
        HookAction[] chordKey = gate.Send(K.Down, K.Down, K.Up);
        int eventsBeforeCtrlUp = gate.Events.Events.Count;
        HookAction ctrlUp = gate.Send(LeftCtrl.Up);
        gate.WindowsState = KeyStates.None;

        Assert.Equal(HookAction.Pass, ctrlDown);
        Assert.All(chordKey, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Equal(HookAction.Pass, ctrlUp);
        Assert.Equal(1, eventsBeforeCtrlUp);
        Assert.Equal(["0x001D LeftCtrl Down None", "0x001D LeftCtrl Up Ctrl", "HotkeyPressed ConvertSelection"], gate.EventSummaries());
    }

    [Fact]
    public void WhenItsModifierIsReleasedFirst_TheChordIsReportedWithItsKeysRelease()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.AddLastWord, _ctrlK));

        _ = gate.Send(LeftCtrl.Down);
        gate.WindowsState = KeyStates.LeftCtrl;
        _ = gate.Send(K.Down);
        _ = gate.Send(LeftCtrl.Up);
        gate.WindowsState = KeyStates.None;
        string[] beforeKeyUp = gate.EventSummaries();
        HookAction keyUp = gate.Send(K.Up);

        Assert.Equal(HookAction.Swallow, keyUp);
        Assert.Equal(["0x001D LeftCtrl Down None", "0x001D LeftCtrl Up Ctrl"], beforeKeyUp);
        Assert.Equal("HotkeyPressed AddLastWord", gate.EventSummaries()[^1]);
    }

    [Fact]
    public void Pause_AsAChordWithoutModifiers_IsSwallowed_AndReportedAtItsRelease()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ManualConversion, _pause));

        HookAction[] actions = gate.Send(Pause.Down, Pause.Down, Pause.Up);

        Assert.All(actions, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Equal(["HotkeyPressed ManualConversion"], gate.EventSummaries());
        Assert.Empty(gate.Posted);
    }

    [Theory]
    [MemberData(nameof(OrdinaryChords))]
    public void AChordThatIsNotAssigned_IsOrdinaryInput(string chord)
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ConvertSelection, _ctrlK));
        (KeyStates state, HookKeyEvent[] keys) = _ordinaryChords[chord];
        gate.WindowsState = state;

        HookAction[] actions = gate.Send(keys);

        Assert.All(actions, action => Assert.Equal(HookAction.Pass, action));
        Assert.Equal(2, gate.Events.Events.Count(e => e is KeystrokeEvent { Keystroke.Code: var code } && code == K.Code || e is KeystrokeEvent { Keystroke.Code: var j } && j == J.Code));
        Assert.DoesNotContain(gate.Events.Events, e => e is HotkeyPressed);
        Assert.Empty(gate.Posted);
    }

    [Fact]
    public void AltGrWithTheKey_IsNoCtrlAltChord()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ConvertSelection, new KeyChord(ModifierState.Ctrl | ModifierState.Alt, K.Code)));
        _ = gate.Send(AltGrLeftCtrl.Down);
        gate.WindowsState = KeyStates.LeftCtrl;
        _ = gate.Send(RightAlt.Down);
        gate.WindowsState = KeyStates.LeftCtrl | KeyStates.RightAlt;

        HookAction[] actions = gate.Send(K.Down, K.Up);

        Assert.All(actions, action => Assert.Equal(HookAction.Pass, action));
        Assert.Equal(["0xE038 RightAlt Down None", "0x0025 Printable Down AltGr", "0x0025 Printable Up AltGr"], gate.EventSummaries());
    }

    [Fact]
    public void AChordWithoutModifiers_DoesNotFireWithAltGr()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ManualConversion, _pause));
        _ = gate.Send(AltGrLeftCtrl.Down);
        gate.WindowsState = KeyStates.LeftCtrl;
        _ = gate.Send(RightAlt.Down);
        gate.WindowsState = KeyStates.LeftCtrl | KeyStates.RightAlt;

        HookAction[] actions = gate.Send(Pause.Down, Pause.Up);

        Assert.All(actions, action => Assert.Equal(HookAction.Pass, action));
        Assert.DoesNotContain(gate.Events.Events, e => e is HotkeyPressed);
    }

    [Fact]
    public void AChord_LeavesTheCountAsItWas()
    {
        // a, b, the chord, c: three printable keys, so the Space after them is held.
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ManualConversion, _pause));
        gate.Arm();

        _ = gate.Send([.. A.Tap, .. B.Tap, .. Pause.Tap, .. C.Tap]);
        HookAction space = gate.Send(Space.Down);

        Assert.Equal(HookAction.Swallow, space);
        Assert.IsType<BoundaryHeld>(gate.Events.Events[^1]);
    }

    [Fact]
    public void AChord_LeavesUndoPending()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ManualConversion, _pause));
        gate.Arm(undoPending: true);

        _ = gate.Send(Pause.Tap);
        HookAction backspace = gate.Send(Backspace.Down);

        Assert.Equal(HookAction.Swallow, backspace);
        Assert.IsType<UndoRequested>(gate.Events.Events[^1]);
    }

    [Fact]
    public void AChordWithCtrlAltOrWin_SendsAMaskKeyOutsideTheCallback_WhileItsModifierIsDown()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.Pause, _altK));

        _ = gate.Send(LeftAlt.Down);
        gate.WindowsState = KeyStates.LeftAlt;
        _ = gate.Send(K.Down);
        bool sentInTheCallback = gate.Replayer.Batches.Count > 0;
        gate.RunPosted();

        Assert.False(sentInTheCallback);
        Assert.Equal([["0x0000 Down vk E8", "0x0000 Up vk E8"]], gate.Replayer.Batches.Select(batch => batch.Select(GateHarness.Summary).ToArray()));
    }

    [Fact]
    public void AChordWithShiftOnly_SendsNoMaskKey()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.Pause, new KeyChord(ModifierState.Shift, F5.Code)));

        _ = gate.Send(LeftShift.Down);
        gate.WindowsState = KeyStates.LeftShift;
        HookAction f5 = gate.Send(F5.Down);

        Assert.Equal(HookAction.Swallow, f5);
        Assert.Empty(gate.Posted);
    }

    [Fact]
    public void AChordTypedWhileTheGateHoldsKeys_IsNotHeld_ButItsMaskKeyIsHeldInItsPlace()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.Pause, _ctrlK));
        GateEpoch epoch = gate.HoldBoundary();
        gate.Events.Clear();

        HookAction[] actions = gate.Send(LeftCtrl.Down, K.Down, K.Up, LeftCtrl.Up);
        string[] events = gate.EventSummaries();
        gate.Open(epoch);

        Assert.All(actions, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Empty(gate.Posted);
        Assert.Equal(["0x001D LeftCtrl Down None", "0x001D LeftCtrl Up Ctrl", "HotkeyPressed Pause"], events);
        Assert.Equal(
            ["0x0039 Down vk 20", "0x001D Down vk A2", "0x0000 Down vk E8", "0x0000 Up vk E8", "0x001D Up vk A2"],
            gate.ReplaySummaries());
    }

    [Fact]
    public void AChordWithACondition_IsSwallowedOnlyWhileTheConditionIsActive()
    {
        var condition = new HotkeyCondition();
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.AcceptTypoFix, _pause, condition));

        HookAction[] inactive = gate.Send(Pause.Tap);
        condition.IsActive = true;
        HookAction[] active = gate.Send(Pause.Tap);

        Assert.Equal([HookAction.Pass, HookAction.Pass], inactive);
        Assert.Equal([HookAction.Swallow, HookAction.Swallow], active);
        Assert.Equal(["0x0045 Other Down None", "0x0045 Other Up None", "HotkeyPressed AcceptTypoFix"], gate.EventSummaries());
    }

    [Fact]
    public void SetHotkeys_ReplacesTheBindings_AndRejectsAChordAssignedTwice()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.Pause, _pause));

        gate.Gate.SetHotkeys([]);
        HookAction[] unassigned = gate.Send(Pause.Tap);

        Assert.Equal([HookAction.Pass, HookAction.Pass], unassigned);
        Assert.Throws<ArgumentException>(() => gate.Gate.SetHotkeys([new(Hotkey.Pause, _pause), new(Hotkey.ManualConversion, _pause)]));
        Assert.Throws<ArgumentNullException>(() => gate.Gate.SetHotkeys(null!));
    }

    // --- Key capture ---

    [Fact]
    public void ACapture_SwallowsEveryPhysicalKey_AndHandsItOverWithTheModifiersHeld_ReportingNothing()
    {
        GateHarness gate = WithHotkeys(new HotkeyBinding(Hotkey.ConvertSelection, _ctrlK));
        using KeyCapture capture = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));

        HookAction[] actions = gate.Send(LeftCtrl.Down, K.Down, K.Up, LeftCtrl.Up, RightCtrl.Down, RightCtrl.Up);

        Assert.All(actions, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Empty(gate.Events.Events);
        Assert.Equal(
            [
                "0x001D LeftCtrl Down None", "0x0025 Printable Down Ctrl", "0x0025 Printable Up Ctrl", "0x001D LeftCtrl Up Ctrl",
                "0xE01D RightCtrl Down None", "0xE01D RightCtrl Up Ctrl",
            ],
            Captured(capture));
    }

    [Fact]
    public void ACapture_PassesTheReleaseOfAKeyPressedBeforeItOpened()
    {
        var gate = new GateHarness();
        _ = gate.Send(Enter.Down);
        using KeyCapture capture = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));

        HookAction enterUp = gate.Send(Enter.Up);

        Assert.Equal(HookAction.Pass, enterUp);
        Assert.Empty(Captured(capture));
        Assert.Equal(["0x001C Enter Down None", "0x001C Enter Up None"], gate.EventSummaries());
    }

    [Fact]
    public void ACapture_TakesAltGrsLeftCtrlWithItsRightAlt_ButPassesTheReleaseOfAnAltGrPressedBeforeIt()
    {
        var gate = new GateHarness();
        _ = gate.Send(AltGrLeftCtrl.Down, RightAlt.Down);
        gate.WindowsState = KeyStates.LeftCtrl | KeyStates.RightAlt;
        using KeyCapture capture = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));

        HookAction[] before = gate.Send(AltGrLeftCtrl.Up, RightAlt.Up);
        gate.WindowsState = KeyStates.None;
        HookAction[] during = gate.Send(AltGrLeftCtrl.Down, RightAlt.Down, AltGrLeftCtrl.Up, RightAlt.Up);

        Assert.Equal([HookAction.Pass, HookAction.Pass], before);
        Assert.All(during, action => Assert.Equal(HookAction.Swallow, action));
        Assert.Equal(["0xE038 RightAlt Down None", "0xE038 RightAlt Up AltGr"], Captured(capture));
    }

    [Fact]
    public void AClosedCapture_LetsKeysPassAgain_ButStillSwallowsTheReleaseOfAKeyItSwallowed()
    {
        var gate = new GateHarness();
        KeyCapture capture = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));
        _ = gate.Send(A.Down);

        capture.Dispose();
        HookAction aUp = gate.Send(A.Up);
        HookAction[] b = gate.Send(B.Tap);

        Assert.False(capture.IsOpen);
        Assert.Equal(HookAction.Swallow, aUp);
        Assert.Equal([HookAction.Pass, HookAction.Pass], b);
        Assert.Equal(["0x0030 Printable Down None", "0x0030 Printable Up None"], gate.EventSummaries());
        Assert.Equal(["0x001E Printable Down None"], Captured(capture));
        Assert.True(capture.Keys.Completion.IsCompleted);
    }

    [Fact]
    public void ACapture_EndsByItselfAfterItsLongestDuration()
    {
        var gate = new GateHarness();
        using KeyCapture capture = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));
        _ = gate.Send(A.Tap);

        gate.Time.Advance(TimeSpan.FromSeconds(30));
        gate.Gate.OnTick();
        HookAction[] b = gate.Send(B.Tap);

        Assert.False(capture.IsOpen);
        Assert.Equal([HookAction.Pass, HookAction.Pass], b);
        Assert.Equal(["0x001E Printable Down None", "0x001E Printable Up None"], Captured(capture));
    }

    [Fact]
    public void ANewCapture_EndsTheOneBefore()
    {
        var gate = new GateHarness();
        KeyCapture first = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));

        using KeyCapture second = gate.Gate.OpenCapture(TimeSpan.FromSeconds(30));
        _ = gate.Send(A.Tap);

        Assert.False(first.IsOpen);
        Assert.Empty(Captured(first));
        Assert.Equal(["0x001E Printable Down None", "0x001E Printable Up None"], Captured(second));
    }

    private static GateHarness WithHotkeys(params HotkeyBinding[] bindings)
    {
        var gate = new GateHarness();
        gate.Gate.SetHotkeys(bindings);
        return gate;
    }

    private static string[] Captured(KeyCapture capture)
    {
        List<string> keys = [];
        while (capture.Keys.TryRead(out Keystroke key))
        {
            keys.Add($"{key.Code} {key.Kind} {key.Direction} {key.Modifiers}");
        }

        return [.. keys];
    }
}
