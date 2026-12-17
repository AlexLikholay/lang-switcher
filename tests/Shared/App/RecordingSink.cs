using System.Collections.Concurrent;
using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// A diagnostics sink that keeps every count and duration in memory, by enum value, from any thread (tickets 015, 090):
/// what the composed app's tests read beside its log. Content-free by construction, as the port is.
/// </summary>
internal sealed class RecordingSink : IDiagnosticsSink
{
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

    /// <summary>How often an event of an enum this assembly cannot see was counted, by its name (<c>ProfileDiagnostic.InvalidUserProfiles</c>).</summary>
    internal int CountOf(string name) =>
        _counts.Where(count => $"{count.Key.GetType().Name}.{count.Key}" == name).Sum(count => count.Value);

    /// <summary>The nearest-rank percentile of durations: the smallest one that <paramref name="share"/> of them do not exceed.</summary>
    internal static TimeSpan Percentile(IReadOnlyList<TimeSpan> durations, double share)
    {
        if (durations.Count == 0)
        {
            return TimeSpan.Zero;
        }

        TimeSpan[] sorted = [.. durations.Order()];
        int rank = Math.Max(1, (int)Math.Ceiling((share * sorted.Length) - 1e-9));
        return sorted[rank - 1];
    }

    /// <summary>Every metric with its count, p50, p95 and maximum, and every count, by name and number only.</summary>
    internal string Summary()
    {
        IEnumerable<string> metrics = _durations
            .Select(metric => (Name: $"{metric.Key.GetType().Name}.{metric.Key}", Durations: metric.Value.ToArray()))
            .OrderBy(metric => metric.Name, StringComparer.Ordinal)
            .Select(metric => string.Create(
                CultureInfo.InvariantCulture,
                $"  {metric.Name} n={metric.Durations.Length} p50 {Percentile(metric.Durations, 0.5).TotalMilliseconds:0.000} ms p95 {Percentile(metric.Durations, 0.95).TotalMilliseconds:0.000} ms max {metric.Durations.Max().TotalMilliseconds:0.000} ms"));
        IEnumerable<string> counts = _counts
            .Select(count => $"  {count.Key.GetType().Name}.{count.Key} {count.Value}")
            .Order(StringComparer.Ordinal);
        return string.Join(Environment.NewLine, ["Diagnostics (content-free):", .. metrics, "Counts:", .. counts]);
    }
}
