using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>What a run counts of the Spaces typed one key early or late in documents of one language, typed in one layout (ADR-0076).</summary>
/// <param name="from">The language of the layout typed in.</param>
/// <param name="to">The documents' language; the same as <paramref name="from"/> in their own layout.</param>
internal sealed class SpaceSlipMetrics(string from, string to)
{
    /// <summary>The language of the layout typed in.</summary>
    internal string From { get; } = from;

    /// <summary>The documents' language.</summary>
    internal string To { get; } = to;

    /// <summary>The Spaces typed one key early.</summary>
    internal int Early { get; set; }

    /// <summary>Those of <see cref="Early"/> whose two words ended as their own text.</summary>
    internal int EarlyCorrected { get; set; }

    /// <summary>The Spaces typed one key late.</summary>
    internal int Late { get; set; }

    /// <summary>Those of <see cref="Late"/> whose two words ended as their own text.</summary>
    internal int LateCorrected { get; set; }

    /// <summary>The slips of either kind that a moved Space turned into another text.</summary>
    internal int WrongFixes { get; set; }

    /// <summary>The slips of either kind.</summary>
    internal int Slips => Early + Late;
}

/// <summary>
/// The space-slip mode (CONTEXT, ADR-0076, ticket 131): the documents with every eighth pair of neighbouring words that qualifies typed with the Space between them one key early or
/// one key late, in turn, in each installed layout, in the typo mode <c>auto</c>. A pair qualifies where both words are letters alone at the Space, each of 2 or more and one of 5 or more.
/// </summary>
internal static class SpaceSlipMode
{
    /// <summary>One pair that qualifies in this many gets a slip.</summary>
    private const int Rate = 8;

    /// <summary>The most documents taken of a language, spread evenly.</summary>
    private const int MostPerLanguage = 3_000;

    /// <summary>A slip: the index of its first token among those typed, the two words and whether the Space was early.</summary>
    private readonly record struct Slip(int At, string Text, bool Early);

    /// <summary>Types the documents.</summary>
    /// <param name="documents">The documents, each of a language with an installed layout.</param>
    /// <param name="setup">The layouts, packs, thresholds and threshold set.</param>
    /// <returns>The metrics by the documents' layout, then the layout typed in, both in the installed order.</returns>
    internal static IReadOnlyList<SpaceSlipMetrics> Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        List<SpaceSlipMetrics> runs = [];
        foreach (LayoutInfo own in setup.Installed)
        {
            CorpusDocument[] ofLanguage = [.. documents.Where(document => document.Language == own.Language)];
            int step = Math.Max(1, (ofLanguage.Length + MostPerLanguage - 1) / MostPerLanguage);
            SpaceSlipMetrics[] metrics = [.. setup.Installed.Select(current => new SpaceSlipMetrics(current.Language, own.Language))];
            int qualified = 0;
            for (int i = 0; i < ofLanguage.Length; i += step)
            {
                (List<TypedToken> tokens, List<Slip> slips) = WithSlips(ofLanguage[i].Text, own, ref qualified);
                for (int layout = 0; slips.Count > 0 && layout < metrics.Length; layout++)
                {
                    Play(metrics[layout], tokens, slips, setup.Installed[layout], own, setup);
                }
            }

            runs.AddRange(metrics.Where(counted => counted.Slips > 0));
        }

        return runs;
    }

    /// <summary>A document's tokens that its own layout types, with its slips.</summary>
    /// <param name="text">The document.</param>
    /// <param name="own">Its layout.</param>
    /// <param name="qualified">The pairs that qualified so far, in the documents before too.</param>
    private static (List<TypedToken> Tokens, List<Slip> Slips) WithSlips(string text, LayoutInfo own, ref int qualified)
    {
        List<TypedToken> clean = [.. Corpus.Tokens(text).Select(token => Evaluation.KeysOf(token, own) is { } keys ? new TypedToken(token, keys, own) : null).OfType<TypedToken>()];
        List<TypedToken> tokens = [];
        List<Slip> slips = [];
        for (int i = 0; i < clean.Count; i++)
        {
            if (i + 1 == clean.Count || !Qualifies(clean[i], clean[i + 1], own) || qualified++ % Rate != 0)
            {
                tokens.Add(clean[i]);
                continue;
            }

            (TypedToken first, TypedToken second) = (clean[i], clean[i + 1]);
            bool early = qualified / Rate % 2 == 0;
            string both = first.Text + second.Text;
            Keystroke[] keys = [.. first.Keys, .. second.Keys];
            int space = first.Text.Length + (early ? -1 : 1);
            slips.Add(new Slip(tokens.Count, $"{first.Text} {second.Text}", early));
            tokens.Add(new TypedToken(both[..space], keys[..space], own));
            tokens.Add(new TypedToken(both[space..], keys[space..], own));
            i++;
        }

        return (tokens, slips);
    }

    private static bool Qualifies(TypedToken first, TypedToken second, LayoutInfo own) =>
        first.Keys.Length == first.Text.Length
        && second.Keys.Length == second.Text.Length
        && Segmentation.Interpret(first.Keys, own.Map) is { Trailing: 0 } one
        && Segmentation.Interpret(second.Keys, own.Map) is { Leading: 0 } other
        && first.Text[one.Core] is { Length: >= 2 } a
        && second.Text[other.Core] is { Length: >= 2 } b
        && a.All(char.IsLetter)
        && b.All(char.IsLetter)
        && Math.Max(a.Length, b.Length) >= TypoGenerator.MinLetters;

    private static void Play(SpaceSlipMetrics metrics, List<TypedToken> tokens, List<Slip> slips, LayoutInfo current, LayoutInfo own, EvalSetup setup)
    {
        (string[] surface, _, TokenDecision[] decisions) = Evaluation.Play(tokens, current, clean: current == own, setup, new EvalTiming(), typoMode: TypoMode.Auto);
        foreach (Slip slip in slips)
        {
            // Typed alike in both layouts, it is their own layout's slip.
            if (current != own && Array.TrueForAll([slip.At, slip.At + 1], at => Evaluation.AsTyped(tokens[at].Keys, current.Map) == tokens[at].Text))
            {
                continue;
            }

            bool corrected = $"{surface[slip.At]} {surface[slip.At + 1]}" == slip.Text;
            metrics.Early += slip.Early ? 1 : 0;
            metrics.EarlyCorrected += slip.Early && corrected ? 1 : 0;
            metrics.Late += slip.Early ? 0 : 1;
            metrics.LateCorrected += !slip.Early && corrected ? 1 : 0;

            // The Space moved may be the one before the two words or the one after them.
            bool moved = Enumerable.Range(slip.At, 3).Any(at => at < decisions.Length && decisions[at].Change == TokenChange.Space);
            metrics.WrongFixes += moved && !corrected ? 1 : 0;
        }
    }
}
