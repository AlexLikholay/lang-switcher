namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// A hotkey chord (CONTEXT, ADR-0040): a key pressed with exactly the modifiers <see cref="Modifiers"/>. The key is named
/// by its scan code, its physical place, so the chord is the same under every layout (<c>Ctrl+K</c> is <c>Ctrl+Л</c> on
/// a Cyrillic layout). A modifier key is never a chord's key.
/// </summary>
public readonly record struct KeyChord
{
    /// <summary>The modifiers a chord may have; either side of each counts.</summary>
    public const ModifierState ChordModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Shift | ModifierState.Win;

    /// <summary>Creates a chord.</summary>
    /// <param name="modifiers">The modifiers held with the key: Ctrl, Alt, Shift and Win only.</param>
    /// <param name="key">The key's scan code.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="modifiers"/> has AltGr or Caps Lock, or <paramref name="key"/> is no key or a modifier key.
    /// </exception>
    public KeyChord(ModifierState modifiers, ScanCode key)
    {
        if ((modifiers & ~ChordModifiers) != 0)
        {
            throw new ArgumentException("A chord's modifiers are Ctrl, Alt, Shift and Win.", nameof(modifiers));
        }

        if (key.MakeCode == 0 || IsModifierKey(key))
        {
            throw new ArgumentException("A chord's key is no modifier key: Ctrl and Shift are never swallowed.", nameof(key));
        }

        (Modifiers, Key) = (modifiers, key);
    }

    /// <summary>The modifiers held with the key.</summary>
    public ModifierState Modifiers { get; }

    /// <summary>The key.</summary>
    public ScanCode Key { get; }

    /// <summary>The chord as its modifiers and the key's scan code, e.g. <c>Ctrl+Alt+0x0025</c>.</summary>
    /// <returns>The chord's text.</returns>
    public override string ToString() =>
        string.Concat(
            (Modifiers & ModifierState.Ctrl) != 0 ? "Ctrl+" : "",
            (Modifiers & ModifierState.Alt) != 0 ? "Alt+" : "",
            (Modifiers & ModifierState.Shift) != 0 ? "Shift+" : "",
            (Modifiers & ModifierState.Win) != 0 ? "Win+" : "",
            Key.ToString());

    /// <summary>
    /// Whether a scan code is a modifier key: Shift, Ctrl, Alt, Win (either side), or Caps Lock. Right Shift is reported
    /// either way (ADR-0021).
    /// </summary>
    private static bool IsModifierKey(ScanCode key) => key.MakeCode switch
    {
        0x2A or 0x36 or 0x1D or 0x38 or 0x3A => true, // Shift, Right Shift, Ctrl, Alt, Caps Lock
        0x5B or 0x5C => key.IsExtended,                // Win
        _ => false,
    };
}

/// <summary>
/// A flag that keeps a hotkey chord swallowed only while it is active (the phase-2 seam, ADR-0019, ADR-0040): accepting a
/// suggestion only while one is shown. Set from any thread; read by the keyboard source at each key.
/// </summary>
public sealed class HotkeyCondition
{
    private volatile bool _isActive;

    /// <summary>Creates a condition.</summary>
    /// <param name="isActive">Whether it is active at first.</param>
    public HotkeyCondition(bool isActive = false) => _isActive = isActive;

    /// <summary>Whether the chord is swallowed and reported now; while it is not, the chord is ordinary input.</summary>
    public bool IsActive
    {
        get => _isActive;
        set => _isActive = value;
    }
}

/// <summary>A hotkey assigned to a chord (<see cref="IKeyboardSource.SetHotkeys"/>, ADR-0040).</summary>
/// <param name="Hotkey">The hotkey reported when the chord fires.</param>
/// <param name="Chord">The chord.</param>
/// <param name="Condition">While given and inactive, the chord is ordinary input.</param>
public sealed record HotkeyBinding(Hotkey Hotkey, KeyChord Chord, HotkeyCondition? Condition = null);
