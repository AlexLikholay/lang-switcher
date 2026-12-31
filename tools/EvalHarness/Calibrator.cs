using LangSwitcher.Core;

namespace EvalHarness;

/// <summary>
/// The rates the calibration searches under (ticket 052): ADR-0023's targets, false positives per clean word and
/// wrong-language conversions per word, each times <see cref="Headroom"/> (ADR-0038), so that thresholds calibrated on the
/// calibration split keep the targets on the held-out gate split.
/// </summary>
internal static class CalibrationTargets
{
    /// <summary>The share of each target the search may use (ADR-0038): 80 %.</summary>
    internal const double Headroom = 0.8;

    /// <summary><c>normal.verified</c>: 80 % of 1 false positive per 10,000 clean words.</summary>
    internal const double NormalVerified = Headroom / 10_000;

    /// <summary><c>normal.unverified</c> and <c>strict.*</c>: 80 % of 1 per 30,000.</summary>
    internal const double Stricter = Headroom / 30_000;

    /// <summary><c>pair</c>: 80 % of 1 per 100,000.</summary>
    internal const double Pair = Headroom / 100_000;

    /// <summary><c>short.verified</c> (ADR-0049): 80 % of 1 listed short word changed in clean text per 100,000 words.</summary>
    internal const double Short = Headroom / 100_000;

    /// <summary>Every set: 80 % of 1 wrong-language conversion per 10,000 words of each direction.</summary>
    internal const double WrongLanguage = Headroom / 10_000;

    /// <summary><c>typo.auto.*</c> (ADR-0035): 60 % (ADR-0074) of 1 typo correction of clean text per 30,000 words.</summary>
    internal const double Typo = 0.6 / 30_000;

    /// <summary><c>combined.auto.*</c> (ticket 084, ADR-0035): 80 % of 1 combined correction of clean text per 100,000 words.</summary>
    internal const double Combined = Headroom / 100_000;

    /// <summary>The auto sets (ADR-0035): 1 wrong fix per 1,000 typo tokens of each language and direction, the whole of the target.</summary>
    internal const double WrongFix = 1.0 / 1_000;

    /// <summary>In typo mode, with those layout conversions make (ADR-0038): 80 % of <see cref="WrongFix"/>.</summary>
    internal const double WrongFixWithConversions = Headroom * WrongFix;

    /// <summary>In typo mode, the ones <c>typo.auto.*</c> makes itself (ADR-0074): 40 % of <see cref="WrongFix"/>.</summary>
    internal const double TypoWrongFix = 0.4 * WrongFix;

    /// <summary>Every auto set in combined mode (ADR-0074): 60 % of <see cref="WrongFix"/>, so that the words <c>combined.next</c> corrects have room.</summary>
    internal const double CombinedWrongFix = 0.6 * WrongFix;

    /// <summary><c>typo.hint</c>, <c>combined.hint</c> (ticket 084, ADR-0035): 80 % of 1 hint per 1,000 clean words.</summary>
    internal const double Hint = Headroom / 1_000;
}

/// <summary>What the calibration found at one point of the weight grid (ticket 052).</summary>
/// <param name="Weights">The weights.</param>
/// <param name="Stricter">The set of <c>normal.unverified</c> and <c>strict.*</c>, with its exact replay.</param>
/// <param name="NormalVerified">The set of <c>normal.verified</c>, with its exact replay (ALL CAPS with <paramref name="Stricter"/>).</param>
internal sealed record WeightResult(ScoringWeights Weights, SearchResult Stricter, SearchResult NormalVerified)
{
    /// <summary>Whether both sets meet their targets on the calibration split.</summary>
    internal bool Feasible => Stricter.Score.Feasible && NormalVerified.Score.Feasible;
}

/// <summary>A set a search chose, how its exact replay scored, and that replay.</summary>
internal sealed record SearchResult(ThresholdSet Set, SearchScore Score, ReplayMetrics Metrics);

/// <summary>What the calibration chose (ticket 052).</summary>
/// <param name="Points">Every point of the weight grid, in its order.</param>
/// <param name="Chosen">The chosen point.</param>
/// <param name="Pair">The <c>pair</c> set, with the exact replay of the chosen sets with it.</param>
/// <param name="Short">The <c>short.verified</c> set (ADR-0049), with the exact replay of the chosen sets with it (the pair off).</param>
internal sealed record CalibrationResult(IReadOnlyList<WeightResult> Points, WeightResult Chosen, SearchResult Pair, SearchResult Short)
{
    /// <summary>
    /// The layout thresholds: <c>normal.verified</c>, the stricter set as <c>normal.unverified</c> and <c>strict.*</c>, and
    /// <c>pair</c>; the edit weight 1 and every typo and combined set the lowest, which the typo calibration (ticket 084,
    /// <see cref="TypoCalibrator"/>) replaces. Typo decisions change nothing a layout recording sees: it types with
    /// <see cref="TypoMode.Hint"/>.
    /// </summary>
    internal Thresholds ThresholdsWith(ThresholdsProvenance provenance) =>
        new(
            Chosen.Weights with { Edit = 1 },
            Chosen.NormalVerified.Set,
            Chosen.Stricter.Set,
            Chosen.Stricter.Set,
            Chosen.Stricter.Set,
            Pair.Set,
            Lowest,
            Lowest,
            provenance,
            Short.Set);

    private static TypoThresholdSets Lowest { get; } = new(new ThresholdSet(double.Epsilon, double.Epsilon), new ThresholdSet(double.Epsilon, double.Epsilon), new ThresholdSet(double.Epsilon, double.Epsilon));
}

/// <summary>
/// Calibrates the weights and the threshold sets on a recorded corpus (ticket 052; ADR-0023). The scale is fixed by the
/// lexicon-frequency weight, 1; the user-lexicon weight has no data in the corpora and stays at <see cref="UserLexiconWeight"/>.
/// For each pair of the character-model and context-prior weights of the grid:
/// <list type="number">
/// <item>the stricter set (<c>normal.unverified</c>, <c>strict.*</c>): every token decided with it; false positives at most
/// 1 per 30,000 clean words of each language;</item>
/// <item><c>normal.verified</c>, at most the stricter set: tokens in ALL CAPS decided with the stricter set, the others with
/// it; false positives at most 1 per 10,000;</item>
/// </list>
/// each with wrong-language conversions at most 1 per 10,000 words of each direction and the highest lowest recall over the
/// directions' correctable tokens. A set is searched by replaying the corpus under a set, reading what every cell of the
/// grid would decide of each token in the context history that replay builds, taking the best cell, and replaying under
/// it, until the cell repeats (at most <see cref="Rounds"/> rounds); the best set exactly replayed wins. The weights whose
/// sets both meet their targets with the highest lowest recall of <c>normal.verified</c> win (then the most tokens
/// corrected, then the first point). Then <c>pair</c>, at least the stricter set, under its target; then <c>short.verified</c>
/// (ADR-0049), at least <c>normal.verified</c>, under its target, the listed short words converting nothing before it. Deterministic.
/// </summary>
internal static class Calibrator
{
    /// <summary>The weight of the user-lexicon boost: the committed value, which no corpus can calibrate.</summary>
    internal const double UserLexiconWeight = 10;

    /// <summary>The most rounds of a set's search.</summary>
    internal const int Rounds = 8;

    /// <summary>The character-model weights of the grid.</summary>
    internal static IReadOnlyList<double> CharModelWeights { get; } = [0.5, 1, 1.5, 2, 3, 4, 6, 8];

    /// <summary>The context-prior weights of the grid.</summary>
    internal static IReadOnlyList<double> ContextPriorWeights { get; } = [1, 2, 4, 6, 8, 10, 12, 16, 20, 24];

    /// <summary>Calibrates on the grid of weights given (the default grid by default).</summary>
    /// <param name="corpus">The recorded corpus.</param>
    /// <param name="grid">The threshold grid.</param>
    /// <param name="weights">The weight points; the grid of <see cref="CharModelWeights"/> × <see cref="ContextPriorWeights"/> by default.</param>
    /// <returns>The result.</returns>
    internal static CalibrationResult Calibrate(RecordedCorpus corpus, ThresholdGrid grid, IReadOnlyList<ScoringWeights>? weights = null)
    {
        weights ??= [.. CharModelWeights.SelectMany(charModel => ContextPriorWeights.Select(prior => new ScoringWeights(1, charModel, prior, UserLexiconWeight)))];
        var points = new WeightResult[weights.Count];
        Parallel.For(0, weights.Count, i => points[i] = AtWeights(corpus, grid, weights[i]));

        WeightResult chosen = points[0];
        foreach (WeightResult point in points.Skip(1))
        {
            if (Rank(point).IsBetterThan(Rank(chosen)))
            {
                chosen = point;
            }
        }

        SearchResult pair = SearchPair(corpus, grid, chosen);
        SearchResult shortSet = SearchShort(corpus, grid, chosen.Weights, chosen.NormalVerified.Set, chosen.Stricter.Set);
        return new CalibrationResult(points, chosen, pair, shortSet);
    }

    /// <summary>How thresholds decide a replay, the pair off: the verified set, ALL CAPS with the unverified one, and <c>short.verified</c>.</summary>
    internal static ReplayParams ReplayParamsOf(Thresholds thresholds) =>
        new(thresholds.Weights, thresholds.NormalVerified, thresholds.NormalUnverified, Pair: null, Short: thresholds.ShortVerified);

    /// <summary>The <c>short.verified</c> set (ADR-0049) for thresholds whose other sets are given: see the other overload.</summary>
    internal static SearchResult SearchShort(RecordedCorpus corpus, ThresholdGrid grid, Thresholds thresholds) =>
        SearchShort(corpus, grid, thresholds.Weights, thresholds.NormalVerified, thresholds.NormalUnverified);

    /// <summary>
    /// The <c>short.verified</c> set (ADR-0049): at least <c>normal.verified</c>, its listed short words changed in clean text
    /// under its target per language and every direction's wrong-language conversions under theirs, with the most listed
    /// short words corrected; read on a replay in which they convert nothing, then replayed exactly with it.
    /// </summary>
    internal static SearchResult SearchShort(RecordedCorpus corpus, ThresholdGrid grid, ScoringWeights weights, ThresholdSet normalVerified, ThresholdSet caps)
    {
        var replay = new ReplayParams(weights, normalVerified, caps);
        var probe = new ShortProbe(corpus, grid, weights);
        ReplayMetrics main = Replay.Run(corpus, replay, probe);
        var targets = new SearchTargets(CalibrationTargets.Short, CalibrationTargets.WrongLanguage, Floor: normalVerified);
        ThresholdSet shortSet = ThresholdSearch.BestPair(probe.Counts, corpus, grid, targets, main.Wrong).Set;
        ReplayMetrics metrics = Replay.Run(corpus, replay with { Short = shortSet });
        return new SearchResult(shortSet, ShortScoreOf(metrics, targets), metrics);
    }

    /// <summary>How a replay with the listed short words scores against their targets.</summary>
    private static SearchScore ShortScoreOf(ReplayMetrics metrics, SearchTargets targets)
    {
        RecordedCorpus corpus = metrics.Corpus;
        double excess = 0;
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            long count = metrics.ShortFalsePositives[l];
            excess = Math.Max(excess, count == 0 ? 0 : count / (targets.FalsePositiveRate * corpus.CleanWords[l]));
        }

        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            long count = metrics.Wrong[d];
            excess = Math.Max(excess, count == 0 ? 0 : count / (targets.WrongLanguageRate * corpus.BrokenWords[d]));
        }

        return new SearchScore(excess, 1, metrics.ShortCorrected.Sum());
    }

    /// <summary>The sets at one point of the weight grid.</summary>
    internal static WeightResult AtWeights(RecordedCorpus corpus, ThresholdGrid grid, ScoringWeights weights)
    {
        var stricterTargets = new SearchTargets(CalibrationTargets.Stricter, CalibrationTargets.WrongLanguage);
        SearchResult stricter = Search(corpus, grid, weights, set => new ReplayParams(weights, set, set), capsOnGrid: true, stricterTargets);
        var verifiedTargets = new SearchTargets(CalibrationTargets.NormalVerified, CalibrationTargets.WrongLanguage, Ceiling: stricter.Set);
        SearchResult verified = Search(corpus, grid, weights, set => new ReplayParams(weights, set, stricter.Set), capsOnGrid: false, verifiedTargets);
        return new WeightResult(weights, stricter, verified);
    }

    /// <summary>How a weight point ranks: both sets must meet their targets; then <c>normal.verified</c>'s recall.</summary>
    private static SearchScore Rank(WeightResult point) =>
        point.Feasible
            ? point.NormalVerified.Score
            : new SearchScore(Math.Max(2, Math.Max(point.Stricter.Score.Excess, point.NormalVerified.Score.Excess)), point.NormalVerified.Score.MinimumRecall, point.NormalVerified.Score.Corrected);

    /// <summary>A set's search: replay, read every cell, take the best, until it repeats.</summary>
    private static SearchResult Search(
        RecordedCorpus corpus, ThresholdGrid grid, ScoringWeights weights, Func<ThresholdSet, ReplayParams> parameters, bool capsOnGrid, SearchTargets targets)
    {
        ThresholdSet set = targets.Ceiling ?? grid.SetOf(grid.ActIndex(10), grid.MarginIndex(3));
        SearchResult? best = null;
        List<ThresholdSet> visited = [];
        for (int round = 0; round < Rounds && !visited.Contains(set); round++)
        {
            visited.Add(set);
            ReplayParams replay = parameters(set);
            var probe = new MainProbe(corpus, grid, weights, capsOnGrid ? null : replay.Caps);
            ReplayMetrics metrics = Replay.Run(corpus, replay, probe);
            var result = new SearchResult(set, ThresholdSearch.ScoreOf(metrics, targets), metrics);
            if (best is null || result.Score.IsBetterThan(best.Score))
            {
                best = result;
            }

            set = ThresholdSearch.Best(probe.Counts, corpus, grid, targets).Set;
        }

        return best!;
    }

    /// <summary>The <c>pair</c> set: at least the stricter set, under its target, with the chosen sets deciding the tokens.</summary>
    private static SearchResult SearchPair(RecordedCorpus corpus, ThresholdGrid grid, WeightResult chosen)
    {
        ThresholdSet floor = chosen.Stricter.Set;
        var replay = new ReplayParams(chosen.Weights, chosen.NormalVerified.Set, floor, floor);
        var probe = new PairProbe(corpus, grid, chosen.Weights, replay.Main);
        ReplayMetrics main = Replay.Run(corpus, replay, probe);
        var targets = new SearchTargets(CalibrationTargets.Pair, CalibrationTargets.WrongLanguage, Floor: floor);
        ThresholdSet pair = ThresholdSearch.BestPair(probe.Counts, corpus, grid, targets, main.Wrong).Set;
        ReplayMetrics metrics = Replay.Run(corpus, replay with { Pair = pair });
        return new SearchResult(pair, PairScoreOf(metrics, targets), metrics);
    }

    /// <summary>How a replay with the pair on scores against the pair's targets.</summary>
    private static SearchScore PairScoreOf(ReplayMetrics metrics, SearchTargets targets)
    {
        RecordedCorpus corpus = metrics.Corpus;
        double excess = 0;
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            long count = metrics.PairFalsePositives[l];
            excess = Math.Max(excess, count == 0 ? 0 : count / (targets.FalsePositiveRate * corpus.CleanWords[l]));
        }

        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            long count = metrics.Wrong[d] + metrics.PairWrong[d];
            excess = Math.Max(excess, count == 0 ? 0 : count / (targets.WrongLanguageRate * corpus.BrokenWords[d]));
        }

        return new SearchScore(excess, 1, metrics.PairCorrected.Sum());
    }

    /// <summary>
    /// Reads what every cell of the grid would decide of each scored token, in the context history of the replay it sees
    /// (<see cref="ScoredToken.Analyse"/>): the best text converts where <c>act ≤ Evidence</c> and <c>margin ≤ Margin</c>; the
    /// text the tie-break picks where the margin is above the best's Margin, at most its own, and <c>act</c> at most both
    /// Evidences. Tokens in ALL CAPS decided with a fixed set count in every cell alike.
    /// </summary>
    internal sealed class MainProbe(RecordedCorpus corpus, ThresholdGrid grid, ScoringWeights weights, ThresholdSet? fixedCaps) : IReplayProbe
    {
        private readonly int _languages = corpus.Languages.Length;
        private readonly int _directions = corpus.Directions.Length;

        internal GridCounts Counts { get; } = new(grid, corpus.Languages.Length + (2 * corpus.Directions.Length));

        public void Scored(RecordedRun run, in RecordedDecision decision, bool caps, IReadOnlyList<string> history)
        {
            ScoredToken scored = decision.Scored!;
            if (scored.Set is ThresholdSetId.ShortVerified or ThresholdSetId.BlockedWord)
            {
                // A listed short word (ADR-0049) and a blocked word (ADR-0066) are decided by short.verified, which is searched after the main sets.
                return;
            }

            if (caps && fixedCaps is { } set)
            {
                if (scored.Choose(weights, set, history, decision.LastManualLayouts) is ScoreChoice.Convert convert && MetricOf(run, decision, scored, convert.Text) is int fixedMetric)
                {
                    Counts.AddEverywhere(fixedMetric);
                }

                return;
            }

            ScoreAnalysis analysis = scored.Analyse(weights, history, decision.LastManualLayouts);

            // A word that gives way to its preferred twin or a listed short word (ADR-0063) does so by the Margin alone, whatever the act; one after a leading
            // letter key (ADR-0067) or before its twin (ADR-0070) as any token, but a preferred word after the key (ADR-0069), which needs no act either.
            bool vetoed = scored.Vetoed is not null && scored.Set is not (ThresholdSetId.LeadingLetterKey or ThresholdSetId.TwinWord);
            bool preferred = scored.IsPreferredAfterLeadingKey(analysis.Best);
            int bestAct = grid.ActIndex(vetoed || preferred ? double.PositiveInfinity : analysis.BestEvidence);
            int bestMargin = grid.MarginIndex(vetoed ? analysis.BestEvidence : preferred ? Math.Min(analysis.BestEvidence, analysis.BestMargin) : analysis.BestMargin);
            if (MetricOf(run, decision, scored, analysis.Best) is int best)
            {
                Counts.Add(best, bestAct, bestMargin);
            }

            if (analysis.Picked >= 0 && MetricOf(run, decision, scored, analysis.Picked) is int picked)
            {
                Counts.AddBand(picked, Math.Min(bestAct, grid.ActIndex(analysis.PickedEvidence)), bestMargin, grid.MarginIndex(analysis.PickedMargin));
            }
        }

        public void Pair(RecordedRun run, in RecordedDecision decision, int word, IReadOnlyList<string> history)
        {
        }

        /// <summary>The metric a conversion to a text counts in: a false positive, a correction of a correctable token, a wrong-language conversion; none for a correction of a token that is not correctable.</summary>
        private int? MetricOf(RecordedRun run, in RecordedDecision decision, ScoredToken scored, int text) =>
            run.Clean ? run.Group
            : ((decision.OwnTexts >> text) & 1) == 0 ? _languages + _directions + run.Group
            : decision.Correctable ? _languages + run.Group
            : null;
    }

    /// <summary>Reads what every cell of the grid would decide of each listed short word (ADR-0049), as <see cref="MainProbe"/> reads a token.</summary>
    private sealed class ShortProbe(RecordedCorpus corpus, ThresholdGrid grid, ScoringWeights weights) : IReplayProbe
    {
        private readonly int _languages = corpus.Languages.Length;
        private readonly int _directions = corpus.Directions.Length;

        internal GridCounts Counts { get; } = new(grid, corpus.Languages.Length + (2 * corpus.Directions.Length));

        public void Scored(RecordedRun run, in RecordedDecision decision, bool caps, IReadOnlyList<string> history)
        {
            ScoredToken scored = decision.Scored!;
            if (scored.Set != ThresholdSetId.ShortVerified)
            {
                return;
            }

            ScoreAnalysis analysis = scored.Analyse(weights, history, decision.LastManualLayouts);
            int bestAct = grid.ActIndex(analysis.BestEvidence);
            int bestMargin = grid.MarginIndex(analysis.BestMargin);
            Counts.Add(MetricOf(run, decision, analysis.Best), bestAct, bestMargin);
            if (analysis.Picked >= 0)
            {
                Counts.AddBand(MetricOf(run, decision, analysis.Picked), Math.Min(bestAct, grid.ActIndex(analysis.PickedEvidence)), bestMargin, grid.MarginIndex(analysis.PickedMargin));
            }
        }

        public void Pair(RecordedRun run, in RecordedDecision decision, int word, IReadOnlyList<string> history)
        {
        }

        /// <summary>A false positive, a listed word turned into its own text, or a wrong-language conversion.</summary>
        private int MetricOf(RecordedRun run, in RecordedDecision decision, int text) =>
            run.Clean ? run.Group
            : ((decision.OwnTexts >> text) & 1) != 0 ? _languages + run.Group
            : _languages + _directions + run.Group;
    }

    /// <summary>Reads what every cell of the grid would decide of each short word the retroactive pair judged.</summary>
    internal sealed class PairProbe(RecordedCorpus corpus, ThresholdGrid grid, ScoringWeights weights, ThresholdSet main) : IReplayProbe
    {
        private readonly int _languages = corpus.Languages.Length;
        private readonly int _directions = corpus.Directions.Length;

        /// <summary>The lowest Evidence and Margin of the run's short words so far.</summary>
        private double _evidence;
        private double _margin;

        internal GridCounts Counts { get; } = new(grid, corpus.Languages.Length + (2 * corpus.Directions.Length));

        public void Scored(RecordedRun run, in RecordedDecision decision, bool caps, IReadOnlyList<string> history)
        {
        }

        public void Pair(RecordedRun run, in RecordedDecision decision, int word, IReadOnlyList<string> history)
        {
            // A short word converts only in the cells where every nearer one of its run does (ADR-0057).
            ScoredPair pair = decision.Pairs[word];
            (double evidence, double margin) = pair.Analyse(weights, history);
            if (pair.IsTwin)
            {
                // Decided by normal.verified (ADR-0078, ADR-0080), in every cell alike.
                double converts = pair.Passes(weights, pair.TwinSetOf(main), history) ? double.PositiveInfinity : double.NegativeInfinity;
                (evidence, margin) = (converts, converts);
            }

            (_evidence, _margin) = word == 0 ? (evidence, margin) : (Math.Min(_evidence, evidence), Math.Min(_margin, margin));
            int metric = run.Clean ? run.Group
                : ((decision.OwnPairs >> word) & 1) != 0 ? _languages + run.Group
                : _languages + _directions + run.Group;
            Counts.Add(metric, grid.ActIndex(_evidence), grid.MarginIndex(_margin));
        }
    }
}
