namespace LangSwitcher.Platform.Windows;

/// <summary>
/// How long the hook callbacks took (ticket 011): content-free counts of durations in 1 µs buckets up to 1 ms, one more
/// bucket beyond, and the longest. Recorded by the hook thread without locks; read from any thread (the tests, the
/// tracer host's latency log of ticket 015, the diagnostics of ticket 075 later).
/// </summary>
public sealed class CallbackTimingHistogram
{
    private const int MicrosecondBuckets = 1_000;

    /// <summary>One bucket per microsecond below 1 ms; the last one holds everything from 1 ms on.</summary>
    private readonly long[] _buckets = new long[MicrosecondBuckets + 1];

    private long _count;
    private long _maxTicks;

    /// <summary>How many callbacks were recorded.</summary>
    public long Count => Volatile.Read(ref _count);

    /// <summary>The longest callback.</summary>
    public TimeSpan Max => TimeSpan.FromTicks(Volatile.Read(ref _maxTicks));

    /// <summary>Records one callback. Called by one thread, the hook thread.</summary>
    internal void Record(TimeSpan duration)
    {
        long ticks = Math.Max(duration.Ticks, 0);
        _ = Interlocked.Increment(ref _buckets[Math.Min(ticks / TimeSpan.TicksPerMicrosecond, MicrosecondBuckets)]);
        _ = Interlocked.Increment(ref _count);

        // One writer: no other write can come between the comparison and the store.
        if (ticks > _maxTicks)
        {
            Volatile.Write(ref _maxTicks, ticks);
        }
    }

    /// <summary>
    /// An upper bound on the duration that <paramref name="share"/> of the callbacks did not exceed: the upper end of
    /// the bucket that reaches that share, at most 1 µs above the true value, or <see cref="Max"/> beyond 1 ms.
    /// </summary>
    /// <param name="share">The share of callbacks, greater than 0 and at most 1 (0.99 for p99).</param>
    /// <returns>The bound; zero when nothing was recorded.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="share"/> is not greater than 0 and at most 1.</exception>
    public TimeSpan Percentile(double share)
    {
        if (!(share > 0 && share <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(share), share, "A share of callbacks is greater than 0 and at most 1.");
        }

        long[] counts = new long[_buckets.Length];
        for (int bucket = 0; bucket < counts.Length; bucket++)
        {
            counts[bucket] = Volatile.Read(ref _buckets[bucket]);
        }

        long total = counts.Sum();
        if (total == 0)
        {
            return TimeSpan.Zero;
        }

        // The rank of the callback at that share; the small tolerance keeps 0.99 × 10,000 from rounding up to 9,901.
        long rank = Math.Max(1, (long)Math.Ceiling((share * total) - 1e-9));
        long seen = 0;
        for (int bucket = 0; bucket < MicrosecondBuckets; bucket++)
        {
            seen += counts[bucket];
            if (seen >= rank)
            {
                return TimeSpan.FromTicks((bucket + 1) * TimeSpan.TicksPerMicrosecond);
            }
        }

        return Max;
    }
}
