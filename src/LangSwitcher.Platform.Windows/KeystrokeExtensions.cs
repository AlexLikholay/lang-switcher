using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>What the input gate reads from a keystroke (ticket 012).</summary>
internal static class KeystrokeExtensions
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    /// <summary>
    /// Whether the key is pressed with Ctrl, Alt or Win held: a shortcut (CONTEXT), a buffer reset trigger that is never
    /// text, a word boundary to hold or an undo request. Shift, AltGr and Caps Lock make no shortcut.
    /// </summary>
    internal static bool IsShortcut(this in Keystroke keystroke) => (keystroke.Modifiers & ShortcutModifiers) != 0;
}
