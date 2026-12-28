using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// An exception's key sequence as the user reads and writes it (ticket 096): the text its keys type in a layout, in lower
/// case, as an exception keeps neither Shift nor Caps Lock (ADR-0025).
/// </summary>
internal static class ExceptionText
{
    /// <summary>The modifier states a character is looked for in, the plainest first.</summary>
    private static readonly ModifierState[] _states = [ModifierState.None, ModifierState.Shift, ModifierState.AltGr, ModifierState.Shift | ModifierState.AltGr];

    /// <summary>The text the keys type in a layout; null where one of them types nothing there.</summary>
    internal static string? Render(IReadOnlyList<ExceptionKey> keys, LayoutMap map)
    {
        string?[] texts = [.. keys.Select(key => map.Lookup(key.Code, key.Modifiers)?.Text)];
        return texts.Contains(null) ? null : string.Concat(texts);
    }

    /// <summary>The keys that type a text in a layout; null where it cannot be typed there.</summary>
    internal static Keystroke[]? KeysOf(string text, LayoutMap map)
    {
        var keys = new List<Keystroke>(text.Length);
        foreach (char character in text)
        {
            if ((Find(char.ToLowerInvariant(character), map) ?? Find(character, map)) is not { } entry)
            {
                return null;
            }

            keys.Add(new Keystroke(entry.Code, KeyKind.Printable, entry.Modifiers, KeyDirection.Down, 0));
        }

        return [.. keys];
    }

    private static LayoutMapEntry? Find(char character, LayoutMap map)
    {
        foreach (ModifierState state in _states)
        {
            foreach (LayoutMapEntry entry in map.Entries)
            {
                if (entry.Modifiers == state && !entry.IsDeadKey && entry.Text.Length == 1 && entry.Text[0] == character)
                {
                    return entry;
                }
            }
        }

        return null;
    }
}
