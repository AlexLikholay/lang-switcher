using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>What one key types in one modifier state of a layout, as Windows translates it.</summary>
/// <param name="Text">The characters typed; for a dead key, the character it shows by itself. Empty or null: nothing.</param>
/// <param name="IsDeadKey">Whether the key is a dead key.</param>
internal readonly record struct KeyTranslation(string? Text, bool IsDeadKey);

/// <summary>Translates keys of one layout; <see cref="ToUnicodeExTranslator"/> asks Windows.</summary>
internal interface IKeyTranslator
{
    /// <summary>What a key types in a modifier state, read without changing the keyboard state.</summary>
    KeyTranslation Translate(ScanCode key, ModifierState modifiers);
}
