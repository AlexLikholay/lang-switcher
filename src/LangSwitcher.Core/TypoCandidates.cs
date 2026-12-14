namespace LangSwitcher.Core;

/// <summary>
/// The typo candidates of a core in one language (ARCHITECTURE §5.7 step 2, ADR-0035, ticket 081): every edit of
/// Damerau–Levenshtein distance 1 — a letter substituted, left out, extra, or two neighbouring letters swapped — under the
/// rules of the edits, looked up in the language's lexicon and user lexicon at run time (no pack index):
/// <list type="bullet">
/// <item>The first letter is never edited: no substitution or deletion of it, no letter before it, no swap of the first two.</item>
/// <item>In-word characters (apostrophes, hyphens) stay in place: never substituted, left out, swapped or added.</item>
/// <item>
/// Letters are substituted and added from the pack's alphabet, in the core's case: capitals in an ALL CAPS core (no
/// lowercase letter, one capital or more), small letters otherwise, so that a Title-case core keeps its capital and
/// <c>ПИРВЕТ</c> finds <c>ПРИВЕТ</c>. Each edited form is looked up through the lookup forms (ticket 041), case kept.
/// </item>
/// <item>
/// Spelling variants (ticket 058): a variant letter (<c>ё</c>, <c>ґ</c>) is never added; an edit that only exchanges a
/// variant and its base letter is none; forms that differ only by variants are one candidate, the one with the variant
/// letters the user typed.
/// </item>
/// </list>
/// The other rules of the typo stage (length, case, sentence start, exceptions) are the policy's. A core with a character
/// outside the basic plane has none: no pack's alphabet has one, so the edits work on UTF-16 code units, one per scalar.
/// Not thread-safe: the policy decides on one thread.
/// </summary>
internal sealed class TypoCandidates
{
    /// <summary>Cores up to this length are edited on the stack.</summary>
    private const int StackLength = 128;

    private readonly IReadOnlyDictionary<char, char> _variants;
    private readonly IReadOnlySet<char> _alphabet;
    private readonly char[] _smallLetters;
    private readonly char[] _capitals;

    /// <summary>Prepares the letters of a language's pack.</summary>
    /// <param name="facts">The pack's facts: its alphabet and spelling variants.</param>
    internal TypoCandidates(ILanguageInfo facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        Facts = facts;
        _variants = facts.SpellingVariants;
        _alphabet = facts.Alphabet;

        // The letters an edit may write, in a fixed order: never a variant letter.
        char[] letters = [.. facts.Alphabet.Where(letter => !_variants.ContainsKey(letter)).Order()];
        _smallLetters = [.. letters.Where(letter => !char.IsUpper(letter))];
        _capitals = [.. letters.Where(char.IsUpper)];
    }

    /// <summary>The pack's facts the generator was prepared for.</summary>
    internal ILanguageInfo Facts { get; }

    /// <summary>The typo candidates of a core.</summary>
    /// <param name="core">The as-typed core.</param>
    /// <param name="lexicon">The language's lexicon.</param>
    /// <param name="userData">The user's data, for the language's user lexicon.</param>
    /// <param name="language">The language.</param>
    /// <returns>
    /// The candidates in the order of the edits: substitutions, then letters left out, extra letters and swaps, each from
    /// the start of the core, letters in the alphabet's order; each word once, at its first edit.
    /// </returns>
    internal IReadOnlyList<TypoCandidate> Of(string core, ILexicon lexicon, IUserStore userData, string language)
    {
        ArgumentNullException.ThrowIfNull(core);
        ArgumentNullException.ThrowIfNull(lexicon);
        ArgumentNullException.ThrowIfNull(userData);
        List<TypoCandidate> found = [];
        if (core.Length < 2 || HasSurrogate(core))
        {
            return found;
        }

        char[] letters = IsAllCaps(core) ? _capitals : _smallLetters;
        int length = core.Length;
        Span<char> edited = length + 1 <= StackLength ? stackalloc char[length + 1] : new char[length + 1];
        ReadOnlySpan<char> typed = core;
        var lookup = new Lookup(lexicon, userData, language, found, this);

        // A letter typed in place of the word's.
        typed.CopyTo(edited);
        for (int i = 1; i < length; i++)
        {
            if (!IsLetter(typed[i]))
            {
                continue;
            }

            foreach (char letter in letters)
            {
                if (Fold(letter) == Fold(typed[i]))
                {
                    continue; // The letter itself, or only a variant of it.
                }

                edited[i] = letter;
                lookup.Try(edited[..length], TypoEdit.Substitution, i);
            }

            edited[i] = typed[i];
        }

        // A letter of the word left out, before position i.
        for (int i = 1; i <= length; i++)
        {
            typed[..i].CopyTo(edited);
            typed[i..].CopyTo(edited[(i + 1)..]);
            foreach (char letter in letters)
            {
                edited[i] = letter;
                lookup.Try(edited[..(length + 1)], TypoEdit.Deletion, i);
            }
        }

        // An extra letter at position i.
        for (int i = 1; i < length; i++)
        {
            if (!IsLetter(typed[i]))
            {
                continue;
            }

            typed[..i].CopyTo(edited);
            typed[(i + 1)..].CopyTo(edited[i..]);
            lookup.Try(edited[..(length - 1)], TypoEdit.Insertion, i);
        }

        // Two neighbouring letters swapped, at positions i and i + 1.
        typed.CopyTo(edited);
        for (int i = 1; i + 1 < length; i++)
        {
            if (!IsLetter(typed[i]) || !IsLetter(typed[i + 1]) || Fold(typed[i]) == Fold(typed[i + 1]))
            {
                continue; // In-word characters stay; equal letters, or a variant and its base, make no edit.
            }

            (edited[i], edited[i + 1]) = (typed[i + 1], typed[i]);
            lookup.Try(edited[..length], TypoEdit.Swap, i);
            (edited[i], edited[i + 1]) = (typed[i], typed[i + 1]);
        }

        return found;
    }

    /// <summary>A letter of the pack's alphabet: an edit may touch it.</summary>
    private bool IsLetter(char character) => _alphabet.Contains(character);

    /// <summary>A letter with its spelling variant folded into its base letter (ticket 058).</summary>
    private char Fold(char character) => _variants.TryGetValue(character, out char folded) ? folded : character;

    /// <summary>The number of variant letters in a word.</summary>
    private int VariantsIn(string word)
    {
        int count = 0;
        foreach (char character in word)
        {
            count += _variants.ContainsKey(character) ? 1 : 0;
        }

        return count;
    }

    /// <summary>Whether two words are one but for their spelling variants.</summary>
    private bool SameButVariants(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Length; i++)
        {
            if (Fold(a[i]) != Fold(b[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>ALL CAPS as the token filter judges it (ticket 024): no lowercase letter, one uppercase letter or more.</summary>
    private static bool IsAllCaps(string core) => TokenFilter.IsAllCaps(core);

    private static bool HasSurrogate(string core)
    {
        foreach (char character in core)
        {
            if (char.IsSurrogate(character))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Looks edited forms up and keeps the words found, each once.</summary>
    private readonly ref struct Lookup(ILexicon lexicon, IUserStore userData, string language, List<TypoCandidate> found, TypoCandidates owner)
    {
        private readonly ILexicon _lexicon = lexicon;
        private readonly IUserStore _userData = userData;
        private readonly string _language = language;
        private readonly List<TypoCandidate> _found = found;
        private readonly TypoCandidates _owner = owner;

        /// <summary>Keeps an edited form that is a word: a word found already, or its variant spelling, is kept once.</summary>
        internal void Try(ReadOnlySpan<char> form, TypoEdit edit, int position)
        {
            if (!_lexicon.TryGetFrequency(form, out _) && !_userData.ContainsWord(_language, form))
            {
                return;
            }

            string word = form.ToString();
            for (int i = 0; i < _found.Count; i++)
            {
                if (_owner.SameButVariants(_found[i].Word, word))
                {
                    // The spelling with the variant letters the user typed: no edit adds one, so it has more of them.
                    if (_owner.VariantsIn(word) > _owner.VariantsIn(_found[i].Word))
                    {
                        _found[i] = new TypoCandidate(word, edit, position);
                    }

                    return;
                }
            }

            _found.Add(new TypoCandidate(word, edit, position));
        }
    }
}
