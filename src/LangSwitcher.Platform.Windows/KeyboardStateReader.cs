using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>Reads which modifier keys Windows has down and whether Caps Lock is on (ticket 011).</summary>
internal static class KeyboardStateReader
{
    /// <summary>The high bit of a byte of the keyboard state: the key is down.</summary>
    private const byte Down = 0x80;

    /// <summary>The low bit: a toggle key is on. Windows flips it for every key on each press; only Caps Lock's counts.</summary>
    private const byte Toggled = 0x01;

    private const int VirtualKeyCapital = 0x14;

    /// <summary>The virtual keys of the left and right modifier keys, and what each is.</summary>
    private static readonly (int VirtualKey, KeyStates Key)[] _modifierKeys =
    [
        (0xA0, KeyStates.LeftShift), // VK_LSHIFT
        (0xA1, KeyStates.RightShift), // VK_RSHIFT
        (0xA2, KeyStates.LeftCtrl), // VK_LCONTROL
        (0xA3, KeyStates.RightCtrl), // VK_RCONTROL
        (0xA4, KeyStates.LeftAlt), // VK_LMENU
        (0xA5, KeyStates.RightAlt), // VK_RMENU
        (0x5B, KeyStates.LeftWin), // VK_LWIN
        (0x5C, KeyStates.RightWin), // VK_RWIN
    ];

    /// <summary>
    /// The keys of the calling thread's keyboard state. Read in the low-level hook callback, it is Windows' state after
    /// the previous key event and before the current one, whatever produced the events (measured in ticket 011; the
    /// <c>RequiresDesktop</c> tests check it on every run).
    /// </summary>
    /// <exception cref="Win32Exception">Windows could not provide the keyboard state.</exception>
    internal static KeyStates Read()
    {
        // GetKeyState brings the thread's keyboard state up to date first: GetKeyboardState alone returns it as of the
        // thread's last input message, and the hook thread never gets one (measured in ticket 011). That first call is
        // most of what the callback costs (tens of microseconds); the second is cheap.
        _ = NativeMethods.GetKeyState(VirtualKeyCapital);
        Span<byte> keyboardState = stackalloc byte[256];
        if (!NativeMethods.GetKeyboardState(keyboardState))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return From(keyboardState);
    }

    /// <summary>The keys in a keyboard state (<c>GetKeyboardState</c>: one byte per virtual key).</summary>
    internal static KeyStates From(ReadOnlySpan<byte> keyboardState)
    {
        KeyStates held = KeyStates.None;
        foreach ((int virtualKey, KeyStates key) in _modifierKeys)
        {
            if ((keyboardState[virtualKey] & Down) != 0)
            {
                held |= key;
            }
        }

        return (keyboardState[VirtualKeyCapital] & Toggled) != 0 ? held | KeyStates.CapsLockOn : held;
    }
}
