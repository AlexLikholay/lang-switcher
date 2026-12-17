using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App;

/// <summary>A diagnostics sink that drops everything: the warm-up's, whose decisions are not the user's.</summary>
internal sealed class NullDiagnostics : IDiagnosticsSink
{
    private NullDiagnostics()
    {
    }

    /// <summary>The sink.</summary>
    internal static NullDiagnostics Instance { get; } = new();

    /// <inheritdoc/>
    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum
    {
    }

    /// <inheritdoc/>
    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum
    {
    }
}

/// <summary>A diagnostics sink that reports to two: the log, and a test's recording sink.</summary>
/// <param name="first">The first sink.</param>
/// <param name="second">The second sink.</param>
internal sealed class TeeDiagnostics(IDiagnosticsSink first, IDiagnosticsSink second) : IDiagnosticsSink
{
    /// <inheritdoc/>
    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum
    {
        first.Count(diagnostic);
        second.Count(diagnostic);
    }

    /// <inheritdoc/>
    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum
    {
        first.RecordDuration(metric, duration);
        second.RecordDuration(metric, duration);
    }
}
