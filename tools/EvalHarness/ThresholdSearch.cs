using LangSwitcher.Core;

namespace EvalHarness;

/// <summary>
/// The thresholds a search may choose (ticket 052): <c>act</c> and <c>margin</c> each a positive multiple of its step, up to
/// its count of steps.
/// </summary>
/// <param name="ActStep">The step of <c>act</c>.</param>
/// <param name="ActCount">The number of <c>act</c> values.</param>
/// <param name="MarginStep">The step of <c>margin</c>.</param>
/// <param name="MarginCount">The number of <c>margin</c> values.</param>
internal sealed record ThresholdGrid(double ActStep, int ActCount, double MarginStep, int MarginCount)
{
    /// <summary>The grid of the calibration: <c>act</c> 0.25 to 60, <c>margin</c> 0.25 to 30, by 0.25.</summary>
    internal static ThresholdGrid Default { get; } = new(0.25, 240, 0.25, 120);

    /// <summary>The cells.</summary>
    internal int Cells => ActCount * MarginCount;

    /// <summary>The <c>act</c> value of an index.</summary>
    internal double Act(int i) => (i + 1) * ActStep;

    /// <summary>The <c>margin</c> value of an index.</summary>
    internal double Margin(int j) => (j + 1) * MarginStep;

    /// <summary>The set of a cell.</summary>
    internal ThresholdSet SetOf(int i, int j) => new(Act(i), Margin(j));

    /// <summary>The index of the highest <c>act</c> an Evidence reaches; −1 where it reaches none (not a number included).</summary>
    internal int ActIndex(double evidence) => IndexReached(evidence, ActStep, ActCount);

    /// <summary>The index of the highest <c>margin</c> a Margin reaches; −1 where it reaches none (not a number included).</summary>
    internal int MarginIndex(double margin) => IndexReached(margin, MarginStep, MarginCount);

    /// <summary>The cell of a set, which must be on the grid.</summary>
    internal (int Act, int Margin) CellOf(ThresholdSet set) => (ActIndex(set.Act), MarginIndex(set.Margin));

    private static int IndexReached(double value, double step, int count)
    {
        if (!(value >= step))
        {
            return -1;
        }

        if (value >= count * step)
        {
            return count - 1;
        }

        // The values are compared as the policy compares them: value ≥ (i + 1)·step.
        int i = Math.Clamp((int)Math.Floor(value / step) - 1, 0, count - 1);
        while (i + 1 < count && value >= (i + 2) * step)
        {
            i++;
        }

        while (i >= 0 && !(value >= (i + 1) * step))
        {
            i--;
        }

        return i;
    }
}

/// <summary>
/// Counts over every cell of a <see cref="ThresholdGrid"/> at once (ticket 052): each token adds to the cells where a
/// metric counts it, which are rectangles of the grid; marked at their corners and summed once, from the highest cell down.
/// A token counted where <c>act ≤ A</c> and <c>margin ≤ M</c> is marked at (A, M).
/// </summary>
internal sealed class GridCounts
{
    private readonly ThresholdGrid _grid;
    private readonly long[][] _marks;
    private readonly long[] _constant;
    private bool _summed;

    /// <summary>Counts of the metrics given.</summary>
    internal GridCounts(ThresholdGrid grid, int metrics)
    {
        _grid = grid;
        _marks = [.. Enumerable.Range(0, metrics).Select(_ => new long[grid.Cells])];
        _constant = new long[metrics];
    }

    /// <summary>Counts a token in every cell where <c>act ≤ grid.Act(act)</c> and <c>margin ≤ grid.Margin(margin)</c>.</summary>
    internal void Add(int metric, int act, int margin, long count = 1)
    {
        if (act >= 0 && margin >= 0)
        {
            _marks[metric][(act * _grid.MarginCount) + margin] += count;
        }
    }

    /// <summary>
    /// Counts a token in every cell where <c>act ≤ grid.Act(act)</c> and <c>grid.Margin(above) &lt; margin ≤ grid.Margin(upTo)</c>.
    /// </summary>
    internal void AddBand(int metric, int act, int above, int upTo)
    {
        if (upTo > above)
        {
            Add(metric, act, upTo);
            Add(metric, act, above, -1);
        }
    }

    /// <summary>Counts a token in every cell.</summary>
    internal void AddEverywhere(int metric) => _constant[metric]++;

    /// <summary>The count of a metric at a cell.</summary>
    internal long At(int metric, int act, int margin)
    {
        if (!_summed)
        {
            Sum();
        }

        return _marks[metric][(act * _grid.MarginCount) + margin] + _constant[metric];
    }

    /// <summary>Sums the marks so that each cell holds every mark at or above it in both thresholds.</summary>
    private void Sum()
    {
        int acts = _grid.ActCount;
        int margins = _grid.MarginCount;
        foreach (long[] marks in _marks)
        {
            for (int i = acts - 1; i >= 0; i--)
            {
                for (int j = margins - 1; j >= 0; j--)
                {
                    long sum = marks[(i * margins) + j];
                    if (j + 1 < margins)
                    {
                        sum += marks[(i * margins) + j + 1];
                    }

                    if (i + 1 < acts)
                    {
                        sum += marks[((i + 1) * margins) + j];
                        if (j + 1 < margins)
                        {
                            sum -= marks[((i + 1) * margins) + j + 1];
                        }
                    }

                    marks[(i * margins) + j] = sum;
                }
            }
        }

        _summed = true;
    }
}

/// <summary>
/// What a search asks of a threshold set (ticket 052, ADR-0023): its targets, and its bounds on the grid.
/// </summary>
/// <param name="FalsePositiveRate">The most false positives per clean word in each language.</param>
/// <param name="WrongLanguageRate">The most wrong-language conversions per word in each direction.</param>
/// <param name="Floor">The set must be at least this, both thresholds; none for no floor.</param>
/// <param name="Ceiling">The set must be at most this, both thresholds; none for no ceiling.</param>
internal sealed record SearchTargets(double FalsePositiveRate, double WrongLanguageRate, ThresholdSet? Floor = null, ThresholdSet? Ceiling = null);

/// <summary>How good a set is (ticket 052): whether it meets its targets (how far it exceeds the worst), then its recall.</summary>
/// <param name="Excess">The worst count over its cap: at most 1 where every target is met.</param>
/// <param name="MinimumRecall">The lowest recall of the directions.</param>
/// <param name="Corrected">The tokens corrected in every direction.</param>
internal readonly record struct SearchScore(double Excess, double MinimumRecall, long Corrected)
{
    /// <summary>Whether every target is met.</summary>
    internal bool Feasible => Excess <= 1;

    /// <summary>
    /// Whether this is better than another: meeting the targets first, else exceeding them less; then the higher lowest
    /// recall, then more tokens corrected. Equal scores are no better.
    /// </summary>
    internal bool IsBetterThan(SearchScore other) =>
        Feasible != other.Feasible ? Feasible
        : !Feasible && Excess != other.Excess ? Excess < other.Excess
        : MinimumRecall != other.MinimumRecall ? MinimumRecall > other.MinimumRecall
        : Corrected > other.Corrected;
}

/// <summary>
/// Searches the threshold sets of the main decision and of the retroactive pair on a recorded corpus (ticket 052).
/// The metrics of the main decision are the false positives of each language, then the corrected correctable tokens and
/// the wrong-language conversions of each direction; those of the pair its false positives, corrections and
/// wrong-language conversions.
/// </summary>
internal static class ThresholdSearch
{
    /// <summary>
    /// The set that meets the targets with the highest lowest recall (then the most tokens corrected, then the highest
    /// <c>act</c>, then the highest <c>margin</c>) over the cells within the bounds, of the counts of a main search; where
    /// none meets them, the one that exceeds them least.
    /// </summary>
    /// <param name="counts">The counts of every cell.</param>
    /// <param name="corpus">The corpus counted.</param>
    /// <param name="grid">The grid.</param>
    /// <param name="targets">The targets and bounds.</param>
    /// <returns>The best cell's set and score.</returns>
    internal static (ThresholdSet Set, SearchScore Score) Best(GridCounts counts, RecordedCorpus corpus, ThresholdGrid grid, SearchTargets targets)
    {
        int languages = corpus.Languages.Length;
        int directions = corpus.Directions.Length;
        (int lowAct, int lowMargin, int highAct, int highMargin) = Bounds(grid, targets);
        (ThresholdSet Set, SearchScore Score)? best = null;
        for (int i = lowAct; i <= highAct; i++)
        {
            for (int j = lowMargin; j <= highMargin; j++)
            {
                double excess = 0;
                for (int l = 0; l < languages; l++)
                {
                    excess = Math.Max(excess, Over(counts.At(l, i, j), targets.FalsePositiveRate * corpus.CleanWords[l]));
                }

                double minimumRecall = 1;
                long corrected = 0;
                for (int d = 0; d < directions; d++)
                {
                    long fixedTokens = counts.At(languages + d, i, j);
                    corrected += fixedTokens;
                    if (corpus.Correctable[d] > 0)
                    {
                        minimumRecall = Math.Min(minimumRecall, (double)fixedTokens / corpus.Correctable[d]);
                    }

                    excess = Math.Max(excess, Over(counts.At(languages + directions + d, i, j), targets.WrongLanguageRate * corpus.BrokenWords[d]));
                }

                var score = new SearchScore(excess, minimumRecall, corrected);

                // Ascending in act, then margin: a later cell that scores alike is the more conservative.
                if (best is null || score.IsBetterThan(best.Value.Score) || !best.Value.Score.IsBetterThan(score))
                {
                    best = (grid.SetOf(i, j), score);
                }
            }
        }

        return best ?? throw new InvalidOperationException("The bounds leave no cell of the grid.");
    }

    /// <summary>
    /// The <c>pair</c> set that keeps its false positives under their rate and every direction's wrong-language
    /// conversions, the main decision's (<paramref name="mainWrong"/>) and the pair's, under theirs, with the most short words
    /// corrected (then the highest <c>act</c>, then the highest <c>margin</c>); where none meets them, the one that exceeds
    /// them least.
    /// </summary>
    internal static (ThresholdSet Set, SearchScore Score) BestPair(
        GridCounts counts, RecordedCorpus corpus, ThresholdGrid grid, SearchTargets targets, long[] mainWrong)
    {
        int languages = corpus.Languages.Length;
        int directions = corpus.Directions.Length;
        (int lowAct, int lowMargin, int highAct, int highMargin) = Bounds(grid, targets);
        (ThresholdSet Set, SearchScore Score)? best = null;
        for (int i = lowAct; i <= highAct; i++)
        {
            for (int j = lowMargin; j <= highMargin; j++)
            {
                double excess = 0;
                for (int l = 0; l < languages; l++)
                {
                    excess = Math.Max(excess, Over(counts.At(l, i, j), targets.FalsePositiveRate * corpus.CleanWords[l]));
                }

                long corrected = 0;
                for (int d = 0; d < directions; d++)
                {
                    corrected += counts.At(languages + d, i, j);
                    excess = Math.Max(excess, Over(mainWrong[d] + counts.At(languages + directions + d, i, j), targets.WrongLanguageRate * corpus.BrokenWords[d]));
                }

                var score = new SearchScore(excess, MinimumRecall: 1, corrected);
                if (best is null || score.IsBetterThan(best.Value.Score) || !best.Value.Score.IsBetterThan(score))
                {
                    best = (grid.SetOf(i, j), score);
                }
            }
        }

        return best ?? throw new InvalidOperationException("The bounds leave no cell of the grid.");
    }

    /// <summary>How a replay scores against targets, as <see cref="Best"/> scores a cell.</summary>
    internal static SearchScore ScoreOf(ReplayMetrics metrics, SearchTargets targets)
    {
        RecordedCorpus corpus = metrics.Corpus;
        double excess = 0;
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            excess = Math.Max(excess, Over(metrics.FalsePositives[l], targets.FalsePositiveRate * corpus.CleanWords[l]));
        }

        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            excess = Math.Max(excess, Over(metrics.Wrong[d], targets.WrongLanguageRate * corpus.BrokenWords[d]));
        }

        return new SearchScore(excess, metrics.MinimumRecall, metrics.Corrected.Sum());
    }

    /// <summary>A count over its cap: 0 for none, +∞ for some where the cap is 0.</summary>
    private static double Over(long count, double cap) => count == 0 ? 0 : count / cap;

    private static (int LowAct, int LowMargin, int HighAct, int HighMargin) Bounds(ThresholdGrid grid, SearchTargets targets)
    {
        int lowAct = 0;
        int lowMargin = 0;
        if (targets.Floor is { } floor)
        {
            // The lowest cell at or above the floor.
            while (lowAct < grid.ActCount - 1 && grid.Act(lowAct) < floor.Act)
            {
                lowAct++;
            }

            while (lowMargin < grid.MarginCount - 1 && grid.Margin(lowMargin) < floor.Margin)
            {
                lowMargin++;
            }
        }

        int highAct = grid.ActCount - 1;
        int highMargin = grid.MarginCount - 1;
        if (targets.Ceiling is { } ceiling)
        {
            highAct = Math.Max(grid.ActIndex(ceiling.Act), lowAct);
            highMargin = Math.Max(grid.MarginIndex(ceiling.Margin), lowMargin);
        }

        return (lowAct, lowMargin, highAct, highMargin);
    }
}
