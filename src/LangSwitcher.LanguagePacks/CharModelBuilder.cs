using System.Text;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// Builds the character-model section (<see cref="PackSectionType.CharModel"/>, ticket 042; format:
/// <see cref="CharModelSection"/>): an order-<see cref="Order"/> model of a language's words, estimated from a
/// frequency-weighted word list with interpolated Witten–Bell smoothing, then quantized.
/// <list type="bullet">
/// <item>
/// A word is its symbols (<see cref="CharModelSymbols"/>: lower-cased, apostrophes unified), each predicted from up to
/// four before it, the first from the word's start, then its end. Forms that are one word in that form are one word,
/// their weights added.
/// </item>
/// <item>
/// Weights count as frequencies, scaled so that they average 1 per word: the model does not depend on their scale, and
/// the number of distinct symbols seen after a context, which Witten–Bell weighs against the context's count, stays on
/// the scale of a word list.
/// </item>
/// <item>
/// P(c|h) = (C(h,c) + T(h)·P(c|h′)) / (C(h) + T(h)), where h′ is h without its oldest symbol, C(h,c) the weight of c seen
/// after h, C(h) their sum and T(h) the number of distinct symbols seen after h; below the empty context lies the
/// uniform distribution over the symbols seen and one more, so that no word is impossible (ticket 024). Witten–Bell, not
/// Kneser–Ney: it takes fractional counts as they are, where Kneser–Ney estimates its discounts from how many n-grams
/// were seen once and twice, which weights do not tell.
/// </item>
/// </list>
/// The same words with the same weights give identical bytes, in any order.
/// </summary>
public static class CharModelBuilder
{
    /// <summary>The order of the model: a symbol is predicted from up to <see cref="Order"/> − 1 before it.</summary>
    public const int Order = 5;

    /// <summary>Builds the section.</summary>
    /// <param name="words">
    /// The training words, each with its weight, a positive finite number (a frequency); a word is not empty and has no
    /// U+0000, U+FFFF or character outside the Basic Multilingual Plane. A word may come more than once.
    /// </param>
    /// <returns>The section's bytes.</returns>
    /// <exception cref="ArgumentException">There is no word, or a word or weight breaks these rules.</exception>
    public static byte[] Build(IEnumerable<(string Word, double Weight)> words) => Estimate(words).ToSection();

    /// <summary>The model before quantization: what <see cref="Build"/> quantizes.</summary>
    internal static CharModelEstimate Estimate(IEnumerable<(string Word, double Weight)> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        // Sorted by symbols, then weight, so that sums do not depend on the input's order.
        List<(string Symbols, double Weight)> entries = [.. words.Select(Checked)];
        if (entries.Count == 0)
        {
            throw new ArgumentException("A character model needs at least one word.", nameof(words));
        }

        entries.Sort((left, right) =>
        {
            int bySymbols = string.CompareOrdinal(left.Symbols, right.Symbols);
            return bySymbols != 0 ? bySymbols : left.Weight.CompareTo(right.Weight);
        });

        List<(string Symbols, double Weight)> merged = [];
        foreach ((string symbols, double weight) in entries)
        {
            if (merged.Count > 0 && merged[^1].Symbols == symbols)
            {
                merged[^1] = (symbols, merged[^1].Weight + weight);
            }
            else
            {
                merged.Add((symbols, weight));
            }
        }

        double total = 0;
        foreach ((_, double weight) in merged)
        {
            total += weight;
        }

        double scale = merged.Count / total;
        CharModelEstimate.Node root = new();
        Span<char> history = stackalloc char[Order - 1];
        foreach ((string symbols, double weight) in merged)
        {
            int length = 0;
            Push(history, ref length, CharModelSymbols.Boundary);
            foreach (char symbol in symbols)
            {
                Count(root, history[..length], symbol, weight * scale);
                Push(history, ref length, symbol);
            }

            Count(root, history[..length], CharModelSymbols.Boundary, weight * scale);
        }

        return CharModelEstimate.Smooth(root);
    }

    /// <summary>Adds a symbol to the front of the history (most recent first), dropping the oldest when it is full.</summary>
    internal static void Push(Span<char> history, ref int length, char symbol)
    {
        if (history.IsEmpty)
        {
            return;
        }

        int kept = Math.Min(length, history.Length - 1);
        history[..kept].CopyTo(history[1..]);
        history[0] = symbol;
        length = kept + 1;
    }

    /// <summary>Counts a symbol after each context the history gives, from the empty one to the longest.</summary>
    private static void Count(CharModelEstimate.Node root, ReadOnlySpan<char> history, char symbol, double weight)
    {
        CharModelEstimate.Node node = root;
        node.Add(symbol, weight);
        foreach (char before in history)
        {
            node = node.Child(before);
            node.Add(symbol, weight);
        }
    }

    private static (string Symbols, double Weight) Checked((string Word, double Weight) entry)
    {
        if (entry.Word is null || entry.Word.Length == 0)
        {
            throw new ArgumentException("A training word is empty.", nameof(entry));
        }

        if (!double.IsFinite(entry.Weight) || entry.Weight <= 0)
        {
            throw new ArgumentException("A training word's weight is not a positive finite number.", nameof(entry));
        }

        StringBuilder symbols = new(entry.Word.Length);
        foreach (Rune rune in entry.Word.EnumerateRunes())
        {
            char symbol = CharModelSymbols.Of(rune);
            if (symbol == CharModelSymbols.Unknown)
            {
                throw new ArgumentException("A training word has a character the model cannot hold.", nameof(entry));
            }

            symbols.Append(symbol);
        }

        return (symbols.ToString(), entry.Weight);
    }
}
