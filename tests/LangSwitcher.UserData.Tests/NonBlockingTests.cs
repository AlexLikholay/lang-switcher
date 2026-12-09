using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Reads and writes never block the engine (ADR-0027, ticket 060): with the background writer delayed by 1 s, the
/// engine-side calls return within 1 ms and see what was added.
/// </summary>
public sealed class NonBlockingTests : IDisposable
{
    private static readonly TimeSpan _budget = TimeSpan.FromMilliseconds(1);

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void WithTheWriterDelayedBy1Second_EngineSideCallsReturnWithin1Millisecond()
    {
        using var writerDelayed = new ManualResetEventSlim();
        using SqliteUserStore store = SqliteUserStore.Open(_directory.Path, new RecordingDiagnostics(), TimeProvider.System, beforeEachWrite: () =>
        {
            writerDelayed.Set();
            Thread.Sleep(TimeSpan.FromSeconds(1));
        });

        // Warm-up: every call once, so that the measurement holds no first-call cost; it also starts the writer's delay.
        store.AddWord("en", "warmup", UserLexiconSource.Manual);
        store.AddException(Keys.Typing("warmup"), "en", "ru", ExceptionSource.Undo);
        _ = store.ContainsWord("en", "warmup");
        _ = store.HasException(Keys.Typing("warmup"), "en", "ru");
        Assert.True(writerDelayed.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        TimeSpan slowest = TimeSpan.Zero;
        for (int i = 0; i < 100; i++)
        {
            string word = "word" + i;
            var keys = Keys.Typing("ghbdtn" + new string('a', i % 5));
            long started = Stopwatch.GetTimestamp();
            store.AddWord("en", word, UserLexiconSource.Learned);
            store.AddException(keys, "en", "uk", ExceptionSource.Undo);
            bool found = store.ContainsWord("en", word) && store.HasException(keys, "en", "uk") && !store.ContainsWord("ru", word);
            TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

            Assert.True(found);
            slowest = elapsed > slowest ? elapsed : slowest;
        }

        Assert.True(slowest < _budget, $"The slowest round of engine-side calls took {slowest.TotalMilliseconds:F3} ms.");
        Assert.Empty(Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon WHERE word LIKE 'word%'"));
    }
}
