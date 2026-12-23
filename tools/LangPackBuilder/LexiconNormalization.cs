using LangSwitcher.Core;

namespace LangPackBuilder;

/// <summary>
/// The merge normalisation of a pack's word forms (CONTEXT, ticket 045), from its manifest's alphabet, in-word
/// characters and spelling variants. A source form goes into the lexicon canonical (apostrophes as U+0027,
/// <see cref="LexiconForms"/>), and only where every character is a letter of the alphabet or an in-word character and
/// both its first and last are letters: such a form can be the core of a token (CONTEXT: interpretation), any other never
/// (<c>+cs=…</c> and <c>соц.-дем.</c> in uk_UA, <c>café</c> and <c>21st</c> in en). Case is kept: common words in lower
/// case, proper names capitalised (ticket 041). A form with a variant letter also gives its folded spelling, every
/// variant letter replaced by its base letter of the same case (ticket 058: ru <c>ещё</c> gives <c>еще</c>, uk
/// <c>ґудзик</c> gives <c>гудзик</c>), since the language is written both ways. A form of one letter is kept only where
/// the manifest lists it as a one-letter word, in either case (ADR-0047: Hunspell lists the letters' names as words). A form the manifest names as no word is dropped in
/// every case (ADR-0056: <c>Zr</c>, <c>pf</c> in en).
/// </summary>
public sealed class LexiconNormalization
{
    private readonly HashSet<char> _letters;
    private readonly HashSet<char> _inWord;
    private readonly Dictionary<char, char> _variants = [];
    private readonly HashSet<char> _oneLetterWords = [];
    private readonly IReadOnlySet<string> _notWords;

    /// <param name="alphabet">The manifest's alphabet.</param>
    /// <param name="inWordChars">The manifest's in-word characters.</param>
    /// <param name="spellingVariants">The manifest's spelling variants, in lower case; capital letters follow them.</param>
    /// <param name="oneLetterWords">The manifest's one-letter words, in lower case; capital letters follow them.</param>
    /// <param name="notWords">The manifest's forms that are no words, in lower case; their other cases follow them. None by default.</param>
    public LexiconNormalization(string alphabet, string inWordChars, IReadOnlyDictionary<char, char> spellingVariants, string oneLetterWords, IReadOnlySet<string>? notWords = null)
    {
        _notWords = notWords ?? new HashSet<string>();
        ArgumentNullException.ThrowIfNull(oneLetterWords);
        ArgumentNullException.ThrowIfNull(alphabet);
        ArgumentNullException.ThrowIfNull(inWordChars);
        ArgumentNullException.ThrowIfNull(spellingVariants);
        _letters = [.. alphabet];
        _inWord = [.. LexiconForms.Canonicalize(inWordChars)];
        foreach (char word in oneLetterWords)
        {
            _oneLetterWords.Add(word);
            _oneLetterWords.Add(char.ToUpperInvariant(word));
        }

        foreach ((char variant, char letter) in spellingVariants)
        {
            _variants[variant] = letter;
            _variants[char.ToUpperInvariant(variant)] = char.ToUpperInvariant(letter);
        }
    }

    /// <summary>The form as the lexicon keeps it, canonical, or null where it is dropped.</summary>
    public string? Keep(string form)
    {
        ArgumentNullException.ThrowIfNull(form);
        string canonical = LexiconForms.Canonicalize(form);
        if (canonical.Length == 0 || !_letters.Contains(canonical[0]) || !_letters.Contains(canonical[^1])
            || (canonical.Length == 1 && !_oneLetterWords.Contains(canonical[0]))
            || _notWords.Contains(canonical.ToLowerInvariant()))
        {
            return null;
        }

        foreach (char character in canonical)
        {
            if (!_letters.Contains(character) && !_inWord.Contains(character))
            {
                return null;
            }
        }

        return canonical;
    }

    /// <summary>The folded spelling of a kept form with a variant letter (each replaced by its base letter), else null.</summary>
    public string? FoldedSpelling(string form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return Fold(form, _variants);
    }

    /// <summary>The text with every letter that <paramref name="variants"/> names replaced, or null where it has none.</summary>
    internal static string? Fold(string text, IReadOnlyDictionary<char, char> variants)
    {
        char[]? folded = null;
        for (int i = 0; i < text.Length; i++)
        {
            if (variants.TryGetValue(text[i], out char letter))
            {
                folded ??= text.ToCharArray();
                folded[i] = letter;
            }
        }

        return folded is null ? null : new string(folded);
    }
}
