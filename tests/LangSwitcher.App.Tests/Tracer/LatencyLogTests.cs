using LangSwitcher.App.Tracer;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>
/// The tracer host's latency log (ticket 015, tracer-only): durations and counts by enum value, summed up as text made of
/// enum names and numbers only (ADR-0011).
/// </summary>
public sealed class LatencyLogTests
{
    private enum TestMetric
    {
        Decision,
        Switch,
    }

    private enum TestEvent
    {
        Refused,
        Fault,
    }

    [Fact]
    public void KeepsTheDurationsOfEachMetric_InOrder()
    {
        var log = new LatencyLog();

        log.RecordDuration(TestMetric.Decision, Ms(2));
        log.RecordDuration(TestMetric.Switch, Ms(5));
        log.RecordDuration(TestMetric.Decision, Ms(1));

        Assert.Equal([Ms(2), Ms(1)], log.DurationsOf(TestMetric.Decision));
        Assert.Equal([Ms(5)], log.DurationsOf(TestMetric.Switch));
    }

    [Fact]
    public void CountsEachEvent()
    {
        var log = new LatencyLog();

        log.Count(TestEvent.Refused);
        log.Count(TestEvent.Refused);

        Assert.Equal((2, 0), (log.CountOf(TestEvent.Refused), log.CountOf(TestEvent.Fault)));
    }

    [Fact]
    public void TakesReportsFromManyThreadsAtOnce()
    {
        var log = new LatencyLog();

        Parallel.For(0, 10_000, i =>
        {
            log.RecordDuration(TestMetric.Decision, Ms(i % 7));
            log.Count(TestEvent.Refused);
        });

        Assert.Equal(10_000, log.DurationsOf(TestMetric.Decision).Count);
        Assert.Equal(10_000, log.CountOf(TestEvent.Refused));
    }

    [Theory]
    [InlineData(0.5, 2)]
    [InlineData(0.75, 3)]
    [InlineData(0.95, 4)]
    [InlineData(0.99, 4)]
    [InlineData(1.0, 4)]
    [InlineData(0.01, 1)]
    public void Percentile_IsTheNearestRank(double share, int expectedMs) =>
        Assert.Equal(Ms(expectedMs), LatencyLog.Percentile([Ms(4), Ms(1), Ms(3), Ms(2)], share));

    [Fact]
    public void Percentile_OfNoDurations_IsZero() => Assert.Equal(TimeSpan.Zero, LatencyLog.Percentile([], 0.95));

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Percentile_OfAShareOutside0To1_Throws(double share) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LatencyLog.Percentile([Ms(1)], share));

    [Fact]
    public void Summary_ListsTheCallbacks_EveryMetric_AndEveryCount_ByNameAndNumber()
    {
        var log = new LatencyLog();
        foreach (int ms in new[] { 4, 1, 3, 2 })
        {
            log.RecordDuration(TestMetric.Decision, Ms(ms));
        }

        log.Count(TestEvent.Refused);

        AssertLines(
            """
            Latency (content-free):
              hook callback        n=0  p50 0.000 ms  p95 0.000 ms  p99 0.000 ms  max 0.000 ms
              TestMetric.Decision  n=4  p50 2.000 ms  p95 4.000 ms  p99 4.000 ms  max 4.000 ms
            Counts:
              TestEvent.Refused    1
            """,
            log.Summary(new CallbackTimingHistogram()));
    }

    [Fact]
    public void Summary_WithNothingCounted_SaysSo()
    {
        var log = new LatencyLog();

        AssertLines(
            """
            Latency (content-free):
              hook callback  n=0  p50 0.000 ms  p95 0.000 ms  p99 0.000 ms  max 0.000 ms
            Counts: none
            """,
            log.Summary(new CallbackTimingHistogram()));
    }

    /// <summary>Compares line by line: the expected text's line ends are those of the checkout (CRLF on a Windows runner).</summary>
    private static void AssertLines(string expected, string actual) =>
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}
