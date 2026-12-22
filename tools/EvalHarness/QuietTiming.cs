namespace EvalHarness;

/// <summary>
/// A timing that no background collection of the harness meets (ticket 111): the measurements before it leave a collection
/// running or due, whose pause of 0.2-0.9 ms would be measured as the time of one word.
/// </summary>
internal static class QuietTiming
{
    /// <summary>
    /// Runs <paramref name="timing"/> right after a full blocking collection, and tells whether a background collection ran
    /// or started in it nevertheless. What the timing keeps is allocated before the call.
    /// </summary>
    internal static bool MetBackgroundCollection(Action timing)
    {
        // Waits for a background collection that runs already, then collects everything, so that none is due.
        GC.Collect();
        long before = LastBackgroundCollection();
        timing();

        // A background collection is told only once it has ended; a full blocking one waits for it.
        GC.Collect();
        return LastBackgroundCollection() != before;
    }

    private static long LastBackgroundCollection() => GC.GetGCMemoryInfo(GCKind.Background).Index;
}
