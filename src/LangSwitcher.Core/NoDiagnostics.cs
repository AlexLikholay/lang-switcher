using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>A diagnostics sink that drops everything: the engine's when its host gives it none (ticket 015).</summary>
internal sealed class NoDiagnostics : IDiagnosticsSink
{
    private NoDiagnostics()
    {
    }

    /// <summary>The sink.</summary>
    internal static NoDiagnostics Instance { get; } = new();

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
