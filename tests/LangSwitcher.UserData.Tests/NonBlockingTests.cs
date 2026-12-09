using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Reads and writes never block the engine (ADR-0027, ticket 060): with the background writer delayed by 1 s, the
/// engine-side calls return within 1 ms and see what was added: the slowest of 100 rounds, the median of 5 attempts.
/// </summary>
public sealed class NonBlockingTests : IDisposable
{
    private const int Attempts = 5;
    private const int Rounds = 100;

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

        // A real wait on the writer costs every round 1 s; a preemption by the OS scheduler (about 4 ms, seen on a loaded
        // CI runner) hits one round of one attempt. So the slowest round of each attempt is measured, and the median of
        // the attempts must stay within the budget (as the timing tests of LanguagePacks do, ticket 005).
        TimeSpan[] slowestOfEachAttempt = new TimeSpan[Attempts];
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            for (int i = 0; i < Rounds; i++)
            {
                string word = $"word{attempt}-{i}";
                var keys = Keys.Typing("ghbdtn" + new string('a', i % 5));
                long started = Stopwatch.GetTimestamp();
                store.AddWord("en", word, UserLexiconSource.Learned);
                store.AddException(keys, "en", "uk", ExceptionSource.Undo);
                bool found = store.ContainsWord("en", word) && store.HasException(keys, "en", "uk") && !store.ContainsWord("ru", word);
                TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

                Assert.True(found);
                slowestOfEachAttempt[attempt] = elapsed > slowestOfEachAttempt[attempt] ? elapsed : slowestOfEachAttempt[attempt];
            }
        }

        TimeSpan median = slowestOfEachAttempt.Order().ElementAt(Attempts / 2);
        Assert.True(median < _budget,
            $"The median of the slowest rounds took {median.TotalMilliseconds:F3} ms (attempts: {string.Join(", ", slowestOfEachAttempt.Select(t => t.TotalMilliseconds.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)))} ms).");
        Assert.Empty(Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon WHERE word LIKE 'word%'"));
    }
}
