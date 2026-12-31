using System.Text.Json;
using EvalHarness.Tests.Support;

namespace EvalHarness.Tests;

/// <summary>The command line end to end, on small packs built from the fixture's words with the real pack format.</summary>
public sealed class CliTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("eval-cli-").FullName;

    /// <summary>The thresholds <c>run</c> and <c>misses</c> are given: the committed ones, unless a test sets others.</summary>
    private string _thresholds = Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json");

    public CliTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "packs"));
        FixturePacks.Write(Path.Combine(_directory, "packs"));

        foreach (CorpusDocument document in Fixture.Documents)
        {
            string file = Path.Combine(_directory, "corpus", document.Language, "a.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.AppendAllText(file, document.Text + "\n");
        }
    }

    [Fact]
    public void Run_WritesTheReports_IdenticallyTwice()
    {
        (int first, string firstOutput, _) = Run("out1");
        (int second, _, _) = Run("out2");

        Assert.Equal((0, 0), (first, second));
        Assert.Contains("documents of the gate split", firstOutput, StringComparison.Ordinal);
        foreach (string file in new[] { "report.json", "report.md" })
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(_directory, "out1", file)), File.ReadAllBytes(Path.Combine(_directory, "out2", file)));
        }

        using JsonDocument report = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "out1", "report.json")));
        Assert.Equal(3, report.RootElement.GetProperty("inputs").GetProperty("packs").EnumerateObject().Count());
        Assert.Equal(
            Corpus.Read(Path.Combine(_directory, "corpus"), CorpusSplit.Gate).Count,
            report.RootElement.GetProperty("clean").EnumerateArray().Sum(clean => clean.GetProperty("documents").GetInt32()));
        Assert.Equal(4, report.RootElement.GetProperty("regression").GetProperty("cases").GetInt32());
        Assert.Equal(JsonValueKind.Null, report.RootElement.GetProperty("golden").ValueKind);
        Assert.True(File.Exists(Path.Combine(_directory, "out1", "timing.json")));
        Assert.True(File.Exists(Path.Combine(_directory, "out1", "timing.md")));
    }

    [Theory]
    [InlineData("normal.unverified")]
    [InlineData("strict.verified")]
    [InlineData("pair")]
    public void Run_MeasuresTheSetItIsGiven(string set)
    {
        (int code, _, _) = Run("out", "--set", set);

        Assert.Equal(0, code);
        using JsonDocument report = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "out", "report.json")));
        Assert.Equal(set, report.RootElement.GetProperty("inputs").GetProperty("set").GetString());
        Assert.Contains($"Set: `{set}`.", File.ReadAllText(Path.Combine(_directory, "out", "report.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_MeasuresNormalVerified_ByDefault()
    {
        Assert.Equal(0, Run("out").Code);

        using JsonDocument report = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "out", "report.json")));
        Assert.Equal("normal.verified", report.RootElement.GetProperty("inputs").GetProperty("set").GetString());
    }

    [Fact]
    public void Calibrate_WritesValidThresholdsWithTheirProvenance_IdenticallyTwice()
    {
        // The fixture corpus is both the corpus and the authored sets; every document is in either split, so some are
        // in the calibration split.
        string corpus = Path.Combine(_directory, "corpus");
        Assert.NotEmpty(Corpus.Read(corpus, CorpusSplit.Calibration));

        (int first, string output, _) = Calibrate("cal1");
        (int second, _, _) = Calibrate("cal2");

        Assert.Equal((0, 0), (first, second));
        Assert.Contains("the replay decides each as the engine did", output, StringComparison.Ordinal);
        foreach (string file in new[] { "thresholds.json", "calibration.md" })
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(_directory, "cal1", file)), File.ReadAllBytes(Path.Combine(_directory, "cal2", file)));
        }

        LangSwitcher.Core.Thresholds thresholds = LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(Path.Combine(_directory, "cal1", "thresholds.json")));
        Assert.NotNull(thresholds.Provenance);
        Assert.Equal(["en", "ru", "uk"], thresholds.Provenance.Packs.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(CalibrationCommand.DirectoryHash(corpus), thresholds.Provenance.Corpora["corpus"]);

        // Ticket 084: the typo sets and the edit weight are calibrated after the layout sets, on a typo recording.
        Assert.Equal(TypoCalibrationResult.Provenance, thresholds.Provenance.Typo);
        string report = File.ReadAllText(Path.Combine(_directory, "cal1", "calibration.md"));
        Assert.Contains("## Typo correction", report, StringComparison.Ordinal);
        Assert.Contains("the same thresholds as its recording's", report, StringComparison.Ordinal); // the layout sets settled
    }

    [Fact]
    public void CalibrateShort_KeepsEveryOtherValue_AndWritesTheShortSetAtLeastNormalVerified()
    {
        // ADR-0049: the fixture packs list no short word; with nothing to win back, the search takes the strictest cell (as
        // for pair: among the sets that correct the most, the highest act, then the highest margin).
        string thresholdsFile = Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int code = Cli.Run(
            [
                "calibrate-short",
                "--corpus", Path.Combine(_directory, "corpus"),
                "--authored", Path.Combine(_directory, "corpus"),
                "--packs", Path.Combine(_directory, "packs"),
                "--thresholds", thresholdsFile,
                "--out", Path.Combine(_directory, "short"),
            ],
            output,
            error);

        Assert.Equal(0, code);
        LangSwitcher.Core.Thresholds given = LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(thresholdsFile));
        LangSwitcher.Core.Thresholds written = LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(Path.Combine(_directory, "short", "thresholds.json")));
        Assert.Equal(new LangSwitcher.Core.ThresholdSet(ThresholdGrid.Default.Act(ThresholdGrid.Default.ActCount - 1), ThresholdGrid.Default.Margin(ThresholdGrid.Default.MarginCount - 1)), written.ShortVerified);
        Assert.Equal(given.WithShortVerified(written.ShortVerified).ToJson(), written.ToJson());
        Assert.StartsWith("# Calibration of short.verified", File.ReadAllText(Path.Combine(_directory, "short", "short-calibration.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void CalibrateTypo_WritesTheTypoSets_AndKeepsEveryOtherValue()
    {
        // Ticket 117, on the thresholds given.
        string thresholdsFile = Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int code = Cli.Run(
            [
                "calibrate-typo",
                "--corpus", Path.Combine(_directory, "corpus"),
                "--authored", Path.Combine(_directory, "corpus"),
                "--packs", Path.Combine(_directory, "packs"),
                "--thresholds", thresholdsFile,
                "--out", Path.Combine(_directory, "typo"),
            ],
            output,
            error);

        Assert.Equal((0, string.Empty), (code, error.ToString()));
        LangSwitcher.Core.Thresholds given = LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(thresholdsFile));
        LangSwitcher.Core.Thresholds written = LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(Path.Combine(_directory, "typo", "thresholds.json")));
        Assert.Equal((given.NormalVerified, given.Pair, given.ShortVerified, given.Weights.CharModel), (written.NormalVerified, written.Pair, written.ShortVerified, written.Weights.CharModel));
        Assert.NotEqual(given.Typo, written.Typo);
        Assert.StartsWith("# Calibration of the typo sets", File.ReadAllText(Path.Combine(_directory, "typo", "typo-calibration.md")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gate")]
    [InlineData("calibration")]
    public void Misses_WritesTheListingAndItsSummary_IdenticallyTwice(string split)
    {
        (int first, string output, _) = Misses("mis1", split);
        (int second, _, _) = Misses("mis2", split);
        (int third, _, _) = Misses("mis3", split, "--set", "strict.unverified");

        Assert.Equal((0, 0, 0), (first, second, third));
        Assert.Contains($"documents of the {split} split", output, StringComparison.Ordinal);
        Assert.StartsWith("kind\tfrom\tto\treason", File.ReadAllText(Path.Combine(_directory, "mis1", "misses.tsv")), StringComparison.Ordinal);
        Assert.StartsWith("# Misses", File.ReadAllText(Path.Combine(_directory, "mis1", "misses.md")), StringComparison.Ordinal);
        foreach (string file in new[] { "misses.tsv", "misses.md" })
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(_directory, "mis1", file)), File.ReadAllBytes(Path.Combine(_directory, "mis2", file)));
        }
    }

    [Theory]
    [InlineData]
    [InlineData("check")]
    [InlineData("misses", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate")]
    [InlineData("misses", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "all", "--out", "o")]
    [InlineData("calibrate", "--corpus", "c", "--packs", "p", "--out", "o")]
    [InlineData("calibrate-short", "--corpus", "c", "--authored", "a", "--packs", "p", "--out", "o")]
    [InlineData("calibrate-typo", "--corpus", "c", "--authored", "a", "--packs", "p", "--out", "o")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate", "--out", "o", "--set", "strict")]
    [InlineData("run", "--corpus")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "all", "--out", "o")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate")]
    [InlineData("run", "--corpus", "c", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate", "--out", "o")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate", "--out", "o", "--colour", "red")]
    public void AUsageError_Exits2(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, Cli.Run(args, output, error));
        Assert.Contains(Cli.Usage, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ARejectedPack_Exits1()
    {
        File.WriteAllText(Path.Combine(_directory, "packs", "de.lspack"), "not a pack");

        (int code, _, string error) = Run("out");

        Assert.Equal(1, code);
        Assert.Contains("de (", error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_directory, "out")));
    }

    [Fact]
    public void AMissingCorpus_Exits1()
    {
        Directory.Delete(Path.Combine(_directory, "corpus"), recursive: true);

        Assert.Equal(1, Run("out").Code);
    }

    [Fact]
    public void Run_AndMisses_ReadTheCorpusTypoList_AndTheReportNamesIt()
    {
        // ADR-0041, ticket 084: the fixture's en document is typed with a misspelling the list knows (hellp → hello, Evidence
        // 17.5 over the fixture's typo.auto.verified, 14), so that the clean text has a corpus typo fix and no false positive of it.
        File.AppendAllText(Path.Combine(_directory, "corpus", "en", "a.txt"), "world hellp it\n");
        string list = Path.Combine(_directory, "corpus-typos");
        Directory.CreateDirectory(list);
        File.WriteAllText(Path.Combine(list, "en.tsv"), "hellp\thello\n");

        _thresholds = Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json");

        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--corpus-typos", list).Code);
        Assert.Equal(0, Misses("misses-without", "gate").Code);
        Assert.Equal(0, Misses("misses-with", "gate", "--corpus-typos", list).Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        JsonElement En(JsonDocument report) => report.RootElement.GetProperty("clean").EnumerateArray().Single(clean => clean.GetProperty("language").GetString() == "en");
        Assert.Equal(En(without).GetProperty("falsePositives").GetInt32() - 1, En(with).GetProperty("falsePositives").GetInt32());
        Assert.Equal(1, En(with).GetProperty("corpusTypoFixes").GetInt32());
        Assert.Equal(64, with.RootElement.GetProperty("inputs").GetProperty("corpusTyposSha256").GetString()!.Length);
        Assert.Contains("hellp", File.ReadAllText(Path.Combine(_directory, "misses-without", "misses.tsv")), StringComparison.Ordinal);
        Assert.DoesNotContain("hellp", File.ReadAllText(Path.Combine(_directory, "misses-with", "misses.tsv")), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_TypesTheRealTypoCorpusOfItsSplit_WhereItIsGiven()
    {
        // Ticket 088: a real-typo document of the gate split and one of the calibration split, each with пирвет for привет.
        string[] lines = [.. Enumerable.Range(0, 64).Select(i => $"пирвет мир {i}\tпривет мир {i}")];
        string gate = lines.First(line => Corpus.SplitOf(line.Split('\t')[1]) == CorpusSplit.Gate);
        string calibration = lines.First(line => Corpus.SplitOf(line.Split('\t')[1]) == CorpusSplit.Calibration);
        string realTypos = Path.Combine(_directory, "real-typos");
        Directory.CreateDirectory(Path.Combine(realTypos, "ru"));
        File.WriteAllText(Path.Combine(realTypos, "ru", "source.tsv"), $"{gate}\n{calibration}\n");

        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--real-typos", realTypos).Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        Assert.Equal(0, without.RootElement.GetProperty("realTypo").GetArrayLength());
        JsonElement ru = with.RootElement.GetProperty("realTypo").EnumerateArray().Single();
        Assert.Equal(("ru", 1, 1), (ru.GetProperty("language").GetString(), ru.GetProperty("documents").GetInt32(), ru.GetProperty("typoTokens").GetInt32()));
        Assert.Contains("| ru real typo |", File.ReadAllText(Path.Combine(_directory, "with", "report.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_TypesEveryChatPhrase_WhateverItsSplit_WhereTheyAreGiven()
    {
        string[] lines = [.. Enumerable.Range(0, 64).Select(i => $"привет мир {i}")];
        string phrases = Path.Combine(_directory, "phrases");
        Directory.CreateDirectory(Path.Combine(phrases, "ru"));
        File.WriteAllLines(Path.Combine(phrases, "ru", "greetings.txt"), lines);

        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--phrases", phrases).Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        Assert.Equal(0, without.RootElement.GetProperty("phrases").GetArrayLength());
        Assert.All(with.RootElement.GetProperty("phrases").EnumerateArray(), run => Assert.Equal(("ru", 64), (run.GetProperty("to").GetString(), run.GetProperty("phrases").GetInt32())));
        Assert.NotEqual(0, with.RootElement.GetProperty("phrases").GetArrayLength());
    }

    [Fact]
    public void Run_TypesTheDocumentsAsMessages_WhereAsked()
    {
        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--messages").Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        Assert.Equal(0, without.RootElement.GetProperty("messages").GetArrayLength());
        Assert.NotEqual(0, with.RootElement.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public void Run_TypesTheDocumentsOnTheOtherLayoutOfTheirScript_WhereAsked()
    {
        File.AppendAllText(Path.Combine(_directory, "corpus", "ru", "a.txt"), string.Join('\n', Enumerable.Range(1, 64).Select(i => $"привет как мир это {i}")) + "\n");
        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--same-script").Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        Assert.Equal(0, without.RootElement.GetProperty("sameScript").GetArrayLength());
        Assert.NotEqual(0, with.RootElement.GetProperty("sameScript").GetArrayLength());
    }

    [Fact]
    public void Run_TypesPhrasesWithOneTypo_WhereAsked()
    {
        File.AppendAllText(Path.Combine(_directory, "corpus", "ru", "a.txt"), string.Join('\n', Enumerable.Range(1, 64).Select(i => $"привет как мир это {i}")) + "\n");

        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--typo-phrases").Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        Assert.Equal(0, without.RootElement.GetProperty("typoPhrases").GetArrayLength());
        Assert.NotEqual(0, with.RootElement.GetProperty("typoPhrases").GetArrayLength());
    }

    [Fact]
    public void Run_TypesExtraLettersWithKeyTimes_WhereAsked()
    {
        File.AppendAllText(Path.Combine(_directory, "corpus", "ru", "a.txt"), string.Join('\n', Enumerable.Range(1, 64).Select(i => $"привет как мир это {i}")) + "\n");

        Assert.Equal(0, Run("without").Code);
        Assert.Equal(0, Run("with", "--key-times").Code);

        using JsonDocument without = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "without", "report.json")));
        using JsonDocument with = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "with", "report.json")));
        Assert.Equal(0, without.RootElement.GetProperty("keyTimes").GetArrayLength());
        Assert.NotEqual(0, with.RootElement.GetProperty("keyTimes").GetArrayLength());
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private (int Code, string Output, string Error) Run(string outDirectory, params string[] more)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = Cli.Run(
            [
                "run",
                "--corpus", Path.Combine(_directory, "corpus"),
                "--packs", Path.Combine(_directory, "packs"),
                "--thresholds", _thresholds,
                "--split", "gate",
                "--out", Path.Combine(_directory, outDirectory),
                "--regression", Path.Combine(AppContext.BaseDirectory, "Fixtures", "regression"),
                .. more,
            ],
            output,
            error);
        return (code, output.ToString(), error.ToString());
    }

    private (int Code, string Output, string Error) Misses(string outDirectory, string split, params string[] more)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = Cli.Run(
            [
                "misses",
                "--corpus", Path.Combine(_directory, "corpus"),
                "--packs", Path.Combine(_directory, "packs"),
                "--thresholds", _thresholds,
                "--split", split,
                "--out", Path.Combine(_directory, outDirectory),
                .. more,
            ],
            output,
            error);
        return (code, output.ToString(), error.ToString());
    }

    private (int Code, string Output, string Error) Calibrate(string outDirectory)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = Cli.Run(
            [
                "calibrate",
                "--corpus", Path.Combine(_directory, "corpus"),
                "--authored", Path.Combine(_directory, "corpus"),
                "--packs", Path.Combine(_directory, "packs"),
                "--out", Path.Combine(_directory, outDirectory),
            ],
            output,
            error);
        return (code, output.ToString(), error.ToString());
    }
}
