using System.Collections.Concurrent;
using System.Globalization;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 replaces it with the diagnostics log): the tracer host's content-free latency
/// log. It keeps the durations and counts every component reports, by enum value, in memory, and sums them up as text
/// made of enum names and numbers only (ADR-0011). Reports may come from any thread.
/// </summary>
internal sealed class LatencyLog : IDiagnosticsSink
{
    private const string HookCallback = "hook callback";

    private readonly ConcurrentDictionary<Enum, ConcurrentQueue<TimeSpan>> _durations = new();
    private readonly ConcurrentDictionary<Enum, int> _counts = new();

    /// <inheritdoc/>
    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.AddOrUpdate(diagnostic, 1, static (_, count) => count + 1);

    /// <inheritdoc/>
    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum => _durations.GetOrAdd(metric, static _ => new ConcurrentQueue<TimeSpan>()).Enqueue(duration);

    /// <summary>The durations recorded for a metric, in the order they came.</summary>
    internal IReadOnlyList<TimeSpan> DurationsOf<TMetric>(TMetric metric)
        where TMetric : struct, Enum => _durations.TryGetValue(metric, out ConcurrentQueue<TimeSpan>? durations) ? [.. durations] : [];

    /// <summary>How often an event was counted.</summary>
    internal int CountOf<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.GetValueOrDefault(diagnostic);

    /// <summary>The nearest-rank percentile of durations: the smallest one that <paramref name="share"/> of them do not exceed.</summary>
    /// <param name="durations">The durations, in any order.</param>
    /// <param name="share">Greater than 0 and at most 1 (0.95 for p95).</param>
    /// <returns>The percentile; zero without durations.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="share"/> is not greater than 0 and at most 1.</exception>
    internal static TimeSpan Percentile(IReadOnlyList<TimeSpan> durations, double share)
    {
        if (!(share > 0 && share <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(share), share, "A share is greater than 0 and at most 1.");
        }

        if (durations.Count == 0)
        {
            return TimeSpan.Zero;
        }

        TimeSpan[] sorted = [.. durations.Order()];

        // The small tolerance keeps 0.95 × 20 from rounding up to rank 20.
        int rank = Math.Max(1, (int)Math.Ceiling((share * sorted.Length) - 1e-9));
        return sorted[rank - 1];
    }

    /// <summary>
    /// The summary: the hook callbacks (upper bounds of 1 µs buckets, ticket 011), then every metric with its count,
    /// p50, p95, p99 and maximum, and every count, each by name, in name order.
    /// </summary>
    /// <param name="callbacks">The keyboard hook's callback durations.</param>
    internal string Summary(CallbackTimingHistogram callbacks)
    {
        (string Name, TimeSpan[] Durations)[] metrics =
        [
            .. _durations
                .Select(metric => (NameOf(metric.Key), metric.Value.ToArray()))
                .OrderBy(metric => metric.Item1, StringComparer.Ordinal),
        ];
        (string Name, int Count)[] counts =
            [.. _counts.Select(count => (NameOf(count.Key), count.Value)).OrderBy(count => count.Item1, StringComparer.Ordinal)];
        int width = metrics.Select(metric => metric.Name.Length).Concat(counts.Select(count => count.Name.Length)).Append(HookCallback.Length).Max();

        List<string> lines =
        [
            "Latency (content-free):",
            Line(width, HookCallback, callbacks.Count, callbacks.Percentile(0.5), callbacks.Percentile(0.95), callbacks.Percentile(0.99), callbacks.Max),
            .. metrics.Select(metric => Line(
                width,
                metric.Name,
                metric.Durations.Length,
                Percentile(metric.Durations, 0.5),
                Percentile(metric.Durations, 0.95),
                Percentile(metric.Durations, 0.99),
                metric.Durations.Max())),
        ];
        if (counts.Length == 0)
        {
            lines.Add("Counts: none");
        }
        else
        {
            lines.Add("Counts:");
            lines.AddRange(counts.Select(count => string.Create(CultureInfo.InvariantCulture, $"  {count.Name.PadRight(width)}  {count.Count}")));
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>The name of a component's enum value, e.g. <c>EngineMetric.Decision</c>: code, never content.</summary>
    private static string NameOf(Enum value) => $"{value.GetType().Name}.{value}";

    private static string Line(int width, string name, long count, TimeSpan p50, TimeSpan p95, TimeSpan p99, TimeSpan max) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"  {name.PadRight(width)}  n={count}  p50 {p50.TotalMilliseconds:0.000} ms  p95 {p95.TotalMilliseconds:0.000} ms  p99 {p99.TotalMilliseconds:0.000} ms  max {max.TotalMilliseconds:0.000} ms");
}
