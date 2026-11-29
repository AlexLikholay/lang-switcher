namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>The content-free histogram of hook callback durations (ticket 011): 1 µs buckets up to 1 ms.</summary>
public sealed class CallbackTimingHistogramTests
{
    [Fact]
    public void AnEmptyHistogramReportsZero()
    {
        var timings = new CallbackTimingHistogram();

        Assert.Equal((0L, TimeSpan.Zero, TimeSpan.Zero), (timings.Count, timings.Max, timings.Percentile(0.99)));
    }

    [Fact]
    public void Record_CountsAndKeepsTheLongest()
    {
        var timings = new CallbackTimingHistogram();

        timings.Record(Microseconds(12.3));
        timings.Record(Microseconds(250));
        timings.Record(Microseconds(4));

        Assert.Equal((3L, Microseconds(250)), (timings.Count, timings.Max));
    }

    [Fact]
    public void Percentile_IsTheUpperBoundOfTheBucketThatReachesThatShare()
    {
        var timings = new CallbackTimingHistogram();
        for (int i = 0; i < 99; i++)
        {
            timings.Record(Microseconds(10.4));
        }

        timings.Record(Microseconds(900));

        Assert.Equal(
            (Microseconds(11), Microseconds(11), Microseconds(901)),
            (timings.Percentile(0.5), timings.Percentile(0.99), timings.Percentile(1.0)));
    }

    [Fact]
    public void Percentile_IsTheLongestOnceItFallsBeyondTheLastBucket()
    {
        var timings = new CallbackTimingHistogram();
        timings.Record(Microseconds(5));
        timings.Record(TimeSpan.FromMilliseconds(2));
        timings.Record(TimeSpan.FromMilliseconds(3));

        Assert.Equal((Microseconds(6), TimeSpan.FromMilliseconds(3)), (timings.Percentile(0.3), timings.Percentile(0.5)));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void Percentile_RejectsAShareOutsideZeroToOne(double share) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CallbackTimingHistogram().Percentile(share));

    private static TimeSpan Microseconds(double value) => TimeSpan.FromTicks((long)(value * TimeSpan.TicksPerMicrosecond));
}
