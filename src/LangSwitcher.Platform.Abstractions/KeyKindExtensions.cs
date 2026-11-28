namespace LangSwitcher.Platform.Abstractions;

/// <summary>The groups of ADR-0021's key kinds: boundaries and modifiers.</summary>
public static class KeyKindExtensions
{
    /// <summary>Whether the key is a word boundary: Space, Enter or Tab.</summary>
    /// <param name="kind">The key kind.</param>
    /// <returns><see langword="true"/> for <see cref="KeyKind.Space"/>, <see cref="KeyKind.Enter"/> and <see cref="KeyKind.Tab"/>.</returns>
    public static bool IsBoundary(this KeyKind kind) => kind.ToBoundaryKind() != BoundaryKind.None;

    /// <summary>The boundary a key stands for.</summary>
    /// <param name="kind">The key kind.</param>
    /// <returns>The matching boundary kind, or <see cref="BoundaryKind.None"/> for a key that is not a word boundary.</returns>
    public static BoundaryKind ToBoundaryKind(this KeyKind kind) => kind switch
    {
        KeyKind.Space => BoundaryKind.Space,
        KeyKind.Enter => BoundaryKind.Enter,
        KeyKind.Tab => BoundaryKind.Tab,
        _ => BoundaryKind.None,
    };

    /// <summary>
    /// Whether the key is a modifier (Shift, Ctrl, Alt, Windows, Caps Lock). Pressing or releasing one alone is no
    /// buffer reset trigger and does not close the undo window (ADR-0021).
    /// </summary>
    /// <param name="kind">The key kind.</param>
    /// <returns><see langword="true"/> for the modifier keys.</returns>
    public static bool IsModifier(this KeyKind kind) => kind switch
    {
        KeyKind.LeftShift or KeyKind.RightShift
            or KeyKind.LeftCtrl or KeyKind.RightCtrl
            or KeyKind.LeftAlt or KeyKind.RightAlt
            or KeyKind.LeftWin or KeyKind.RightWin
            or KeyKind.CapsLock => true,
        _ => false,
    };
}
