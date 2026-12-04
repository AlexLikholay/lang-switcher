namespace LangSwitcher.Core;

/// <summary>
/// The forms a word is looked up in, in a lexicon and in the user lexicon (CONTEXT: lookup form; ticket 041). The
/// apostrophes <c>'</c> (U+0027), <c>ʼ</c> (U+02BC) and <c>’</c> (U+2019) are one character, stored as
/// <see cref="Apostrophe"/>; lower-casing is culture-invariant, one UTF-16 code unit for one.
/// </summary>
public static class LexiconForms
{
    /// <summary>The apostrophe word forms are stored with: U+0027.</summary>
    public const char Apostrophe = '\'';

    /// <summary>A character as stored: an apostrophe variant becomes <see cref="Apostrophe"/>, any other stays.</summary>
    /// <param name="character">A character of a word.</param>
    /// <returns>The character as stored.</returns>
    public static char Canonical(char character) => character is '\u02BC' or '\u2019' ? Apostrophe : character;

    /// <summary>A character of the lower-cased form: <see cref="Canonical"/>, then lower-cased (invariant culture).</summary>
    /// <param name="character">A character of a word.</param>
    /// <returns>The character of the lower-cased form.</returns>
    public static char Lowered(char character) => char.ToLowerInvariant(Canonical(character));

    /// <summary>Whether a word has only apostrophes as stored, so that it can be stored as it is.</summary>
    /// <param name="word">A word form.</param>
    /// <returns><see langword="true"/> when no character changes under <see cref="Canonical"/>.</returns>
    public static bool IsCanonical(ReadOnlySpan<char> word) => word.IndexOfAny('\u02BC', '\u2019') < 0;

    /// <summary>A word as stored: every character <see cref="Canonical"/>, its case kept.</summary>
    /// <param name="word">A word form.</param>
    /// <returns>The word as stored; the same instance when it is already.</returns>
    public static string Canonicalize(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return IsCanonical(word) ? word : word.Replace('\u02BC', Apostrophe).Replace('\u2019', Apostrophe);
    }

    /// <summary>Whether a word's lower-cased form differs from its exact form, so that a second lookup can find more.</summary>
    /// <param name="word">A word form.</param>
    /// <returns><see langword="true"/> when some character changes under <see cref="Lowered"/> but not under <see cref="Canonical"/>.</returns>
    public static bool HasLowerForm(ReadOnlySpan<char> word)
    {
        foreach (char character in word)
        {
            if (char.ToLowerInvariant(character) != character)
            {
                return true;
            }
        }

        return false;
    }
}
