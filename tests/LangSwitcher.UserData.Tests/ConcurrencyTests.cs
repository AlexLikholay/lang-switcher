using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Reads during writes are consistent (ticket 060): a reader sees every record added before one it sees, and a listing
/// is a snapshot of the records in the order added.
/// </summary>
public sealed class ConcurrencyTests : IDisposable
{
    private const int Count = 2000;

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private static string Word(int i) => "w" + i.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void ReadsDuringWrites_SeeEveryRecordAddedBeforeOneTheySee()
    {
        using SqliteUserStore store = SqliteUserStore.Open(_directory.Path, new RecordingDiagnostics(), TimeProvider.System);
        using var done = new CancellationTokenSource();
        List<string> failures = [];

        void ReadWords()
        {
            var random = new Random(1);
            while (!done.IsCancellationRequested)
            {
                int i = random.Next(1, Count);
                if (store.ContainsWord("en", Word(i).ToUpperInvariant()) && !store.ContainsWord("en", Word(i - 1)))
                {
                    lock (failures)
                    {
                        failures.Add($"saw {Word(i)} without {Word(i - 1)}");
                    }
                }
            }
        }

        void ListWords()
        {
            while (!done.IsCancellationRequested)
            {
                string[] listed = [.. store.Words().Select(entry => entry.Word)];
                if (!listed.SequenceEqual(Enumerable.Range(0, listed.Length).Select(Word)))
                {
                    lock (failures)
                    {
                        failures.Add($"a listing of {listed.Length} words is not the first ones in order");
                    }
                }
            }
        }

        Thread[] readers = [new(ReadWords), new(ReadWords), new(ListWords)];
        foreach (Thread reader in readers)
        {
            reader.Start();
        }

        for (int i = 0; i < Count; i++)
        {
            store.AddWord("en", Word(i), UserLexiconSource.Learned);
            store.AddException(Keys.Typing("ghbdtn" + new string('a', i % 7)), "en", "ru", ExceptionSource.Undo);
        }

        done.Cancel();
        foreach (Thread reader in readers)
        {
            reader.Join();
        }

        Assert.Empty(failures);
        Assert.Equal(Count, store.Words().Count);
        Assert.Equal(7, store.Exceptions().Count);
    }

    [Fact]
    public void WritesFromSeveralThreads_KeepOneRecordEach_InMemoryAndOnDisk()
    {
        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, new RecordingDiagnostics(), TimeProvider.System))
        {
            Parallel.For(0, 4, thread =>
            {
                for (int i = 0; i < 500; i++)
                {
                    store.AddWord("en", thread % 2 == 0 ? Word(i) : Word(i).ToUpperInvariant(), UserLexiconSource.Manual);
                }
            });

            Assert.Equal(500, store.Words().Count);
        }

        Assert.Equal([500L], Database.Query(_directory.DatabasePath, "SELECT count(*) FROM user_lexicon"));
    }
}
