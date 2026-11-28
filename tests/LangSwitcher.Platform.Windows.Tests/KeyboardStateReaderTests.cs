namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Which keys a Windows keyboard state (<c>GetKeyboardState</c>: one byte per virtual key) holds (ticket 011).</summary>
public sealed class KeyboardStateReaderTests
{
    private const byte Down = 0x80;
    private const byte Toggled = 0x01;

    [Theory]
    [InlineData(0xA0, (int)KeyStates.LeftShift)]
    [InlineData(0xA1, (int)KeyStates.RightShift)]
    [InlineData(0xA2, (int)KeyStates.LeftCtrl)]
    [InlineData(0xA3, (int)KeyStates.RightCtrl)]
    [InlineData(0xA4, (int)KeyStates.LeftAlt)]
    [InlineData(0xA5, (int)KeyStates.RightAlt)]
    [InlineData(0x5B, (int)KeyStates.LeftWin)]
    [InlineData(0x5C, (int)KeyStates.RightWin)]
    public void From_ReadsAHeldModifierKey(int virtualKey, int held)
    {
        byte[] state = new byte[256];
        state[virtualKey] = Down;

        Assert.Equal((KeyStates)held, KeyboardStateReader.From(state));
    }

    [Fact]
    public void From_ReadsTheCapsLockToggleNotTheKey()
    {
        byte[] toggled = new byte[256];
        toggled[0x14] = Toggled;
        byte[] heldButOff = new byte[256];
        heldButOff[0x14] = Down;

        Assert.Equal((KeyStates.CapsLockOn, KeyStates.None), (KeyboardStateReader.From(toggled), KeyboardStateReader.From(heldButOff)));
    }

    [Fact]
    public void From_IgnoresTheToggleBitOfOtherKeysAndTheGenericModifiers()
    {
        // Windows flips the low bit of every key on each press; VK_SHIFT, VK_CONTROL and VK_MENU mirror both sides.
        byte[] state = new byte[256];
        state[0xA0] = Toggled;
        state[0x10] = Down;
        state[0x11] = Down;
        state[0x12] = Down;
        state[0x41] = Down;

        Assert.Equal(KeyStates.None, KeyboardStateReader.From(state));
    }

    [Fact]
    public void From_CombinesKeys()
    {
        byte[] state = new byte[256];
        state[0xA1] = Down;
        state[0xA2] = Down | Toggled;
        state[0x5C] = Down;
        state[0x14] = Toggled;

        Assert.Equal(
            KeyStates.RightShift | KeyStates.LeftCtrl | KeyStates.RightWin | KeyStates.CapsLockOn,
            KeyboardStateReader.From(state));
    }
}
