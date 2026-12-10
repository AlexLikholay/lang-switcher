using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Counts the diagnostics and records the durations it is given, from any thread.</summary>
internal sealed class RecordingDiagnosticsSink : IDiagnosticsSink
{
    private readonly ConcurrentDictionary<Enum, int> _counts = new();
    private readonly ConcurrentQueue<(Enum Metric, TimeSpan Duration)> _durations = new();

    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.AddOrUpdate(diagnostic, 1, (_, count) => count + 1);

    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum => _durations.Enqueue((metric, duration));

    /// <summary>How often <paramref name="diagnostic"/> was counted.</summary>
    internal int CountOf<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.GetValueOrDefault(diagnostic);

    /// <summary>Every event counted, once each.</summary>
    internal Enum[] CountedEvents => [.. _counts.Keys];

    /// <summary>Every metric a duration was recorded for, once for each duration.</summary>
    internal Enum[] RecordedMetrics => [.. _durations.Select(entry => entry.Metric)];

    /// <summary>The durations recorded for <paramref name="metric"/>, in order.</summary>
    internal TimeSpan[] DurationsOf<TMetric>(TMetric metric)
        where TMetric : struct, Enum => [.. _durations.Where(entry => entry.Metric.Equals(metric)).Select(entry => entry.Duration)];
}
