using EvalHarness.Tests.Support;

namespace EvalHarness.Tests;

/// <summary>The stats report of a corpus (ticket 051).</summary>
public sealed class CorpusStatsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("eval-stats-").FullName;

    [Fact]
    public void Compute_CountsDocumentsWordsAndCleanWords_ByLanguageFileAndSplit()
    {
        // a: gate, b: calibration (CorpusTests). "naïve" cannot be typed on any installed layout; "zoom" in a Russian
        // document is typed on US after a switch, so it is a clean word.
        Write("en/wiki.txt", "a\nb\nb naïve\n");
        Write("ru/chat.txt", "привет zoom\n");

        IReadOnlyList<CorpusStatsRow> rows = CorpusStats.Compute(_directory, Fixture.Setup().Installed);

        Assert.Equal(
            [
                new CorpusStatsRow("en", "wiki.txt", CorpusSplit.Calibration, 1, 1, 1),
                new CorpusStatsRow("en", "wiki.txt", CorpusSplit.Gate, 2, 3, 2),
                new CorpusStatsRow("ru", "chat.txt", Corpus.SplitOf("привет zoom"), 1, 2, 2),
            ],
            rows);
    }

    [Fact]
    public void Markdown_TotalsEachLanguage_AndSaysWhetherItHasEnoughCleanWords()
    {
        string markdown = CorpusStats.Markdown(
        [
            new CorpusStatsRow("en", "a.txt", CorpusSplit.Calibration, 10, 160_000, 150_000),
            new CorpusStatsRow("en", "a.txt", CorpusSplit.Gate, 10, 160_000, 150_000),
            new CorpusStatsRow("uk", "a.txt", CorpusSplit.Gate, 1, 300_000, 299_999),
        ]);

        Assert.Contains("| en | a.txt | 10 | 160,000 | 150,000 | 10 | 160,000 | 150,000 | 300,000 |", markdown, StringComparison.Ordinal);
        Assert.Contains("| en | **total** | 10 | 160,000 | 150,000 | 10 | 160,000 | 150,000 | **300,000** |", markdown, StringComparison.Ordinal);
        Assert.Contains("| en | 300,000 | yes | yes |", markdown, StringComparison.Ordinal);
        Assert.Contains("| uk | 299,999 | no | no |", markdown, StringComparison.Ordinal);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private void Write(string path, string text)
    {
        string file = Path.Combine(_directory, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
