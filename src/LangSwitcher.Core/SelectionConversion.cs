using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The text side of selection conversion (CONTEXT, ARCHITECTURE §5.6, ticket 029; decisions of 2026-12-04): which
/// selections convert, the words of a selection, the keys that type a character in a layout, and how many Backspaces
/// delete a text the engine typed. The decision policy builds the texts of a selection's conversion cycle from these
/// (<see cref="DecisionPolicy.SelectionTargetsFor"/>).
/// </summary>
internal static class SelectionConversion
{
    /// <summary>The longest selection converted, in UTF-16 units; a longer one is ignored (fail-safe).</summary>
    internal const int MaxLength = 256;

    /// <summary>
    /// Whether a selection may be converted: not empty, at most <see cref="MaxLength"/> UTF-16 units, and no character
    /// outside the Basic Multilingual Plane (a surrogate), which applications delete with one Backspace or two, so that the
    /// Backspaces of a later press could not be counted.
    /// </summary>
    internal static bool IsConvertible(string selection)
    {
        if (selection.Length is 0 or > MaxLength)
        {
            return false;
        }

        foreach (char c in selection)
        {
            if (char.IsSurrogate(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The words of a text: of each run of characters that are not white space, the range from its first letter to its last
    /// one. The characters before and after it in the run (its edges) are no part of it; a run without a letter is no word.
    /// </summary>
    internal static List<Range> Words(string text)
    {
        List<Range> words = [];
        int i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            int end = i;
            while (end < text.Length && !char.IsWhiteSpace(text[end]))
            {
                end++;
            }

            int first = i;
            while (first < end && !char.IsLetter(text[first]))
            {
                first++;
            }

            int last = end - 1;
            while (last >= first && !char.IsLetter(text[last]))
            {
                last--;
            }

            if (first <= last)
            {
                words.Add(first..(last + 1));
            }

            i = end;
        }

        return words;
    }

    /// <summary>
    /// The inverse map of a layout: for each character, the key that types it with the fewest modifiers, without Caps Lock
    /// or a dead key; of two such keys, the one with the lower scan code (the map's order). Capitals are typed with Shift.
    /// </summary>
    internal static Dictionary<char, Keystroke> KeysOf(LayoutMap map)
    {
        var keys = new Dictionary<char, Keystroke>();
        foreach (LayoutMapEntry entry in map.Entries)
        {
            if (entry.IsDeadKey || entry.Text.Length != 1 || (entry.Modifiers & ModifierState.CapsLock) != 0)
            {
                continue;
            }

            if (!keys.TryGetValue(entry.Text[0], out Keystroke best) || Rank(entry.Modifiers) < Rank(best.Modifiers))
            {
                keys[entry.Text[0]] = new Keystroke(entry.Code, KeyKind.Printable, entry.Modifiers, KeyDirection.Down, TimestampMs: 0);
            }
        }

        return keys;
    }

    /// <summary>
    /// How many Backspaces delete a text the engine typed: one per UTF-16 unit, a line break of a carriage return and a line
    /// feed one, as in a Windows edit control. The text has no surrogate (<see cref="IsConvertible"/>).
    /// </summary>
    internal static int BackspacesFor(string text)
    {
        int backspaces = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                i++;
            }

            backspaces++;
        }

        return backspaces;
    }

    /// <summary>Whether every character of a text is a letter: a key that types it in a target layout types a letter there.</summary>
    internal static bool IsLetters(string text)
    {
        foreach (char c in text)
        {
            if (!char.IsLetter(c))
            {
                return false;
            }
        }

        return text.Length > 0;
    }

    /// <summary>A letter as a pack's alphabet holds it: lower case.</summary>
    internal static char Lower(char letter) => char.ToLower(letter, CultureInfo.InvariantCulture);

    /// <summary>Fewer modifiers rank first: none, Shift, AltGr, Shift and AltGr.</summary>
    private static int Rank(ModifierState modifiers) => ((modifiers & ModifierState.AltGr) != 0 ? 2 : 0) + ((modifiers & ModifierState.Shift) != 0 ? 1 : 0);
}

/// <summary>
/// One text of a selection's conversion cycle (ticket 029): the whole selection converted, and the layout the cycle
/// switches to with it. Holds typed content: in memory only, and <see cref="ToString"/> shows its length only.
/// </summary>
/// <param name="Text">The selection's text.</param>
/// <param name="Layout">The layout switched to.</param>
internal sealed record SelectionTarget(string Text, LayoutInfo Layout)
{
    /// <summary>A content-free description.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"SelectionTarget {{ TextLength = {Text.Length}, Layout = {Layout.Id.Value} }}");
}
