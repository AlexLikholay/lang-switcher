using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>What a run counts of the extra neighbouring letters of one language, typed in one layout, without key times and with them (ADR-0075).</summary>
/// <param name="from">The language of the layout typed in.</param>
/// <param name="to">The documents' language; the same as <paramref name="from"/> in their own layout.</param>
internal sealed class KeyTimeMetrics(string from, string to)
{
    /// <summary>
    /// The share of extra neighbouring letters whose two keys go down within 20 ms (ticket 129: 76 of 179 slips in KeyRecs, Zenodo 7886743, CC BY 4.0).
    /// </summary>
    internal const double ShareTogether = 0.42;

    /// <summary>The language of the layout typed in.</summary>
    internal string From { get; } = from;

    /// <summary>The documents' language.</summary>
    internal string To { get; } = to;

    /// <summary>The correctable typo tokens of every kind.</summary>
    internal int Correctable { get; set; }

    /// <summary>The typo tokens with an extra neighbouring letter.</summary>
    internal int Extra { get; set; }

    /// <summary>The correctable ones of <see cref="Extra"/>.</summary>
    internal int ExtraCorrectable { get; set; }

    /// <summary>Those of <see cref="ExtraCorrectable"/> corrected without key times.</summary>
    internal int Corrected { get; set; }

    /// <summary>Those corrected where the two keys went down together.</summary>
    internal int CorrectedTogether { get; set; }

    /// <summary>Those of <see cref="Extra"/> turned into another text without key times: wrong fixes.</summary>
    internal int WrongFixes { get; set; }

    /// <summary>Those turned into another text where the two keys went down together.</summary>
    internal int WrongFixesTogether { get; set; }

    /// <summary>What the key times add to the recall of every correctable typo, in points: the tokens they win, by the share that have the sign.</summary>
    internal double? GainPoints => Correctable == 0 ? null : 100.0 * ShareTogether * (CorrectedTogether - Corrected) / Correctable;
}

/// <summary>
/// The key-time mode (CONTEXT, ADR-0075, ticket 129): the documents with their synthetic typos typed twice in each installed layout, as typo and combined
/// mode type them, and then with times for the tokens with an extra neighbouring letter: that letter's key and its neighbour together, every other key apart.
/// The corpora have no times of their own.
/// </summary>
internal static class KeyTimesMode
{
    /// <summary>Between two keys of a token typed with times: longer than any two pressed together.</summary>
    internal const int ApartMs = 50;

    /// <summary>Types the documents.</summary>
    /// <param name="documents">The documents, each of a language with an installed layout.</param>
    /// <param name="setup">The layouts, packs, thresholds and threshold set.</param>
    /// <returns>The metrics by the documents' layout, then the layout typed in, both in the installed order.</returns>
    internal static IReadOnlyList<KeyTimeMetrics> Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        List<KeyTimeMetrics> runs = [];
        foreach (LayoutInfo own in setup.Installed)
        {
            var generator = new TypoGenerator(own, setup.Installed, setup.Lexicons);
            Dictionary<LayoutInfo, KeyTimeMetrics> metrics = [];
            foreach (CorpusDocument document in documents.Where(document => document.Language == own.Language))
            {
                List<TypedToken> clean = [.. Corpus.Tokens(document.Text).Select(token => Evaluation.TypedIn(token, own, setup.Installed)).OfType<TypedToken>()];
                IReadOnlyList<TypoToken> typos = generator.Generate(document.Text, [.. clean.Select(token => token.Text)]);
                if (typos.Count == 0)
                {
                    continue;
                }

                foreach (LayoutInfo current in setup.Installed)
                {
                    if (!metrics.TryGetValue(current, out KeyTimeMetrics? counted))
                    {
                        metrics[current] = counted = new KeyTimeMetrics(current.Language, own.Language);
                    }

                    Play(counted, Evaluation.WithTypos(clean, typos, own), typos, current, own, setup);
                }
            }

            runs.AddRange(setup.Installed.Where(metrics.ContainsKey).Select(current => metrics[current]));
        }

        return runs;
    }

    private static void Play(KeyTimeMetrics metrics, List<TypedToken> tokens, IReadOnlyList<TypoToken> typos, LayoutInfo current, LayoutInfo own, EvalSetup setup)
    {
        int[] played = Evaluation.Played(tokens, current, own);
        TypoToken[] extra = [.. typos.Where(typo => typo.Edit.Kind == TypoEditKind.Insertion)];
        string[] plain = extra.Length == 0 ? [] : Surface(tokens);
        List<TypedToken> timed = [.. tokens];
        foreach (TypoToken typo in extra)
        {
            timed[typo.Index] = tokens[typo.Index] with { Together = PairOf(tokens[typo.Index], typo, own) };
        }

        string[] together = extra.Length == 0 ? [] : Surface(timed);
        foreach (TypoToken typo in typos)
        {
            Keystroke[] keys = tokens[typo.Index].Keys;
            bool sentenceStart = TypoClassifier.IsSentenceStart(Evaluation.PreviousPlayed(tokens, played, typo.Index));
            TypoCorrectability result = TypoClassifier.Classify(keys, current, own, typo.Original, sentenceStart, setup.Installed, setup.Lexicons);
            if (result == TypoCorrectability.NotBroken)
            {
                continue;
            }

            bool correctable = result == TypoCorrectability.Correctable;
            metrics.Correctable += correctable ? 1 : 0;
            if (typo.Edit.Kind != TypoEditKind.Insertion)
            {
                continue;
            }

            int at = Array.IndexOf(played, typo.Index);
            string asTyped = Evaluation.AsTyped(keys, current.Map);
            TypoOutcome without = Evaluation.OutcomeOf(typo.Original, asTyped, plain[at]);
            TypoOutcome with = Evaluation.OutcomeOf(typo.Original, asTyped, together[at]);
            metrics.Extra++;
            metrics.ExtraCorrectable += correctable ? 1 : 0;
            metrics.Corrected += correctable && without == TypoOutcome.Corrected ? 1 : 0;
            metrics.CorrectedTogether += correctable && with == TypoOutcome.Corrected ? 1 : 0;
            metrics.WrongFixes += without == TypoOutcome.WrongFix ? 1 : 0;
            metrics.WrongFixesTogether += with == TypoOutcome.WrongFix ? 1 : 0;
        }

        string[] Surface(List<TypedToken> typed) =>
            Evaluation.Play([.. played.Select(i => typed[i])], current, clean: current == own, setup, new EvalTiming(), typoMode: TypoMode.Auto).Surface;
    }

    /// <summary>The first of the two keys pressed together: the extra letter's and the one beside it that it neighbours, the one before it if both do.</summary>
    private static int PairOf(TypedToken token, TypoToken typo, LayoutInfo own)
    {
        int extra = Segmentation.Interpret(token.Keys, own.Map)!.Value.Leading + typo.Edit.Position;
        return IsoKeyboard.AreNeighbours(token.Keys[extra - 1].Code, token.Keys[extra].Code) ? extra - 1 : extra;
    }
}
