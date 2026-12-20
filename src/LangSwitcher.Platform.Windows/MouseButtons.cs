namespace LangSwitcher.Platform.Windows;

/// <summary>What a mouse message means for the buttons held (<see cref="MouseButtons"/>).</summary>
internal enum MouseButtonChange
{
    /// <summary>No button changed, or one went up while another is still down.</summary>
    None,

    /// <summary>A button went down.</summary>
    Down,

    /// <summary>The last button that was down went up.</summary>
    AllUp,
}

/// <summary>
/// Which mouse buttons are down, by the messages of the low-level mouse hook (ticket 034), so that a selection the user drags
/// is over only once no button is down. A release the hook missed leaves its button counted as down until that button is
/// released again: the selection is then not read, which is safe. Used on the hook thread only.
/// </summary>
internal struct MouseButtons
{
    /// <summary>The buttons down, a bit for each; the two extra buttons share one.</summary>
    private int _down;

    /// <summary>Follows a message of the mouse hook.</summary>
    /// <param name="message">The message.</param>
    /// <returns>What it changed.</returns>
    internal MouseButtonChange Follow(uint message) => message switch
    {
        NativeMethods.LeftButtonDownMessage => Press(1),
        NativeMethods.LeftButtonUpMessage => Release(1),
        NativeMethods.RightButtonDownMessage => Press(2),
        NativeMethods.RightButtonUpMessage => Release(2),
        NativeMethods.MiddleButtonDownMessage => Press(4),
        NativeMethods.MiddleButtonUpMessage => Release(4),
        NativeMethods.ExtraButtonDownMessage => Press(8),
        NativeMethods.ExtraButtonUpMessage => Release(8),
        _ => MouseButtonChange.None,
    };

    private MouseButtonChange Press(int button)
    {
        _down |= button;
        return MouseButtonChange.Down;
    }

    private MouseButtonChange Release(int button)
    {
        _down &= ~button;
        return _down == 0 ? MouseButtonChange.AllUp : MouseButtonChange.None;
    }
}
