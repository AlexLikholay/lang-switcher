namespace LangSwitcher.Platform.Abstractions;

/// <summary>What one key produces in one modifier state of a layout: an entry of a <see cref="LayoutMap"/>.</summary>
/// <param name="Code">The key.</param>
/// <param name="Modifiers">The modifier state; only <see cref="LayoutMap.RenderingModifiers"/> take part.</param>
/// <param name="Text">
/// The character or characters the key types (a ligature or a surrogate pair is more than one <see cref="char"/>);
/// for a dead key, the character it shows by itself (e.g. an accent).
/// </param>
/// <param name="IsDeadKey">Whether the key is a dead key: it types nothing by itself but changes the next key.</param>
public readonly record struct LayoutMapEntry(ScanCode Code, ModifierState Modifiers, string Text, bool IsDeadKey);
