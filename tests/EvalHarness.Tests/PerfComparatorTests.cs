namespace EvalHarness.Tests;

/// <summary>
/// The perf comparator of ticket 053 (ADR-0023): more than 20 % above the baseline fails, the decision's p99 at or above
/// 5 ms fails whatever the baseline, only runs of one runner class compare; and the JSON of a run reads back as written.
/// </summary>
public sealed class PerfComparatorTests
{
    private static readonly PerfResult _baseline = Result(
        "github-ubuntu-latest",
        ("decision.p50", "us", 5.0),
        ("decision.p99", "us", 40.0),
        ("lexiconLookup.p99", "us", 1.5),
        ("packOpen.uk", "ms", 16.0),
        ("memory.threePacks", "MB", 21.0));

    [Fact]
    public void ThirtyPercentSlower_Fails_OnEveryMetric()
    {
        PerfComparison comparison = PerfComparator.Compare(_baseline, Scaled(_baseline, 1.30));

        Assert.False(comparison.Passed);
        Assert.All(comparison.Rows, row => Assert.Equal(PerfVerdict.Regression, row.Verdict));
        Assert.All(comparison.Rows, row => Assert.Equal(0.30, row.Change, precision: 9));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.5)]
    [InlineData(1.10)]
    [InlineData(1.20)]
    public void UpToTwentyPercentSlower_OrFaster_Passes(double factor)
    {
        PerfComparison comparison = PerfComparator.Compare(_baseline, Scaled(_baseline, factor));

        Assert.True(comparison.Passed);
        Assert.Empty(comparison.Notes);
    }

    [Fact]
    public void JustOverTwentyPercent_OnOneMetric_FailsThatMetricOnly()
    {
        PerfResult current = _baseline with
        {
            Metrics = [.. _baseline.Metrics.Select(metric => metric.Name == "packOpen.uk" ? metric with { Median = 19.21 } : metric)],
        };

        PerfComparison comparison = PerfComparator.Compare(_baseline, current);

        Assert.False(comparison.Passed);
        Assert.Equal(["packOpen.uk"], comparison.Rows.Where(row => row.Verdict != PerfVerdict.Pass).Select(row => row.Metric));
    }

    [Theory]
    [InlineData(5000.0)]
    [InlineData(5001.0)]
    public void ADecisionP99AtOrAbove5Ms_IsOverBudget_EvenWhenTheBaselineWasAsSlow(double p99)
    {
        PerfResult slow = _baseline with
        {
            Metrics = [.. _baseline.Metrics.Select(metric => metric.Name == "decision.p99" ? metric with { Median = p99 } : metric)],
        };

        PerfComparison comparison = PerfComparator.Compare(slow, slow);

        PerfRow row = Assert.Single(comparison.Rows, row => row.Metric == "decision.p99");
        Assert.Equal((PerfVerdict.OverBudget, 5000.0), (row.Verdict, row.Budget));
        Assert.False(comparison.Passed);
    }

    [Fact]
    public void ADecisionP99Under5Ms_ButMoreThanTwentyPercentSlower_IsARegression()
    {
        PerfComparison comparison = PerfComparator.Compare(_baseline, Scaled(_baseline, 2.0));

        Assert.Equal(PerfVerdict.Regression, Assert.Single(comparison.Rows, row => row.Metric == "decision.p99").Verdict);
    }

    [Fact]
    public void RunsOfAnotherRunnerClass_DoNotCompare()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => PerfComparator.Compare(_baseline, _baseline with { RunnerClass = "cloud-4vcpu" }));

        Assert.Contains("github-ubuntu-latest", error.Message, StringComparison.Ordinal);
        Assert.Contains("cloud-4vcpu", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACurrentRunWithoutAMetricOfTheBaseline_DoesNotCompare()
    {
        PerfResult current = _baseline with { Metrics = [.. _baseline.Metrics.Where(metric => metric.Name != "decision.p99")] };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => PerfComparator.Compare(_baseline, current));

        Assert.Contains("decision.p99", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void OtherPacksThresholdsSliceOrRounds_AreNoted_AndStillCompared()
    {
        PerfResult current = _baseline with
        {
            Packs = [("en", "aa"), ("ru", "bb2"), ("uk", "cc")],
            Thresholds = "ee",
            WordsPerLanguage = 10_000,
            Runs = 3,
        };

        PerfComparison comparison = PerfComparator.Compare(_baseline, current);

        Assert.True(comparison.Passed);
        Assert.Equal(4, comparison.Notes.Count);
        Assert.Contains(comparison.Notes, note => note.Contains("ru", StringComparison.Ordinal));
    }

    [Fact]
    public void TheMarkdown_ListsEveryMetricWithItsChange_AndTheVerdict()
    {
        string markdown = PerfComparator.Markdown(PerfComparator.Compare(_baseline, Scaled(_baseline, 1.30)));

        Assert.Contains("| decision.p99 | us | 40.0 | 52.0 | +30.0 % | < 5000 | regression |", markdown, StringComparison.Ordinal);
        Assert.Contains("| memory.threePacks | MB | 21.0 | 27.3 | +30.0 % |  | regression |", markdown, StringComparison.Ordinal);
        Assert.Contains("Failed", markdown, StringComparison.Ordinal);
        Assert.Contains("github-ubuntu-latest", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void PairsMeasuredInTurn_CompareByTheMedianOfTheirRatios_SoThatTheMachinesDriftCancels()
    {
        // ADR-0039: each pair is the reference and the head measured one after the other on one machine. Here the machine is
        // faster for the first two pairs: each head is 5 % slower than its reference, but the medians alone differ by 31 %.
        PerfResult[] references = [Scaled(_baseline, 0.8), Scaled(_baseline, 0.8), Scaled(_baseline, 1.0)];
        PerfResult[] heads = [Scaled(_baseline, 0.84), Scaled(_baseline, 1.05), Scaled(_baseline, 1.05)];

        PerfComparison comparison = PerfComparator.Compare(references, heads);

        Assert.True(comparison.Passed);
        Assert.Equal(3, comparison.Pairs);
        PerfRow row = Assert.Single(comparison.Rows, row => row.Metric == "decision.p99");
        Assert.Equal((32.0, 42.0, 0.05), (row.Baseline, row.Current, Math.Round(row.Change, 9)));
    }

    [Fact]
    public void ASlowdownInEveryPair_FailsWhateverTheDrift()
    {
        PerfResult[] references = [Scaled(_baseline, 0.8), Scaled(_baseline, 1.0), Scaled(_baseline, 1.2)];
        PerfResult[] heads = [Scaled(_baseline, 0.8 * 1.3), Scaled(_baseline, 1.0 * 1.3), Scaled(_baseline, 1.2 * 1.1)];

        PerfComparison comparison = PerfComparator.Compare(references, heads);

        Assert.False(comparison.Passed);
        Assert.All(comparison.Rows, row => Assert.Equal((PerfVerdict.Regression, 0.30), (row.Verdict, Math.Round(row.Change, 9))));
    }

    [Fact]
    public void AMaximum_ComparesByTheLowestProcessOfEachSide_SoThatDisturbedProcessesDoNotFailIt()
    {
        // ADR-0052, the pairs' changes of CI run 51109497919 (ticket 110): five of nine are above 15 %, their median 33 %,
        // though the measured code was the reference's.
        double[] heads = [185, 102, 115, 133, 93, 148, 174, 233, 96];

        PerfComparison comparison = Pairs("typoCandidates.ru.max", [.. heads.Select(_ => 100.0)], heads);

        Assert.True(comparison.Passed);
        PerfRow row = Assert.Single(comparison.Rows);
        Assert.Equal((100.0, 93.0, -0.07), (row.Baseline, row.Current, Math.Round(row.Change, 9)));
    }

    [Theory]
    [InlineData(1.20, true)]
    [InlineData(1.21, false)]
    public void AMaximum_SlowerInEveryProcess_FailsAboveTwentyPercent(double factor, bool passes)
    {
        double[] references = [100, 180, 104];
        double[] heads = [.. new[] { 250.0, 103, 100 }.Select(value => value * factor)];

        Assert.Equal(passes, Pairs("typoCandidates.ru.max", references, heads).Passed);
    }

    [Fact]
    public void AP99_StillComparesByTheMedianOfThePairs()
    {
        // The lowest process of each side is the same: only the median of the pairs' changes shows the slowdown.
        PerfComparison comparison = Pairs("typoCandidates.ru.p99", [100, 100, 100], [100, 121, 125]);

        PerfRow row = Assert.Single(comparison.Rows);
        Assert.Equal((PerfVerdict.Regression, 0.21), (row.Verdict, Math.Round(row.Change, 9)));
    }

    [Fact]
    public void TheMarkdown_OfPairs_SaysHowAMaximumIsCompared()
    {
        Assert.Contains("lowest process", PerfComparator.Markdown(Pairs("typoCandidates.ru.max", [100, 100], [100, 100])), StringComparison.Ordinal);
        Assert.DoesNotContain("lowest process", PerfComparator.Markdown(Pairs("typoCandidates.ru.max", [100], [100])), StringComparison.Ordinal);
    }

    [Fact]
    public void PairsOfUnequalCount_OrNone_OrOfAnotherRunnerClass_DoNotCompare()
    {
        Assert.Throws<InvalidOperationException>(() => PerfComparator.Compare([_baseline, _baseline], [_baseline]));
        Assert.Throws<InvalidOperationException>(() => PerfComparator.Compare([], []));
        Assert.Throws<InvalidOperationException>(() => PerfComparator.Compare([_baseline, _baseline], [_baseline, _baseline with { RunnerClass = "other" }]));
    }

    [Fact]
    public void TheMarkdown_SaysHowManyPairsWereMeasured()
    {
        Assert.Contains("3 pairs measured in turn", PerfComparator.Markdown(PerfComparator.Compare([_baseline, _baseline, _baseline], [_baseline, _baseline, _baseline])), StringComparison.Ordinal);
        Assert.DoesNotContain("pairs measured", PerfComparator.Markdown(PerfComparator.Compare(_baseline, _baseline)), StringComparison.Ordinal);
    }

    [Fact]
    public void AResult_ReadsBackAsWritten()
    {
        PerfResult result = _baseline with { Metrics = [new PerfMetric("decision.p99", "us", 38.25, 36.5, 41.75)] };

        string json = PerfJson.Write(result);
        PerfResult read = PerfJson.Parse(json);

        Assert.Equal((result.RunnerClass, result.Runs, result.WordsPerLanguage, result.Thresholds), (read.RunnerClass, read.Runs, read.WordsPerLanguage, read.Thresholds));
        Assert.Equal(result.Packs, read.Packs);
        Assert.Equal(result.Metrics, read.Metrics);
        Assert.Equal(json, PerfJson.Write(read));
        Assert.EndsWith("\n", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("""{"format":2,"runnerClass":"x","runs":5,"wordsPerLanguage":1,"packs":{},"thresholds":"t","metrics":[]}""")]
    [InlineData("""{"format":1,"runnerClass":"","runs":5,"wordsPerLanguage":1,"packs":{},"thresholds":"t","metrics":[]}""")]
    [InlineData("""{"format":1,"runnerClass":"x","runs":0,"wordsPerLanguage":1,"packs":{},"thresholds":"t","metrics":[]}""")]
    [InlineData("""{"format":1,"runnerClass":"x","runs":5,"wordsPerLanguage":1,"packs":{},"thresholds":"t","metrics":[{"name":"a","unit":"us","median":-1,"min":1,"max":1}]}""")]
    public void AnInvalidResult_IsRejected(string json) => Assert.Throws<FormatException>(() => PerfJson.Parse(json));

    private static PerfResult Result(string runnerClass, params (string Name, string Unit, double Median)[] metrics) =>
        new(runnerClass, 5, 20_000, [("en", "aa"), ("ru", "bb"), ("uk", "cc")], "dd", [.. metrics.Select(metric => new PerfMetric(metric.Name, metric.Unit, metric.Median, metric.Median, metric.Median))]);

    private static PerfComparison Pairs(string metric, double[] references, double[] heads) => PerfComparator.Compare(
        [.. references.Select(value => Result("github-ubuntu-latest", (metric, "us", value)))],
        [.. heads.Select(value => Result("github-ubuntu-latest", (metric, "us", value)))]);

    private static PerfResult Scaled(PerfResult result, double factor) =>
        result with { Metrics = [.. result.Metrics.Select(metric => metric with { Median = metric.Median * factor, Min = metric.Min * factor, Max = metric.Max * factor })] };
}
