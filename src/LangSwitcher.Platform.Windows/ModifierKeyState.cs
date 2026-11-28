using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>The keyboard-state array that <c>ToUnicodeEx</c> reads: one byte per virtual key.</summary>
internal static class ModifierKeyState
{
    /// <summary>The high bit of a byte: the key is held down.</summary>
    private const byte Down = 0x80;

    /// <summary>The low bit of a byte: a toggle key is on. <c>ToUnicodeEx</c> reads it for Caps Lock only.</summary>
    private const byte Toggled = 0x01;

    private const int VirtualKeyShift = 0x10; // VK_SHIFT: either Shift
    private const int VirtualKeyControl = 0x11; // VK_CONTROL: either Ctrl
    private const int VirtualKeyMenu = 0x12; // VK_MENU: either Alt
    private const int VirtualKeyCapital = 0x14; // VK_CAPITAL: Caps Lock
    private const int VirtualKeyLeftShift = 0xA0; // VK_LSHIFT
    private const int VirtualKeyLeftControl = 0xA2; // VK_LCONTROL
    private const int VirtualKeyRightMenu = 0xA5; // VK_RMENU: Right Alt

    /// <summary>Fills a 256-byte keyboard state that holds exactly the given rendering modifiers.</summary>
    /// <param name="modifiers">A combination of <see cref="LayoutMap.RenderingModifiers"/>: Shift, AltGr, Caps Lock.</param>
    /// <param name="keyState">The 256 bytes, indexed by virtual key.</param>
    internal static void Fill(ModifierState modifiers, Span<byte> keyState)
    {
        keyState.Clear();

        // Layouts look up their modifiers by the generic keys; the left and right keys are set as a real keyboard
        // state has them, so that no layout sees a half-pressed modifier.
        if ((modifiers & ModifierState.Shift) != 0)
        {
            keyState[VirtualKeyShift] = Down;
            keyState[VirtualKeyLeftShift] = Down;
        }

        // To Windows AltGr is Ctrl+Alt: the keyboard sends a synthetic Left Ctrl with Right Alt.
        if ((modifiers & ModifierState.AltGr) != 0)
        {
            keyState[VirtualKeyControl] = Down;
            keyState[VirtualKeyLeftControl] = Down;
            keyState[VirtualKeyMenu] = Down;
            keyState[VirtualKeyRightMenu] = Down;
        }

        // Caps Lock is a toggle: it is on, not held.
        if ((modifiers & ModifierState.CapsLock) != 0)
        {
            keyState[VirtualKeyCapital] = Toggled;
        }
    }
}
