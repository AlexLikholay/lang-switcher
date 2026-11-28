namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// The modifiers held, and the Caps Lock toggle, when a key is pressed or released, not counting that key's own
/// change (ADR-0021). Left and right keys are not told apart here; <see cref="KeyKind"/> does that.
/// </summary>
[Flags]
public enum ModifierState
{
    /// <summary>No modifier held, Caps Lock off.</summary>
    None = 0,

    /// <summary>Either Shift key.</summary>
    Shift = 1 << 0,

    /// <summary>Either Ctrl key. Not set for the synthetic Left Ctrl of AltGr.</summary>
    Ctrl = 1 << 1,

    /// <summary>Either Alt key, when it does not act as AltGr.</summary>
    Alt = 1 << 2,

    /// <summary>AltGr (Right Alt on layouts that have it), instead of Ctrl and Alt.</summary>
    AltGr = 1 << 3,

    /// <summary>Either Windows (or Command) key.</summary>
    Win = 1 << 4,

    /// <summary>The Caps Lock toggle is on.</summary>
    CapsLock = 1 << 5,
}
