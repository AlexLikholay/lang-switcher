using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// A lexicon lookup allocates nothing (ticket 041), counted on the test's thread with no other test running.
/// <para>
/// Ticket 009: <see cref="GC.GetAllocatedBytesForCurrentThread"/> also counts the unused rest of the thread's allocation
/// quantum (8 KB) when a garbage collection takes the thread's allocation context back, and a background collection is
/// counted by <see cref="GC.CollectionCount"/> only once it ends. Beside the project's parallel tests one of them started
/// a background collection during the lookups (the runtime's suspension for it, reason <c>GC_PREP</c>, on another thread):
/// 8,008 bytes "with" one lookup and no collection counted. The earlier failures (1,248–5,952 bytes, tickets 006 and 009)
/// were each one jump of less than a quantum, as this one. The test runs in <see cref="TimingCollection"/>, where nothing
/// else in the process allocates while it counts.
/// </para>
/// </summary>
[Collection(TimingCollection.Name)]
public sealed class LexiconAllocationTests
{
    [Fact]
    public void ALookup_AllocatesNothing()
    {
        // The recorder tells what the runtime did meanwhile, on every thread; the bytes are read after each lookup, so a
        // failure names the lookup they came with (ticket 009).
        using var runtimeEvents = new RuntimeEventRecorder();
        ILexicon lexicon = LexiconSection.Read(LexiconBuilder.Build([("hello", 9), ("п'ять", 3), ("привет", 5)]));
        string[] words = ["hello", "Hello", "ПРИВЕТ", "пʼять", "nothing"];
        foreach (string word in words)
        {
            lexicon.TryGetFrequency(word, out _);
        }

        runtimeEvents.WaitUntilRecording();
        const int Lookups = 1000;
        Span<long> allocatedAfter = stackalloc long[Lookups];
        int[] collectionsBefore = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
        RuntimeEventRecorder.Mark("start");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Lookups; i++)
        {
            lexicon.TryGetFrequency(words[i % words.Length], out _);
            allocatedAfter[i] = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        long allocated = allocatedAfter[^1];
        RuntimeEventRecorder.Mark("end");
        if (allocated != 0)
        {
            int[] collectionsDuring = [GC.CollectionCount(0) - collectionsBefore[0], GC.CollectionCount(1) - collectionsBefore[1], GC.CollectionCount(2) - collectionsBefore[2]];
            long[] counted = allocatedAfter.ToArray();
            IEnumerable<string> steps = Enumerable.Range(0, Lookups)
                .Where(i => counted[i] != (i == 0 ? 0 : counted[i - 1]))
                .Select(i => $"{counted[i] - (i == 0 ? 0 : counted[i - 1])} bytes with lookup {i} (word {i % words.Length})");
            string runtimeWork = string.Join("; ", runtimeEvents.EventsBetween("start", "end"));
            Assert.Fail(
                $"{allocated} bytes allocated during the lookups: {string.Join(", ", steps)}; collections during them (gen 0, 1, 2): "
                + $"{string.Join(", ", collectionsDuring)}; runtime events meanwhile: {(runtimeWork.Length == 0 ? "none" : runtimeWork)}.");
        }
    }
}
