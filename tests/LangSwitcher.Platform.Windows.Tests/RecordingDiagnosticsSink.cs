using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Counts the diagnostics it is given, from any thread.</summary>
internal sealed class RecordingDiagnosticsSink : IDiagnosticsSink
{
    private readonly ConcurrentDictionary<Enum, int> _counts = new();

    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.AddOrUpdate(diagnostic, 1, (_, count) => count + 1);

    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum
    {
    }

    /// <summary>How often <paramref name="diagnostic"/> was counted.</summary>
    internal int CountOf<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum => _counts.GetValueOrDefault(diagnostic);
}
