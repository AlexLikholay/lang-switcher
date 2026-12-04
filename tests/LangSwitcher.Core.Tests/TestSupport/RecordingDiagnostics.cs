using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>Counts the diagnostics and records the durations the engine reports, from any thread (ticket 015).</summary>
internal sealed class RecordingDiagnostics : IDiagnosticsSink
{
    private readonly ConcurrentDictionary<Enum, int> _counts = new();
    private readonly ConcurrentQueue<(Enum Metric, TimeSpan Duration)> _durations = new();
    private readonly ConcurrentQueue<Enum> _events = new();

    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum
    {
        _counts.AddOrUpdate(diagnostic, 1, (_, count) => count + 1);
        _events.Enqueue(diagnostic);
    }

    /// <summary>Every event counted, in the order it was counted (ticket 032).</summary>
    internal Enum[] Events => [.. _events];

    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum => _durations.Enqueue((metric, duration));

    /// <summary>Every duration recorded, of any metric.</summary>
    internal int DurationCount => _durations.Count;

    /// <summary>How many times an event was counted.</summary>
    /// <typeparam name="TEvent">The component's enum of events.</typeparam>
    /// <param name="diagnostic">The event.</param>
    /// <returns>The count; 0 for an event never counted.</returns>
    internal int CountOf<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.GetValueOrDefault(diagnostic);

    /// <summary>Every event counted, with its count.</summary>
    internal IReadOnlyDictionary<Enum, int> Counts => _counts;

    /// <summary>The durations recorded for <paramref name="metric"/>, in order.</summary>
    internal TimeSpan[] DurationsOf<TMetric>(TMetric metric)
        where TMetric : struct, Enum => [.. _durations.Where(entry => entry.Metric.Equals(metric)).Select(entry => entry.Duration)];
}
