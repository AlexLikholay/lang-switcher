using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

/// <summary>Hotkey chords, conditions and bindings of ADR-0040 (ticket 074).</summary>
public sealed class KeyChordTests
{
    private static readonly ScanCode _k = new(0x25, IsExtended: false);

    [Fact]
    public void AChord_HasValueEquality_AndPrintsItsModifiersAndKey()
    {
        var chord = new KeyChord(ModifierState.Ctrl | ModifierState.Alt, _k);

        Assert.Equal(new KeyChord(ModifierState.Alt | ModifierState.Ctrl, _k), chord);
        Assert.NotEqual(new KeyChord(ModifierState.Ctrl, _k), chord);
        Assert.Equal("Ctrl+Alt+0x0025", chord.ToString());
        Assert.Equal("0x0045", new KeyChord(ModifierState.None, new ScanCode(0x45, IsExtended: false)).ToString());
    }

    [Theory]
    [InlineData(ModifierState.AltGr)]
    [InlineData(ModifierState.CapsLock)]
    [InlineData(ModifierState.Ctrl | ModifierState.AltGr)]
    public void AChord_RejectsModifiersOtherThanCtrlAltShiftWin(ModifierState modifiers) =>
        Assert.Throws<ArgumentException>(() => new KeyChord(modifiers, _k));

    [Theory]
    [InlineData(0x2A, false)] // Left Shift
    [InlineData(0x36, false)] // Right Shift
    [InlineData(0x36, true)]
    [InlineData(0x1D, false)] // Left Ctrl
    [InlineData(0x1D, true)]  // Right Ctrl
    [InlineData(0x38, false)] // Left Alt
    [InlineData(0x38, true)]  // Right Alt
    [InlineData(0x5B, true)]  // Left Win
    [InlineData(0x5C, true)]  // Right Win
    [InlineData(0x3A, false)] // Caps Lock
    [InlineData(0x00, false)] // no key
    public void AChord_RejectsAModifierKeyOrNoKey(byte makeCode, bool extended) =>
        Assert.Throws<ArgumentException>(() => new KeyChord(ModifierState.Ctrl, new ScanCode(makeCode, extended)));

    [Fact]
    public void ACondition_IsInactiveByDefault_AndFollowsWhatIsSet()
    {
        var condition = new HotkeyCondition();

        bool before = condition.IsActive;
        condition.IsActive = true;

        Assert.False(before);
        Assert.True(condition.IsActive);
        Assert.True(new HotkeyCondition(isActive: true).IsActive);
    }

    [Fact]
    public void HotkeyPressed_HasValueEquality()
    {
        Assert.Equal(new HotkeyPressed(Hotkey.Pause), new HotkeyPressed(Hotkey.Pause));
        Assert.NotEqual(new HotkeyPressed(Hotkey.Pause), new HotkeyPressed(Hotkey.AddLastWord));
    }
}
