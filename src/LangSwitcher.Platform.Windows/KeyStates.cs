namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The modifier keys Windows has down, and the Caps Lock toggle, before the key event being classified (ticket 011).
/// Read on the hook thread with <see cref="KeyboardStateReader"/>.
/// </summary>
[Flags]
internal enum KeyStates
{
    None = 0,
    LeftShift = 1 << 0,
    RightShift = 1 << 1,
    LeftCtrl = 1 << 2,
    RightCtrl = 1 << 3,
    LeftAlt = 1 << 4,
    RightAlt = 1 << 5,
    LeftWin = 1 << 6,
    RightWin = 1 << 7,

    /// <summary>The Caps Lock toggle is on (whether or not the key is held).</summary>
    CapsLockOn = 1 << 8,
}
