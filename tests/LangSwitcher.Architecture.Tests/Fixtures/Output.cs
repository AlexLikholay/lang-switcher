using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Diagnostics.Tracing;

// Deliberate violations used only by the negative test of rule 6 (extended): output that could carry typed text out of
// Core. Core reports diagnostics only through its IDiagnosticsSink port (ticket 004, ADR-0011).
namespace LangSwitcher.Architecture.Tests.Fixtures.Output;

public static class WritesToConsole
{
    public static void Write(string typed) => Console.WriteLine(typed);
}

public static class WritesTrace
{
    public static void Write(string typed) => Trace.WriteLine(typed);
}

public static class UsesTraceSource
{
    public static void Write(string typed) => new TraceSource("fixture").TraceInformation(typed);
}

[EventSource(Name = "LangSwitcher-Fixture")]
public sealed class EmitsEvents : EventSource
{
    public void Typed(string text) => WriteEvent(1, text);
}

public static class RecordsMetrics
{
    public static void Record()
    {
        using var meter = new Meter("fixture");
        meter.CreateCounter<int>("words").Add(1);
    }
}

public static class StartsActivity
{
    public static string? Start()
    {
        using var source = new ActivitySource("fixture");
        using Activity? activity = source.StartActivity("typing");
        return activity?.DisplayName;
    }
}

/// <summary>Clean: an assertion is not output.</summary>
public static class AssertsInvariant
{
    public static void Check(int count) => Debug.Assert(count >= 0);
}
