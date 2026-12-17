using System.Text.RegularExpressions;
using LangSwitcher.App.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.App.Tests;

/// <summary>
/// The content-free diagnostics log (ADR-0011, ADR-0029; ticket 090): counts and durations summed up by enum name, the
/// app's events, crash records without messages, rotation, and a folder that cannot be written.
/// </summary>
public sealed partial class DiagnosticsLogTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));

    private enum TestEvent
    {
        First,
        Second,
    }

    private enum TestMetric
    {
        Decision,
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Counts_AreWrittenByName_WhenFlushed_AndStartAgain()
    {
        using DiagnosticsLog log = Open();
        log.Count(TestEvent.First);
        log.Count(TestEvent.First);
        log.Count(TestEvent.Second);

        log.Flush();
        log.Flush();

        Assert.Equal(["count TestEvent.First 2", "count TestEvent.Second 1"], Bodies(log));
    }

    [Fact]
    public void Durations_AreSummedUp_WithCountPercentilesAndMaximum()
    {
        using DiagnosticsLog log = Open();
        foreach (int ms in new[] { 1, 2, 3, 4, 100 })
        {
            log.RecordDuration(TestMetric.Decision, TimeSpan.FromMilliseconds(ms));
        }

        log.Flush();

        string line = Assert.Single(Bodies(log));
        Assert.Matches(@"^duration TestMetric\.Decision n=5 p50=\d+\.\d{3}ms p95=\d+\.\d{3}ms p99=\d+\.\d{3}ms max=100\.000ms$", line);
        double p50 = double.Parse(Regex.Match(line, @"p50=([\d.]+)ms").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(p50, 3, 3 * 1.19);
    }

    [Fact]
    public void AValueOutsideTheEnum_IsCountedAsOther()
    {
        using DiagnosticsLog log = Open();

        log.Count((TestEvent)77);
        log.Count((TestEvent)(-1));
        log.Flush();

        Assert.Equal(["count TestEvent.Other 2"], Bodies(log));
    }

    [Fact]
    public void ReportsFromManyThreads_AreAllCounted()
    {
        using DiagnosticsLog log = Open();

        Parallel.For(0, 10_000, i =>
        {
            log.Count(TestEvent.First);
            log.RecordDuration(TestMetric.Decision, TimeSpan.FromTicks(i));
        });
        log.Flush();

        Assert.Contains("count TestEvent.First 10000", Bodies(log));
        Assert.Contains(Bodies(log), line => line.StartsWith("duration TestMetric.Decision n=10000 ", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryLine_StartsWithItsUtcTime()
    {
        using DiagnosticsLog log = Open();

        log.Started();

        Assert.StartsWith("2026-12-17T10:00:00.000Z start app=", Assert.Single(Lines(log)), StringComparison.Ordinal);
    }

    [Fact]
    public void TheStart_TheMilestones_ThePacksAndTheStop_AreWritten()
    {
        using DiagnosticsLog log = Open();

        log.Started();
        log.Milestone(AppMetric.ColdStart, TimeSpan.FromMilliseconds(412.34));
        log.PackRejected("uk", PackRejection.Unreadable);
        log.PackRejected("some typed text", PackRejection.BadMagic);
        log.State(EngineState.Degraded);
        log.Stopped(0);

        string[] lines = Bodies(log);
        Assert.Matches(@"^start app=\S+ os=\S+ runtime=\S+ arch=\S+$", lines[0]);
        Assert.Equal(["milestone ColdStart 412.3 ms", "pack uk Unreadable", "pack ? BadMagic", "state Degraded", "stop exit=0"], lines[1..]);
    }

    [Fact]
    public void ACrash_IsWrittenWithTypeAndStackTrace_NeverItsMessage()
    {
        using DiagnosticsLog log = Open();
        Exception exception = Thrown(() => throw new InvalidOperationException("SENTINEL мырдопкаш", new FormatException("SENTINEL inner")));

        log.Crash("crash", exception, EngineState.Active);

        string text = ReadShared(log.FilePath);
        Assert.Contains("crash app=", text, StringComparison.Ordinal);
        Assert.Contains("state=Active", text, StringComparison.Ordinal);
        Assert.Contains("exception System.InvalidOperationException hresult=0x80131509", text, StringComparison.Ordinal);
        Assert.Contains("inner System.FormatException", text, StringComparison.Ordinal);
        Assert.Contains($"at {typeof(DiagnosticsLogTests).FullName}", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SENTINEL", text, StringComparison.Ordinal);
        Assert.DoesNotContain("мырдопкаш", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFile_IsRotated_BeforeItPassesItsSize_KeepingItsFileCount()
    {
        using DiagnosticsLog log = Open(maxFileBytes: 512, fileCount: 3);

        for (int i = 0; i < 100; i++)
        {
            log.Stopped(i);
        }

        log.Flush();
        string[] files = [.. Directory.GetFiles(log.Directory).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];
        Assert.Equal(["langswitcher.1.log", "langswitcher.2.log", "langswitcher.log"], files);
        Assert.All(Directory.GetFiles(log.Directory), file => Assert.InRange(new FileInfo(file).Length, 1, 512));
        Assert.EndsWith("stop exit=99", Lines(log)[^1], StringComparison.Ordinal);
        Assert.StartsWith("2026", File.ReadAllLines(Path.Combine(log.Directory, "langswitcher.2.log"))[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Closed_TheFolderCanBeDeleted_AndOpenedAgain_ItIsCreatedAnew()
    {
        using DiagnosticsLog log = Open();
        log.Stopped(1);

        log.Close();
        Directory.Delete(log.Directory, recursive: true);
        log.Count(TestEvent.First);
        log.Open();
        log.Flush();

        Assert.Equal(["count TestEvent.First 1"], Bodies(log));
    }

    [Fact]
    public void AFolderThatCannotBeWritten_LeavesTheLogInMemory_AndNothingThrows()
    {
        string blocker = _directory.Combine("a-file");
        File.WriteAllText(blocker, "not a folder");

        using var log = new DiagnosticsLog(Path.Combine(blocker, "logs"), _time, Timeout.InfiniteTimeSpan);
        log.Count(TestEvent.First);
        log.Started();
        log.Crash("crash", Thrown(() => throw new InvalidOperationException()), state: null);
        log.Flush();

        Assert.False(log.IsWriting);
    }

    [Fact]
    public void Disposing_WritesWhatIsLeft()
    {
        DiagnosticsLog log = Open();
        log.Count(TestEvent.Second);

        log.Dispose();

        Assert.Equal(["count TestEvent.Second 1"], Bodies(log));
    }

    [Fact]
    public void TheFlushTimer_WritesWithoutBeingAsked()
    {
        using var log = new DiagnosticsLog(_directory.Combine("timed"), TimeProvider.System, TimeSpan.FromMilliseconds(50));
        log.Count(TestEvent.First);

        Assert.True(SpinWait.SpinUntil(() => File.Exists(log.FilePath) && ReadShared(log.FilePath).Contains("count TestEvent.First 1", StringComparison.Ordinal), TimeSpan.FromSeconds(10)));
    }

    private static Exception Thrown(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Nothing was thrown.");
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string[] Lines(DiagnosticsLog log) =>
        File.Exists(log.FilePath) ? ReadShared(log.FilePath).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries) : [];

    /// <summary>The lines without their times.</summary>
    private static string[] Bodies(DiagnosticsLog log) => [.. Lines(log).Select(line => line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..])];

    private DiagnosticsLog Open(long maxFileBytes = DiagnosticsLog.DefaultMaxFileBytes, int fileCount = DiagnosticsLog.DefaultFileCount) =>
        new(_directory.Combine("logs"), _time, Timeout.InfiniteTimeSpan, maxFileBytes, fileCount);
}

/// <summary>
/// The log's counters take no allocation once a type was seen (ticket 075: the hook thread's callbacks allocate nothing).
/// Allocation counts run alone (docs/TEST-STABILITY.md §1).
/// </summary>
[Collection(nameof(AllocationCollection))]
public sealed class DiagnosticsLogAllocationTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    private enum TestEvent
    {
        Seen,
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void CountsAndDurations_AllocateNothing_OnceTheirTypeWasSeen()
    {
        using var log = new DiagnosticsLog(_directory.Combine("logs"), TimeProvider.System, Timeout.InfiniteTimeSpan);
        log.Count(TestEvent.Seen);
        log.RecordDuration(AppMetric.ColdStart, TimeSpan.FromMilliseconds(1));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            log.Count(TestEvent.Seen);
            log.RecordDuration(AppMetric.ColdStart, TimeSpan.FromTicks(i));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

[CollectionDefinition(nameof(AllocationCollection), DisableParallelization = true)]
public sealed class AllocationCollection;
