using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The detector of double Right Ctrl (ADR-0014, ticket 028; decision of 2026-12-04): two taps of Right Ctrl alone, each held
/// at most 300 ms, the second pressed at most 300 ms after the first was released, with no other key-down and no buffer
/// reset trigger between; it fires on the second release. Times are the keystrokes' own, in milliseconds.
/// </summary>
public sealed class ManualConversionHotkeyTests
{
    private readonly ManualConversionHotkey _hotkey = new(KeyKind.RightCtrl, ManualConversionHotkey.DefaultInterval);

    [Fact]
    public void TwoQuickTaps_FireOnTheSecondRelease()
    {
        Assert.Equal([false, false, false, true], Observe(Down(0), Up(80), Down(200), Up(280)));
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void TheSecondPress_ComesAtMost300MsAfterTheFirstRelease(int pause, bool fires)
    {
        Assert.Equal(fires, Observe(Down(0), Up(50), Down(50 + pause), Up(100 + pause)).Last());
    }

    [Fact]
    public void Taps400MsApart_AreNoHotkey()
    {
        Assert.DoesNotContain(true, Observe(Down(0), Up(50), Down(450), Up(500)));
    }

    [Fact]
    public void ATapTooLateToBeTheSecond_IsTheFirstOfANewHotkey()
    {
        Assert.Equal([false, false, false, false, false, true], Observe(Down(0), Up(50), Down(450), Up(500), Down(600), Up(650)));
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void APressHeldLongerThan300Ms_IsNoTap(int held, bool fires)
    {
        Assert.Equal(fires, Observe(Down(0), Up(held), Down(held + 50), Up(held + 100)).Last());
        Assert.Equal(fires, Observe(Down(1000), Up(1050), Down(1100), Up(1100 + held)).Last());
    }

    [Fact]
    public void AnotherKeyDown_BetweenTheTaps_IsNoHotkey()
    {
        // A letter, and a modifier: Shift pressed between the taps is not Right Ctrl alone.
        Assert.DoesNotContain(true, Observe(Down(0), Up(50), Key(KeyKind.Printable, 60), Down(100), Up(150)));
        Assert.DoesNotContain(true, Observe(Down(1000), Up(1050), Key(KeyKind.LeftShift, 1060), Down(1100), Up(1150)));
        Assert.DoesNotContain(true, Observe(Down(2000), Key(KeyKind.Printable, 2010), Up(2050), Down(2100), Up(2150)));
    }

    [Fact]
    public void AKeyUpOfAnotherKey_ChangesNothing()
    {
        // The last letter of a word typed fast is released after Right Ctrl went down.
        Assert.True(Observe(Down(0), Key(KeyKind.Printable, 10, KeyDirection.Up), Up(50), Down(100), Up(150)).Last());
    }

    [Fact]
    public void RightCtrlsAutoRepeat_ChangesNothing()
    {
        Assert.True(Observe(Down(0), Down(30), Up(60), Down(100), Down(130), Up(160)).Last());
    }

    [Fact]
    public void RightCtrlPressedWithAnotherModifierHeld_IsNoTap()
    {
        Assert.DoesNotContain(true, Observe(Down(0, ModifierState.Shift), Up(50), Down(100), Up(150)));
        Assert.DoesNotContain(true, Observe(Down(1000), Up(1050), Down(1100, ModifierState.Ctrl), Up(1150)));
    }

    [Fact]
    public void LeftCtrl_IsNoRightCtrl()
    {
        Assert.DoesNotContain(
            true,
            Observe(Key(KeyKind.LeftCtrl, 0), Key(KeyKind.LeftCtrl, 50, KeyDirection.Up), Key(KeyKind.LeftCtrl, 100), Key(KeyKind.LeftCtrl, 150, KeyDirection.Up)));
    }

    [Theory]
    [MemberData(nameof(ResetTriggers))]
    public void AResetTrigger_BetweenTheTaps_IsNoHotkey(string trigger)
    {
        InputEvent reset = trigger switch
        {
            "mouse button down" => new MouseDown(),
            "foreign input" => new ForeignInput(),
            "the user's layout switch" => new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: true),
            _ => new BoundaryHeld(Key(KeyKind.Space, 60).Keystroke, new GateEpoch(1)),
        };

        Assert.DoesNotContain(true, Observe(Down(0), Up(50), reset, Down(100), Up(150)));
    }

    [Fact]
    public void AFocusChange_BetweenTheTaps_IsNoHotkey()
    {
        _ = Observe(Down(0), Up(50));
        _hotkey.Reset();

        Assert.DoesNotContain(true, Observe(Down(100), Up(150)));
    }

    [Fact]
    public void TheEnginesOwnLayoutSwitch_AndAForcedOpening_ChangeNothing()
    {
        Assert.True(Observe(Down(0), Up(50), new LayoutChanged(Layouts.Russian.Id, IsUserInitiated: false), new GateForceOpened(new GateEpoch(1)), Down(100), Up(150)).Last());
    }

    [Fact]
    public void FourTaps_AreTwoHotkeys_AndThreeOne()
    {
        Assert.Equal([false, false, false, true, false, false, false, true], Observe(Down(0), Up(40), Down(80), Up(120), Down(160), Up(200), Down(240), Up(280)));
        Assert.Equal([false, false, false, true, false, false], Observe(Down(1000), Up(1040), Down(1080), Up(1120), Down(1160), Up(1200)));
    }

    [Fact]
    public void AReleaseWithoutItsPress_ChangesNothing()
    {
        // Right Ctrl went down before the engine ran, or in a shortcut whose other key reset the detector.
        Assert.Equal([false, false, false, false, true], Observe(Up(0), Down(100), Up(150), Down(200), Up(250)));
        Assert.DoesNotContain(true, Observe(Down(1000), Key(KeyKind.Printable, 1010), Up(1050), Down(1100), Up(1150)));
    }

    [Fact]
    public void AHotkeyThePlatformReported_BetweenTheTaps_IsNoHotkey()
    {
        // ADR-0040: a chord's event is no key, but the user pressed keys between the taps.
        Assert.DoesNotContain(true, Observe(Down(0), Up(50), new HotkeyPressed(Hotkey.AddLastWord), Down(100), Up(150)));
    }

    [Fact]
    public void WithRightShiftAsItsKey_RightShiftFires_AndRightCtrlDoesNot()
    {
        // Ticket 074 (ADR-0040): the key is the engine settings'.
        var hotkey = new ManualConversionHotkey(KeyKind.RightShift, ManualConversionHotkey.DefaultInterval);
        KeystrokeEvent Shift(KeyDirection direction, long at) => new(new Keystroke(
            Code(KeyKind.RightShift), KeyKind.RightShift, direction == KeyDirection.Up ? ModifierState.Shift : ModifierState.None, direction, at));

        bool[] rightShift = [.. new[] { Shift(KeyDirection.Down, 0), Shift(KeyDirection.Up, 50), Shift(KeyDirection.Down, 100), Shift(KeyDirection.Up, 150) }.Select(hotkey.Observe)];
        bool[] rightCtrl = [.. new[] { Down(1000), Up(1050), Down(1100), Up(1150) }.Select(hotkey.Observe)];

        Assert.Equal([false, false, false, true], rightShift);
        Assert.DoesNotContain(true, rightCtrl);
    }

    [Fact]
    public void WithoutAKey_NothingFires()
    {
        var hotkey = new ManualConversionHotkey(key: null, ManualConversionHotkey.DefaultInterval);

        Assert.DoesNotContain(true, new[] { Down(0), Up(50), Down(100), Up(150) }.Select(hotkey.Observe));
    }

    public static TheoryData<string> ResetTriggers => ["mouse button down", "foreign input", "the user's layout switch", "a held boundary"];

    private bool[] Observe(params InputEvent[] events) => [.. events.Select(_hotkey.Observe)];

    private static KeystrokeEvent Down(long at, ModifierState modifiers = ModifierState.None) =>
        new(new Keystroke(Code(KeyKind.RightCtrl), KeyKind.RightCtrl, modifiers, KeyDirection.Down, at));

    // A key-up carries the modifiers held before it, its own included.
    private static KeystrokeEvent Up(long at) =>
        new(new Keystroke(Code(KeyKind.RightCtrl), KeyKind.RightCtrl, ModifierState.Ctrl, KeyDirection.Up, at));

    private static KeystrokeEvent Key(KeyKind kind, long at, KeyDirection direction = KeyDirection.Down) =>
        new(new Keystroke(kind == KeyKind.Printable ? ScanCode.FromValue(0x1E) : Code(kind), kind, ModifierState.None, direction, at));

    private static ScanCode Code(KeyKind kind) => Typing.Press(kind).Code;
}
