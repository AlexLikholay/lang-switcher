using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>Records the diagnostic events counted.</summary>
internal sealed class RecordingDiagnostics : IDiagnosticsSink
{
    public List<Enum> Counted { get; } = [];

    public void Count<TEvent>(TEvent diagnostic) where TEvent : struct, Enum => Counted.Add(diagnostic);

    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration) where TMetric : struct, Enum
    {
    }
}
