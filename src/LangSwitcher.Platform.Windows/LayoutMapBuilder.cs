using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>Builds the layout map of one layout from what its keys type (ARCHITECTURE §5.2, ADR-0003).</summary>
internal static class LayoutMapBuilder
{
    /// <summary>The rendering modifier states: {none, Shift, AltGr, Shift+AltGr} × Caps Lock {off, on}.</summary>
    internal static IReadOnlyList<ModifierState> RenderingStates { get; } =
    [
        ModifierState.None,
        ModifierState.Shift,
        ModifierState.AltGr,
        ModifierState.Shift | ModifierState.AltGr,
        ModifierState.CapsLock,
        ModifierState.Shift | ModifierState.CapsLock,
        ModifierState.AltGr | ModifierState.CapsLock,
        ModifierState.Shift | ModifierState.AltGr | ModifierState.CapsLock,
    ];

    /// <summary>
    /// The map of the alphanumeric block in every rendering state; <see langword="null"/> when a dead key is pending
    /// in the layout before or after, because the pending dead key would have combined with the translated keys
    /// (decision of 2026-11-29, ticket 010).
    /// </summary>
    internal static LayoutMap? Build(IKeyTranslator translator)
    {
        if (DeadKeyIsPending(translator))
        {
            return null;
        }

        var entries = new List<LayoutMapEntry>();
        foreach (ScanCode key in AlphanumericBlock.Keys)
        {
            foreach (ModifierState modifiers in RenderingStates)
            {
                // A key that types nothing, or a control character (not text), has no entry: it renders nothing.
                KeyTranslation translation = translator.Translate(key, modifiers);
                if (translation.Text is { Length: > 0 } text && !text.Any(char.IsControl))
                {
                    entries.Add(new LayoutMapEntry(key, modifiers, text, translation.IsDeadKey));
                }
            }
        }

        // A dead key the user pressed meanwhile has combined with the keys translated after it.
        return DeadKeyIsPending(translator) ? null : new LayoutMap(entries);
    }

    /// <summary>A pending dead key combines with Space into the character it shows by itself; otherwise Space types a space.</summary>
    private static bool DeadKeyIsPending(IKeyTranslator translator) =>
        translator.Translate(AlphanumericBlock.Space, ModifierState.None) is not { Text: " ", IsDeadKey: false };
}
