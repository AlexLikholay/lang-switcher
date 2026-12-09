using LangSwitcher.Core;

namespace LangPackBuilder;

/// <summary>
/// The frequency join of ticket 045 (CONTEXT: frequency class, join key). A form shares the corpus count of every entry
/// of the frequency sources with its join key: the canonical form lower-cased (invariant culture) with the pack's
/// spelling variants folded (ticket 058), so <c>Москва</c> has the count of <c>москва</c> (the frequency lists are lower
/// case), ru <c>ещё</c> and <c>еще</c> share theirs, and uk <c>ґанок</c> and <c>ганок</c>. Its class is
/// <c>1 + ⌊log₂(count · 2³⁰ / tokens)⌋</c>, at least 1, where tokens is the sum of all counts: the log₂ of its count per
/// 2³⁰ corpus tokens, so the classes of languages whose corpora differ in size compare (en 735M tokens, uk 5M), and a word seen once per million tokens is in class 11. A form whose key the corpus
/// lacks is in class 0, as one the lexicon lacks scores (ticket 024); with <c>minVetoFreq</c> 0 it still vetoes. Its
/// character-model weight is its key's count, at least 1 (the character model learns running text).
/// </summary>
public sealed class RelativeFrequencyJoin : IFrequencyJoin
{
    /// <summary>The corpus size the classes are relative to: 2³⁰ tokens.</summary>
    private const int ScaleBits = 30;

    private readonly IReadOnlyDictionary<char, char> _variants;

    /// <param name="spellingVariants">The pack's spelling variants, in lower case (the source manifest's).</param>
    public RelativeFrequencyJoin(IReadOnlyDictionary<char, char> spellingVariants)
    {
        ArgumentNullException.ThrowIfNull(spellingVariants);
        _variants = spellingVariants;
    }

    public string KeyOf(string form)
    {
        ArgumentNullException.ThrowIfNull(form);
        string lowered = LexiconForms.Canonicalize(form).ToLowerInvariant();
        return LexiconNormalization.Fold(lowered, _variants) ?? lowered;
    }

    public IReadOnlyList<PackWord> Join(IReadOnlyList<string> forms, IReadOnlyDictionary<string, long> counts)
    {
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(counts);
        Dictionary<string, long> byKey = new(StringComparer.Ordinal);
        long tokens = 0;
        foreach ((string form, long count) in counts)
        {
            string key = KeyOf(form);
            byKey[key] = checked(byKey.GetValueOrDefault(key) + count);
            tokens = checked(tokens + count);
        }

        return [.. forms.Select(form =>
        {
            long count = byKey.GetValueOrDefault(KeyOf(form));
            return new PackWord(form, ClassOf(count, tokens), Math.Max(count, 1));
        })];
    }

    private static byte ClassOf(long count, long tokens)
    {
        if (count < 1)
        {
            return 0;
        }

        UInt128 perScale = ((UInt128)(ulong)count << ScaleBits) / (ulong)tokens;
        return (byte)(1 + (perScale == 0 ? 0 : (int)UInt128.Log2(perScale)));
    }
}
