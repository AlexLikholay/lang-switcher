using System.Runtime;

namespace EvalHarness.Tests;

/// <summary>
/// The timing without a background collection (ticket 111). Another test's allocations could start a collection in it, so
/// the class runs in a collection without parallelization, after the project's other tests. No wall clock.
/// </summary>
[Collection(CollectorCollection.Name)]
public sealed class QuietTimingTests
{
    /// <summary>Enough objects that a background collection is still marking them when the next statement runs.</summary>
    private readonly object[] _heap = [.. Enumerable.Range(0, 1_000_000).Select(n => new object[] { n })];

    [Fact]
    public void ACollectionRunningBefore_HasEndedWhenTheTimingStarts()
    {
        StartBackgroundCollection();

        bool met = QuietTiming.MetBackgroundCollection(static () => { });

        Assert.False(met, $"The background collection started before the timing ended in or after it; {Collector()}.");
        GC.KeepAlive(_heap);
    }

    [Fact]
    public void ACollectionStartedInTheTiming_IsTold_ThoughItEndsAfterIt()
    {
        bool met = QuietTiming.MetBackgroundCollection(StartBackgroundCollection);

        Assert.True(met, $"The background collection started in the timing was not told; {Collector()}.");
        GC.KeepAlive(_heap);
    }

    private static void StartBackgroundCollection() => GC.Collect(2, GCCollectionMode.Forced, blocking: false);

    private static string Collector() =>
        $"latency mode {GCSettings.LatencyMode}, server {GCSettings.IsServerGC}, last background collection {GC.GetGCMemoryInfo(GCKind.Background).Index}, "
        + $"last full blocking {GC.GetGCMemoryInfo(GCKind.FullBlocking).Index}, generation 2 count {GC.CollectionCount(2)}";
}

/// <summary>Tests that watch the process's garbage collector (ticket 111): nothing else of the project allocates beside them.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CollectorCollection
{
    public const string Name = "Collector";
}
