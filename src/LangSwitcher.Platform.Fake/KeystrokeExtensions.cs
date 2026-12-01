using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>Facts about a keystroke that the fake platform's parts share.</summary>
internal static class KeystrokeExtensions
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    /// <summary>Whether the key is pressed while Ctrl, Alt or Win is held (CONTEXT: shortcut); Shift, AltGr and Caps Lock do not count.</summary>
    /// <param name="keystroke">The keystroke.</param>
    /// <returns><see langword="true"/> for a shortcut.</returns>
    internal static bool IsShortcut(this in Keystroke keystroke) => (keystroke.Modifiers & ShortcutModifiers) != 0;
}
