using System.Diagnostics;
using System.Globalization;
using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Reads and writes never block the engine (ADR-0027, ticket 060; typo exceptions, ticket 086): with the background writer delayed by 1 s, the
/// engine-side calls return within 1 ms and see what was added: the slowest of 100 rounds, the median of 5 attempts,
/// measured with no other test of the project running (ticket 008).
/// </summary>
[Collection(TimingCollection.Name)]
public sealed class NonBlockingTests(ITestOutputHelper output) : IDisposable
{
    private const int Attempts = 5;
    private const int Rounds = 100;

    /// <summary>
    /// The pause before each attempt after the first (ticket 008). An attempt takes about 0.5 ms, so five back to back
    /// took about 5 ms, and one window of load beside the test (a preemption on a busy runner lasts a few milliseconds)
    /// could hit three of them: on <c>ubuntu-latest</c> the attempts' slowest rounds were 1.087, 1.498, 0.047, 0.007 and
    /// 3.058 ms. Apart, each attempt meets its own moment, as the median of attempts assumes.
    /// </summary>
    private static readonly TimeSpan _betweenAttempts = TimeSpan.FromMilliseconds(50);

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
        store.AddTypoException("en", "warmupp", TypoExceptionSource.Ignored);
        _ = store.HasTypoException("en", "warmupp");
        Assert.True(writerDelayed.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        // A real wait on the writer costs every round 1 s; a preemption by the OS scheduler (about 4 ms, seen on a loaded
        // CI runner) hits one round of one attempt. So the slowest round of each attempt is measured, and the median of
        // the attempts must stay within the budget (as the timing tests of LanguagePacks do, ticket 005); the attempts are
        // apart, so that one preemption cannot hit several (ticket 008).
        TimeSpan[] slowestOfEachAttempt = new TimeSpan[Attempts];
        AttemptLoad[] loads = new AttemptLoad[Attempts];
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(_betweenAttempts);
            }

            var load = AttemptLoad.Start();
            int slowestRound = 0;
            int roundsOverBudget = 0;
            for (int i = 0; i < Rounds; i++)
            {
                string word = $"word{attempt}-{i}";
                var keys = Keys.Typing("ghbdtn" + new string('a', i % 5));
                long started = Stopwatch.GetTimestamp();
                store.AddWord("en", word, UserLexiconSource.Learned);
                store.AddException(keys, "en", "uk", ExceptionSource.Undo);
                store.AddTypoException("en", "Typo" + word, TypoExceptionSource.Ignored);
                bool found = store.ContainsWord("en", word) && store.HasException(keys, "en", "uk") && !store.ContainsWord("ru", word)
                    && store.HasTypoException("en", "typo" + word) && !store.HasTypoException("ru", "typo" + word);
                TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

                Assert.True(found);
                roundsOverBudget += elapsed >= _budget ? 1 : 0;
                if (elapsed > slowestOfEachAttempt[attempt])
                {
                    slowestOfEachAttempt[attempt] = elapsed;
                    slowestRound = i;
                }
            }

            loads[attempt] = load.End(slowestRound, roundsOverBudget);
        }

        TimeSpan median = slowestOfEachAttempt.Order().ElementAt(Attempts / 2);
        string measured = $"The median of the slowest rounds took {median.TotalMilliseconds:F3} ms (attempts: {string.Join(", ", slowestOfEachAttempt.Select(t => t.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture)))} ms). "
            + $"Per attempt: {string.Join("; ", loads.Select(load => load.ToString()))}.";
        output.WriteLine(measured);
        Assert.True(median < _budget, measured);
        Assert.Empty(Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon WHERE word LIKE 'word%'"));
        Assert.Empty(Database.Query(_directory.DatabasePath, "SELECT word FROM typo_exceptions WHERE word LIKE 'typoword%'"));
    }

    /// <summary>
    /// What else happened in the process while an attempt ran (ticket 008), content-free: the collections and the GC's
    /// pause time, which stop this thread too, the attempt's own time, which round was the slowest and how many rounds
    /// went over the budget.
    /// </summary>
    private readonly record struct AttemptLoad(long StartedAt, int[] Collections, TimeSpan Paused, TimeSpan Took, int SlowestRound, int RoundsOverBudget)
    {
        internal static AttemptLoad Start() =>
            new(Stopwatch.GetTimestamp(), [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)], GC.GetTotalPauseDuration(), default, 0, 0);

        internal AttemptLoad End(int slowestRound, int roundsOverBudget) => this with
        {
            Collections = [GC.CollectionCount(0) - Collections[0], GC.CollectionCount(1) - Collections[1], GC.CollectionCount(2) - Collections[2]],
            Paused = GC.GetTotalPauseDuration() - Paused,
            Took = Stopwatch.GetElapsedTime(StartedAt),
            SlowestRound = slowestRound,
            RoundsOverBudget = roundsOverBudget,
        };

        public override string ToString() => string.Create(
            CultureInfo.InvariantCulture,
            $"{Took.TotalMilliseconds:F3} ms, slowest round {SlowestRound}, {RoundsOverBudget} over the budget, collections gen0/1/2 {Collections[0]}/{Collections[1]}/{Collections[2]}, GC paused {Paused.TotalMilliseconds:F3} ms");
    }
}
