namespace EvalHarness.Tests;

/// <summary>
/// The committed performance baseline (ticket 053; ADR-0023), copied next to the tests: measured on CI's Linux runner class
/// with N rounds, every metric of the en, ru and uk packs, the decision's p99 inside its budget.
/// </summary>
public sealed class RepositoryPerfBaselineTests
{
    [Fact]
    public void TheBaseline_IsOfTheCiRunnerClass_WithEveryMetric_AndInsideTheBudget()
    {
        PerfResult baseline = PerfJson.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "perf", "baseline.json")));

        Assert.Equal("github-ubuntu-latest", baseline.RunnerClass);
        Assert.True(baseline.Runs >= 5, $"{baseline.Runs} rounds");
        Assert.Equal(["en", "ru", "uk"], baseline.Packs.Select(pack => pack.Language));
        Assert.Equal(PerfMeasurement.MetricNames(["en", "ru", "uk"]), baseline.Metrics.Select(metric => metric.Name));
        Assert.True(PerfComparator.Compare(baseline, baseline).Passed);
    }
}
