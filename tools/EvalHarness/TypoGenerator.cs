using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>The kind of a synthetic typo's one edit (ADR-0035, ticket 080).</summary>
public enum TypoEditKind
{
    /// <summary>A letter typed with a key that neighbours its own.</summary>
    Substitution,

    /// <summary>A letter left out.</summary>
    Deletion,

    /// <summary>A key that neighbours the letter before or after it typed in between.</summary>
    Insertion,

    /// <summary>A letter typed twice.</summary>
    DoubledLetter,

    /// <summary>Two neighbouring letters typed the other way round.</summary>
    Swap,
}

/// <summary>A token with one synthetic typo.</summary>
/// <param name="Typo">The token as typed, with the typo.</param>
/// <param name="Kind">The kind of the edit.</param>
/// <param name="Position">
/// Where in the token's core it is, from 0: the letter substituted or left out, the letter typed in (the second of a doubled
/// letter), or the first of the two swapped. Never 0: the first letter is never edited.
/// </param>
internal sealed record TypoEdit(string Typo, TypoEditKind Kind, int Position);

/// <summary>A token of a document with its synthetic typo.</summary>
/// <param name="Index">The token's index in the document.</param>
/// <param name="Original">The token as the document has it.</param>
/// <param name="Edit">The typo.</param>
internal sealed record TypoToken(int Index, string Original, TypoEdit Edit);

/// <summary>
/// Synthetic typos for the typo corpora (ADR-0035, ARCHITECTURE §11.1, ticket 080). Of a document's tokens that its own
/// layout types, each whose core is 5 letters or more (letters only; one key each, no dead key) gets a typo with a chance of
/// one in <see cref="Rate"/>: one edit of its core, never of its first letter, whose result is no word of an enabled
/// language (the installed layouts' languages with a lexicon, at any frequency, in its lookup forms) and does not only
/// exchange spelling variants of its language. The kinds are tried in a random order, and the edits of a kind in a random
/// order; the first edit that qualifies is taken. Keys that neighbour are those of <see cref="IsoKeyboard"/>, typed with the
/// modifiers of the key beside them, so case is kept. Deterministic: the random choices come from the SHA-256 of the
/// document's text, as the split does, so the same document gets the same typos wherever it is read.
/// </summary>
/// <param name="own">The document's layout.</param>
/// <param name="installed">The installed layouts, whose languages are enabled.</param>
/// <param name="lexicons">The packs.</param>
internal sealed class TypoGenerator(LayoutInfo own, IReadOnlyList<LayoutInfo> installed, ILexiconProvider lexicons)
{
    /// <summary>One eligible token in this many gets a typo, on average.</summary>
    internal const int Rate = 4;

    /// <summary>The shortest core that gets a typo, in letters (ADR-0035).</summary>
    internal const int MinLetters = 5;

    private readonly ILexicon[] _enabled = [.. installed.Select(layout => layout.Language).Distinct(StringComparer.Ordinal)
        .Select(lexicons.LexiconFor).OfType<ILexicon>()];

    private readonly ILanguageInfo? _facts = lexicons.LanguageInfoFor(own.Language);

    /// <summary>The typos of a document.</summary>
    /// <param name="text">The document's text: the seed.</param>
    /// <param name="tokens">Its tokens.</param>
    /// <returns>Its tokens with a typo, in order.</returns>
    internal IReadOnlyList<TypoToken> Generate(string text, IReadOnlyList<string> tokens)
    {
        var random = new SplitMix64(BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(8)));
        List<TypoToken> typos = [];
        for (int i = 0; i < tokens.Count; i++)
        {
            bool chosen = random.Next() % Rate == 0;
            ulong seed = random.Next();
            if (chosen && TypoFor(tokens[i], seed) is { } edit)
            {
                typos.Add(new TypoToken(i, tokens[i], edit));
            }
        }

        return typos;
    }

    /// <summary>A typo for a token, chosen by a seed; none when the token is not eligible or no edit qualifies.</summary>
    /// <param name="token">The token.</param>
    /// <param name="seed">The seed of the random choices.</param>
    internal TypoEdit? TypoFor(string token, ulong seed)
    {
        if (_facts is null || Evaluation.KeysOf(token, own) is not { } keys || keys.Length != token.Length
            || !new Token(keys, BoundaryKind.Space, isIncomplete: false).IsAutoConvertibleIn(own.Map)
            || Segmentation.Interpret(keys, own.Map) is not { } reading)
        {
            return null;
        }

        Range core = reading.Core;
        string word = token[core];
        if (word.Length < MinLetters || !word.All(char.IsLetter))
        {
            return null;
        }

        Keystroke[] coreKeys = keys[core];
        var random = new SplitMix64(seed);
        TypoEditKind[] kinds = Enum.GetValues<TypoEditKind>();
        random.Shuffle(kinds);
        foreach (TypoEditKind kind in kinds)
        {
            List<(string Core, int Position)> edits = Edits(kind, word, coreKeys);
            random.Shuffle(edits);
            foreach ((string typoCore, int position) in edits)
            {
                if (!IsOnlyVariant(word, typoCore, _facts) && !_enabled.Any(lexicon => lexicon.TryGetFrequency(typoCore, out _)))
                {
                    return new TypoEdit(token[..core.Start] + typoCore + token[core.End..], kind, position);
                }
            }
        }

        return null;
    }

    /// <summary>Whether two words differ only in spelling variants of a language (ADR-0035): the same once folded.</summary>
    /// <param name="original">One word.</param>
    /// <param name="typo">The other.</param>
    /// <param name="facts">The language's facts.</param>
    internal static bool IsOnlyVariant(string original, string typo, ILanguageInfo facts) =>
        original.Length == typo.Length && Fold(original, facts) == Fold(typo, facts);

    private static string Fold(string word, ILanguageInfo facts) =>
        string.Concat(word.Select(letter => facts.SpellingVariants.TryGetValue(letter, out char folded) ? folded : letter));

    /// <summary>The edits of one kind of a core, each once, none of its first letter.</summary>
    private List<(string Core, int Position)> Edits(TypoEditKind kind, string word, Keystroke[] keys)
    {
        List<(string Core, int Position)> edits = [];
        void Add(string edited, int position)
        {
            if (!edits.Exists(edit => edit.Core == edited))
            {
                edits.Add((edited, position));
            }
        }

        switch (kind)
        {
            case TypoEditKind.Substitution:
                for (int i = 1; i < word.Length; i++)
                {
                    foreach (char letter in NeighbourLetters(keys[i]).Where(letter => letter != word[i]))
                    {
                        Add(word[..i] + letter + word[(i + 1)..], i);
                    }
                }

                break;
            case TypoEditKind.Deletion:
                for (int i = 1; i < word.Length; i++)
                {
                    Add(word.Remove(i, 1), i);
                }

                break;
            case TypoEditKind.Insertion:
                for (int p = 1; p <= word.Length; p++)
                {
                    IEnumerable<char> letters = NeighbourLetters(keys[p - 1]).Concat(p < word.Length ? NeighbourLetters(keys[p]) : []);
                    foreach (char letter in letters.Where(letter => letter != word[p - 1] && (p == word.Length || letter != word[p])))
                    {
                        Add(word.Insert(p, letter.ToString()), p);
                    }
                }

                break;
            case TypoEditKind.DoubledLetter:
                for (int p = 1; p <= word.Length; p++)
                {
                    Add(word.Insert(p, word[p - 1].ToString()), p);
                }

                break;
            default:
                for (int i = 1; i + 1 < word.Length; i++)
                {
                    if (word[i] != word[i + 1])
                    {
                        Add(word[..i] + word[i + 1] + word[i] + word[(i + 2)..], i);
                    }
                }

                break;
        }

        return edits;
    }

    /// <summary>The letters of the language that the keys neighbouring a key type with its modifiers.</summary>
    private IEnumerable<char> NeighbourLetters(Keystroke key) =>
        IsoKeyboard.Neighbours(key.Code)
            .Select(code => own.Map.Lookup(code, key.Modifiers & LayoutMap.RenderingModifiers))
            .Where(entry => entry is { IsDeadKey: false, Text.Length: 1 } && _facts!.Alphabet.Contains(entry.Value.Text[0]) && char.IsLetter(entry.Value.Text[0]))
            .Select(entry => entry!.Value.Text[0]);

    /// <summary>SplitMix64: a small, fast generator whose sequence is fixed by its seed on every platform and runtime.</summary>
    private struct SplitMix64(ulong state)
    {
        internal ulong Next()
        {
            ulong z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        internal void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = (int)(Next() % (ulong)(i + 1));
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
