using LangSwitcher.Core;

namespace LangPackBuilder;

/// <summary>
/// The merge normalisation of a pack's word forms (CONTEXT, ticket 045), from its manifest's alphabet and in-word
/// characters. A source form goes into the lexicon canonical (apostrophes as U+0027, <see cref="LexiconForms"/>), and only
/// where every character is a letter of the alphabet or an in-word character and both its first and last are letters:
/// such a form can be the core of a token (CONTEXT: interpretation), any other never (<c>+cs=…</c> and <c>соц.-дем.</c>
/// in uk_UA, <c>café</c> and <c>21st</c> in en). Case is kept: common words in lower case, proper names capitalised
/// (ticket 041). Where the alphabet has <c>ё</c>, a form with it also gives its <c>е</c> spelling, since Russian is
/// written both ways (<c>ещё</c>, <c>еще</c>).
/// </summary>
public sealed class LexiconNormalization
{
    private readonly HashSet<char> _letters;
    private readonly HashSet<char> _inWord;
    private readonly bool _hasYo;

    public LexiconNormalization(string alphabet, string inWordChars)
    {
        ArgumentNullException.ThrowIfNull(alphabet);
        ArgumentNullException.ThrowIfNull(inWordChars);
        _letters = [.. alphabet];
        _inWord = [.. LexiconForms.Canonicalize(inWordChars)];
        _hasYo = _letters.Contains('ё');
    }

    /// <summary>The form as the lexicon keeps it, canonical, or null where it is dropped.</summary>
    public string? Keep(string form)
    {
        ArgumentNullException.ThrowIfNull(form);
        string canonical = LexiconForms.Canonicalize(form);
        if (canonical.Length == 0 || !_letters.Contains(canonical[0]) || !_letters.Contains(canonical[^1]))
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

    /// <summary>The <c>е</c> spelling of a kept form with <c>ё</c> (or <c>Ё</c>) where the alphabet has <c>ё</c>, else null.</summary>
    public string? YoFreeSpelling(string form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return _hasYo && form.AsSpan().IndexOfAny('ё', 'Ё') >= 0 ? form.Replace('ё', 'е').Replace('Ё', 'Е') : null;
    }
}
