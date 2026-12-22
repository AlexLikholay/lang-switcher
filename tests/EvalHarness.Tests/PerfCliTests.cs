using EvalHarness.Tests.Support;

namespace EvalHarness.Tests;

/// <summary>
/// <c>eval perf</c> and <c>eval perf-check</c> end to end (ticket 053), on small packs of the fixture's words in the real
/// pack format; and the slice of the gate split a perf run types.
/// </summary>
public sealed class PerfCliTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("eval-perf-").FullName;

    public PerfCliTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "packs"));
        FixturePacks.Write(Path.Combine(_directory, "packs"));

        // Enough documents that each language has some in the gate split.
        string[] texts = ["hello world it", "привет как мир это", "привіт світ він"];
        string[] languages = ["en", "ru", "uk"];
        for (int i = 0; i < languages.Length; i++)
        {
            string file = Path.Combine(_directory, "corpus", languages[i], "a.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllLines(file, Enumerable.Range(0, 40).Select(n => $"{texts[i]} {texts[i]} {n}"));
        }
    }

    [Fact]
    public void Perf_WritesEveryMetric_ForTheRunnerClassAndRoundsGiven()
    {
        (int code, string output, string error) = Perf("out", "--runs", "3", "--words", "30");

        Assert.True(code == 0, error);
        Assert.Contains("perf.json", output, StringComparison.Ordinal);
        PerfResult result = PerfJson.Parse(File.ReadAllText(Path.Combine(_directory, "out", "perf.json")));
        Assert.Equal(("test-runner", 3, 30), (result.RunnerClass, result.Runs, result.WordsPerLanguage));
        Assert.Equal(["en", "ru", "uk"], result.Packs.Select(pack => pack.Language));
        Assert.Equal(PerfMeasurement.MetricNames(["en", "ru", "uk"]), result.Metrics.Select(metric => metric.Name));
        Assert.All(result.Metrics, metric => Assert.True(metric.Min <= metric.Median && metric.Median <= metric.Max && metric.Min > 0, metric.ToString()));
        string markdown = File.ReadAllText(Path.Combine(_directory, "out", "perf.md"));
        Assert.Contains("decision.p99", markdown, StringComparison.Ordinal);

        // Ticket 111: 3 rounds of 3 languages. How many is not asserted: the other tests' allocations start collections too.
        Assert.Matches(@"A background collection ran in \d of 9 typo-candidate timings\.", markdown);
    }

    [Fact]
    public void PerfCheck_OfARunAgainstItself_Passes_AndWritesTheMarkdown()
    {
        string baseline = WriteResult("baseline.json", 1.0);

        (int code, string output, _) = Check(baseline, baseline, "--out", Path.Combine(_directory, "check.md"));

        Assert.Equal(0, code);
        Assert.Contains("Passed", output, StringComparison.Ordinal);
        Assert.Contains("| decision.p99 |", File.ReadAllText(Path.Combine(_directory, "check.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void PerfCheck_OfAThirtyPercentSlowerRun_Exits3()
    {
        (int code, string output, _) = Check(WriteResult("baseline.json", 1.0), WriteResult("current.json", 1.3));

        Assert.Equal(3, code);
        Assert.Contains("Failed", output, StringComparison.Ordinal);
    }

    [Fact]
    public void PerfCheck_OfAnotherRunnerClass_OrAMissingFile_Exits1()
    {
        string baseline = WriteResult("baseline.json", 1.0);
        string other = Path.Combine(_directory, "other.json");
        File.WriteAllText(other, PerfJson.Write(PerfJson.Parse(File.ReadAllText(baseline)) with { RunnerClass = "other" }));

        Assert.Equal(1, Check(baseline, other).Code);
        Assert.Equal(1, Check(baseline, Path.Combine(_directory, "missing.json")).Code);
    }

    [Fact]
    public void PerfCheck_ComparesPairs_GivenAsCommaSeparatedLists()
    {
        string references = string.Join(',', WriteResult("r1.json", 1.0), WriteResult("r2.json", 0.8), WriteResult("r3.json", 1.0));
        string fine = string.Join(',', WriteResult("h1.json", 1.05), WriteResult("h2.json", 0.84), WriteResult("h3.json", 1.05));
        string slow = string.Join(',', WriteResult("s1.json", 1.3), WriteResult("s2.json", 1.04), WriteResult("s3.json", 1.3));

        (int passed, string output, _) = Check(references, fine);
        Assert.Equal(0, passed);
        Assert.Contains("3 pairs", output, StringComparison.Ordinal);
        Assert.Equal(3, Check(references, slow).Code);
        Assert.Equal(1, Check(references, string.Join(',', WriteResult("only.json", 1.0))).Code);
    }

    [Theory]
    [InlineData("perf", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--out", "o")]
    [InlineData("perf", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--runner-class", "r", "--out", "o", "--runs", "0")]
    [InlineData("perf", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--runner-class", "r", "--out", "o", "--words", "x")]
    [InlineData("perf-check", "--baseline", "b")]
    public void AUsageError_Exits2(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, Cli.Run(args, output, error));
        Assert.Contains(Cli.Usage, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheSlice_TakesEveryKthDocumentOfEachLanguage_SoThatItHasAboutTheWordsAsked()
    {
        CorpusDocument[] documents =
        [
            .. Enumerable.Range(0, 10).Select(n => new CorpusDocument("en", $"a b {n}")),
            .. Enumerable.Range(0, 4).Select(n => new CorpusDocument("ru", $"а б {n}")),
        ];

        IReadOnlyList<CorpusDocument> slice = PerfMeasurement.Slice(documents, wordsPerLanguage: 6);

        // en: 30 words, every 5th document; ru: 12 words, every 2nd.
        Assert.Equal(["a b 0", "a b 5", "а б 0", "а б 2"], slice.Select(document => document.Text));
        Assert.Equal(documents, PerfMeasurement.Slice(documents, wordsPerLanguage: 100));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string WriteResult(string name, double factor)
    {
        PerfResult result = new(
            "test-runner",
            5,
            20_000,
            [("en", "aa"), ("ru", "bb"), ("uk", "cc")],
            "dd",
            [.. PerfMeasurement.MetricNames(["en", "ru", "uk"]).Select(metric => new PerfMetric(metric, "us", 10 * factor, 10 * factor, 10 * factor))]);
        string path = Path.Combine(_directory, name);
        File.WriteAllText(path, PerfJson.Write(result));
        return path;
    }

    private (int Code, string Output, string Error) Perf(string outDirectory, params string[] more) => Invoke(
        [
            "perf",
            "--corpus", Path.Combine(_directory, "corpus"),
            "--packs", Path.Combine(_directory, "packs"),
            "--thresholds", Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"),
            "--runner-class", "test-runner",
            "--out", Path.Combine(_directory, outDirectory),
            .. more,
        ]);

    private (int Code, string Output, string Error) Check(string baseline, string current, params string[] more) =>
        Invoke(["perf-check", "--baseline", baseline, "--current", current, .. more]);

    private static (int Code, string Output, string Error) Invoke(string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = EvalHarness.Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }
}
