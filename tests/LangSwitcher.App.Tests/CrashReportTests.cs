using LangSwitcher.App.Diagnostics;

namespace LangSwitcher.App.Tests;

/// <summary>Crash records (ADR-0029, ticket 090): types, HRESULTs and stack traces of an exception and its inner ones, never a message.</summary>
public sealed class CrashReportTests
{
    [Fact]
    public void AnAggregate_ListsEachInnerException_WithoutMessages()
    {
        var aggregate = new AggregateException("outer SENTINEL", new ArgumentException("SENTINEL one"), new TimeoutException("SENTINEL two"));

        string[] lines = [.. CrashReport.Lines(aggregate)];

        Assert.Equal("exception System.AggregateException hresult=0x80131500", lines[0]);
        Assert.Contains("  inner System.ArgumentException hresult=0x80070057", lines);
        Assert.Contains("  inner System.TimeoutException hresult=0x80131505", lines);
        Assert.DoesNotContain(lines, line => line.Contains("SENTINEL", StringComparison.Ordinal));
    }

    [Fact]
    public void ADeepChain_IsCutAfterEightInnerExceptions()
    {
        Exception exception = new InvalidOperationException("0");
        for (int i = 1; i <= 20; i++)
        {
            exception = new InvalidOperationException(i.ToString(System.Globalization.CultureInfo.InvariantCulture), exception);
        }

        Assert.Equal(9, CrashReport.Lines(exception).Count(line => line.Contains("System.InvalidOperationException", StringComparison.Ordinal)));
    }

    [Fact]
    public void AnExceptionNeverThrown_HasNoStackTrace_ButItsType()
    {
        Assert.Equal(["exception System.FormatException hresult=0x80131537"], CrashReport.Lines(new FormatException("SENTINEL")));
    }
}
