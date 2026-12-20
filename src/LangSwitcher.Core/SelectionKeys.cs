using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// What a key does to a selection in every ordinary text field (ADR-0043, ticket 034), for the deletion rule. A key is told
/// by its kind, or by the letter it types: a shortcut's by the current layout's where it types Latin letters, else by the
/// key's place on a US keyboard, as Windows names the keys of Cyrillic layouts.
/// </summary>
internal static class SelectionKeys
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    private static readonly ScanCode _insert = new(0x52, IsExtended: true);
    private static readonly ScanCode _usA = new(0x1E, IsExtended: false);
    private static readonly ScanCode _usV = new(0x2F, IsExtended: false);

    /// <summary>Whether a key-down may change the selection and leaves the text: a navigation key, with Shift or Ctrl or alone, or Ctrl+A.</summary>
    /// <param name="key">The key-down.</param>
    /// <param name="layout">The current layout's map; null where it is not installed.</param>
    internal static bool MaySelect(in Keystroke key, LayoutMap? layout) => key.Kind switch
    {
        KeyKind.Navigation => (Modifiers(key) & ~(ModifierState.Shift | ModifierState.Ctrl)) == 0,
        KeyKind.Printable => Modifiers(key) == ModifierState.Ctrl && IsLetter(key.Code, 'a', _usA, layout),
        _ => false,
    };

    /// <summary>
    /// Whether a key-down deletes the selection in one of the rule's ways: Delete, a key that types text over it, Ctrl+V or
    /// Shift+Insert. Not Backspace, nor a cut.
    /// </summary>
    /// <param name="key">The key-down.</param>
    /// <param name="layout">The current layout's map; null where it is not installed.</param>
    internal static bool Deletes(in Keystroke key, LayoutMap? layout) => key.Kind switch
    {
        KeyKind.Delete => Modifiers(key) == ModifierState.None,
        KeyKind.Printable when Modifiers(key) == ModifierState.Ctrl => IsLetter(key.Code, 'v', _usV, layout),
        KeyKind.Printable => (key.Modifiers & ShortcutModifiers) == 0 && layout?.Lookup(key.Code, key.Modifiers) is { IsDeadKey: false },
        KeyKind.Other => key.Code == _insert && Modifiers(key) == ModifierState.Shift,
        _ => false,
    };

    private static ModifierState Modifiers(in Keystroke key) => key.Modifiers & ~ModifierState.CapsLock;

    private static bool IsLetter(ScanCode code, char letter, ScanCode onUs, LayoutMap? layout) =>
        layout is not null
        && (layout.Lookup(code, ModifierState.None) is { Text: [var typed] } && char.IsAscii(typed) ? typed == letter : code == onUs);
}
