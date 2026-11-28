namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// What a key is for, as classified by the platform adapter; never a virtual key (ADR-0021). The groups of ADR-0021
/// are flattened: <c>Boundary{Space, Enter, Tab}</c> and <c>Modifier{which}</c> have one value per key, see
/// <see cref="KeyKindExtensions"/>.
/// </summary>
public enum KeyKind
{
    /// <summary>Any key not covered by another kind (Insert, Print Screen, media keys, …). Also the default value.</summary>
    Other = 0,

    /// <summary>A key that types text in the alphanumeric block; what it types comes from a <see cref="LayoutMap"/>.</summary>
    Printable,

    /// <summary>The Space bar: a word boundary.</summary>
    Space,

    /// <summary>Enter, on the main block or the numpad: a word boundary.</summary>
    Enter,

    /// <summary>Tab: a word boundary.</summary>
    Tab,

    /// <summary>Backspace.</summary>
    Backspace,

    /// <summary>Arrows, Home, End, Page Up, Page Down.</summary>
    Navigation,

    /// <summary>Delete.</summary>
    Delete,

    /// <summary>Escape.</summary>
    Escape,

    /// <summary>Left Shift.</summary>
    LeftShift,

    /// <summary>Right Shift.</summary>
    RightShift,

    /// <summary>Left Ctrl. The synthetic Left Ctrl that Windows sends with AltGr is folded into <see cref="RightAlt"/> and never reported.</summary>
    LeftCtrl,

    /// <summary>Right Ctrl.</summary>
    RightCtrl,

    /// <summary>Left Alt.</summary>
    LeftAlt,

    /// <summary>Right Alt. On layouts with AltGr it acts as AltGr, reported as <see cref="ModifierState.AltGr"/>.</summary>
    RightAlt,

    /// <summary>Left Windows (or Command) key.</summary>
    LeftWin,

    /// <summary>Right Windows (or Command) key.</summary>
    RightWin,

    /// <summary>Caps Lock. Its toggle state is reported in <see cref="ModifierState.CapsLock"/>.</summary>
    CapsLock,

    /// <summary>F1 to F24.</summary>
    Function,
}
