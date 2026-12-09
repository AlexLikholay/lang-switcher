using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.UserData.Tests.TestSupport;

/// <summary>A diagnostics sink that keeps what was counted, from any thread.</summary>
internal sealed class RecordingDiagnostics : IDiagnosticsSink
{
    private readonly ConcurrentQueue<Enum> _counted = new();

    /// <summary>What was counted, in order.</summary>
    internal Enum[] Counted => [.. _counted];

    public void Count<TEvent>(TEvent diagnostic) where TEvent : struct, Enum => _counted.Enqueue(diagnostic);

    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration) where TMetric : struct, Enum
    {
    }
}
