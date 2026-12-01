using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Segmentation (ARCHITECTURE §5.4 step 1, ADR-0003, ADR-0022, ticket 021): how a token reads in one layout, its
/// interpretation there (CONTEXT). The keys at its start and at its end that type punctuation or symbols in the layout
/// are punctuation around the word; the keys between them are the word, its core. Letters of any script and digits are
/// never split off, so a digit at an edge keeps the token code-like for the token filter (ADR-0022), and inner keys
/// always stay in the core, inner apostrophes and hyphens included: where the language's pack allows them, the core can
/// be a word; otherwise it is none, which the filter and the lexicon tell (decision of 2026-12-01). An ambiguous edge
/// key thus reads as punctuation in the layouts where it types punctuation, and as a letter of the word in the others.
/// </summary>
internal static class Segmentation
{
    /// <summary>How a token reads in a layout.</summary>
    /// <param name="keys">The token's key sequence.</param>
    /// <param name="layout">The layout's map.</param>
    /// <returns>
    /// The interpretation; <see langword="null"/> when a key types nothing in the layout or is a dead key there: what the
    /// token types there is unknown (ADR-0003).
    /// </returns>
    internal static Interpretation? Interpret(ReadOnlySpan<Keystroke> keys, LayoutMap layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        foreach (Keystroke key in keys)
        {
            if (TextOf(key, layout) is null)
            {
                return null;
            }
        }

        int leading = 0;
        while (leading < keys.Length && IsPunctuation(keys[leading], layout))
        {
            leading++;
        }

        int trailing = 0;
        while (trailing < keys.Length - leading && IsPunctuation(keys[keys.Length - 1 - trailing], layout))
        {
            trailing++;
        }

        return new Interpretation(keys.Length, leading, trailing);
    }

    /// <summary>What a key types in a layout; <see langword="null"/> for nothing or a dead key.</summary>
    private static string? TextOf(Keystroke key, LayoutMap layout) =>
        layout.Lookup(key.Code, key.Modifiers) is { IsDeadKey: false } entry ? entry.Text : null;

    /// <summary>Whether a key types punctuation or symbols only in a layout, where it types something.</summary>
    private static bool IsPunctuation(Keystroke key, LayoutMap layout)
    {
        foreach (Rune character in TextOf(key, layout)!.EnumerateRunes())
        {
            if (!Rune.IsPunctuation(character) && !Rune.IsSymbol(character))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// A token read in one layout (CONTEXT: interpretation): how many of its keys at its start and at its end are
/// punctuation around the word; the keys between them are the word, its core. The ranges index the token's key sequence.
/// </summary>
/// <param name="Length">How many keys the token has.</param>
/// <param name="Leading">How many keys at its start are punctuation.</param>
/// <param name="Trailing">How many keys at its end are punctuation; none when every key is leading punctuation.</param>
internal readonly record struct Interpretation(int Length, int Leading, int Trailing)
{
    /// <summary>The keys of the punctuation before the core.</summary>
    internal Range Before => ..Leading;

    /// <summary>The keys of the core: the word.</summary>
    internal Range Core => Leading..(Length - Trailing);

    /// <summary>The keys of the punctuation after the core.</summary>
    internal Range After => (Length - Trailing)..;
}
