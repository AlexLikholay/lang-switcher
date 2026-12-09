using System.Globalization;
using System.Text;

namespace EvalHarness.Tests;

/// <summary>
/// The quality gate of ticket 054 (ADR-0023, ADR-0039): on the corpora's gate split with <c>normal.verified</c>, FP at most
/// 1 per 10,000 clean words per language, wrong-language at most 1 per 10,000 broken words and correctable recall at least
/// 90 % per direction, and no failed regression case; on the authored sets, FP alone. The golden suite's differences are a
/// review list, not a failure.
/// </summary>
public sealed class QualityGateTests : IDisposable
{
    private static readonly string[] _languages = ["en", "ru", "uk"];

    private readonly string _directory = Directory.CreateTempSubdirectory("eval-gate-").FullName;

    [Fact]
    public void ReportsWithinEveryLimit_Pass_WithARowPerLanguageDirectionAndTheRegressionSet()
    {
        GateResult result = QualityGate.Evaluate(new Report().Json(), new Report().Json());

        Assert.True(result.Passed);
        Assert.All(result.Rows, row => Assert.True(row.Passed, row.ToString()));
        Assert.Equal(3, result.Rows.Count(row => row.Corpus == "corpora" && row.Check == "FP per 10k"));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Wrong per 10k"));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Recall %"));
        Assert.Single(result.Rows, row => row.Check == "Regression failures");
        Assert.Equal(3, result.Rows.Count(row => row.Corpus == "authored"));
    }

    [Fact]
    public void OneFalsePositivePer10kWords_Passes_AndOneMore_Fails()
    {
        Assert.True(QualityGate.Evaluate(new Report { FalsePositives = { ["uk"] = (2, 20_000) } }.Json(), new Report().Json()).Passed);

        GateResult result = QualityGate.Evaluate(new Report { FalsePositives = { ["uk"] = (3, 20_000) } }.Json(), new Report().Json());

        Assert.False(result.Passed);
        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("corpora", "FP per 10k", "uk"), (failed.Corpus, failed.Check, failed.Scope));
    }

    [Fact]
    public void MoreThanOneWrongConversionPer10kWords_FailsThatDirectionOnly()
    {
        GateResult result = QualityGate.Evaluate(new Report { Wrong = { ["en→uk"] = (3, 20_000) } }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("Wrong per 10k", "en→uk"), (failed.Check, failed.Scope));
        Assert.False(result.Passed);
    }

    [Fact]
    public void RecallOfNinetyPercent_Passes_AndBelow_Fails()
    {
        Assert.True(QualityGate.Evaluate(new Report { Recall = { ["uk→ru"] = (900, 1000) } }.Json(), new Report().Json()).Passed);

        GateResult result = QualityGate.Evaluate(new Report { Recall = { ["uk→ru"] = (8999, 10_000) } }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("Recall %", "uk→ru"), (failed.Check, failed.Scope));
    }

    [Fact]
    public void ADirectionWithNothingCorrectable_Fails_AsNothingWasMeasured()
    {
        GateResult result = QualityGate.Evaluate(new Report { Recall = { ["ru→en"] = (0, 0) } }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("Recall %", "ru→en", "–"), (failed.Check, failed.Scope, failed.Value));
    }

    [Fact]
    public void AFailedRegressionCase_Fails_ButGoldenDifferencesDoNot()
    {
        Assert.True(QualityGate.Evaluate(new Report { GoldenDifferences = 8 }.Json(), new Report().Json()).Passed);

        GateResult result = QualityGate.Evaluate(new Report { RegressionDifferences = 1 }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("Regression failures", "1"), (failed.Check, failed.Value));
    }

    [Fact]
    public void TheAuthoredSets_AreGatedOnFalsePositivesAlone()
    {
        Report authored = new() { Recall = { ["en→ru"] = (1, 10) }, Wrong = { ["ru→uk"] = (5, 100) }, RegressionDifferences = null };
        Assert.True(QualityGate.Evaluate(new Report().Json(), authored.Json()).Passed);

        authored.FalsePositives["ru"] = (1, 700);
        GateResult result = QualityGate.Evaluate(new Report().Json(), authored.Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("authored", "FP per 10k", "ru"), (failed.Corpus, failed.Check, failed.Scope));
    }

    [Theory]
    [InlineData("strict.verified", "gate", true)]
    [InlineData("normal.verified", "calibration", true)]
    [InlineData("normal.verified", "gate", false)]
    public void AReportOfAnotherSetOrSplit_OrWithoutTheRegressionSet_IsRefused(string set, string split, bool withRegression)
    {
        string corpus = new Report { Set = set, Split = split, RegressionDifferences = withRegression ? 0 : null }.Json();

        Assert.Throws<InvalidOperationException>(() => QualityGate.Evaluate(corpus, new Report().Json()));
    }

    [Fact]
    public void AReportWithoutALanguageOrDirectionOfItsPacks_IsRefused()
    {
        Assert.Throws<InvalidOperationException>(() => QualityGate.Evaluate(new Report { Omit = "uk" }.Json(), new Report().Json()));
        Assert.Throws<InvalidOperationException>(() => QualityGate.Evaluate(new Report().Json(), new Report { Omit = "ru" }.Json()));
    }

    [Fact]
    public void TheMarkdown_SaysPassedOrFailed_AndListsEveryRow()
    {
        string markdown = QualityGate.Markdown(QualityGate.Evaluate(new Report { Wrong = { ["en→uk"] = (3, 20_000) } }.Json(), new Report().Json()));

        Assert.Contains("**Failed.**", markdown, StringComparison.Ordinal);
        Assert.Contains("| corpora | Wrong per 10k | en→uk | 1.5 | ≤ 1 | **fail** |", markdown, StringComparison.Ordinal);
        Assert.Contains("| authored | FP per 10k | uk |", markdown, StringComparison.Ordinal);
        Assert.Contains("**Passed.**", QualityGate.Markdown(QualityGate.Evaluate(new Report().Json(), new Report().Json())), StringComparison.Ordinal);
    }

    [Fact]
    public void Cli_ExitsZeroOnAPass_ThreeOnAFailure_OneOnUnusableInputs_TwoOnAUsageError()
    {
        string good = Write("good.json", new Report().Json());
        string bad = Write("bad.json", new Report { FalsePositives = { ["en"] = (50, 20_000) } }.Json());
        string other = Write("other.json", new Report { Set = "pair" }.Json());
        string markdown = Path.Combine(_directory, "gate.md");

        (int passed, string output, _) = Gate("gate", "--report", good, "--authored", good, "--out", markdown);
        Assert.Equal(0, passed);
        Assert.Contains("**Passed.**", output, StringComparison.Ordinal);
        Assert.Contains("**Passed.**", File.ReadAllText(markdown), StringComparison.Ordinal);

        Assert.Equal(3, Gate("gate", "--report", bad, "--authored", good).Code);
        (int refused, _, string error) = Gate("gate", "--report", other, "--authored", good);
        Assert.Equal(1, refused);
        Assert.Contains("normal.verified", error, StringComparison.Ordinal);
        Assert.Equal(1, Gate("gate", "--report", Path.Combine(_directory, "missing.json"), "--authored", good).Code);
        Assert.Equal(2, Gate("gate", "--report", good).Code);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string Write(string name, string text)
    {
        string file = Path.Combine(_directory, name);
        File.WriteAllText(file, text);
        return file;
    }

    private static (int Code, string Output, string Error) Gate(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        int code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>A <c>report.json</c> of the fields the gate reads: by default well within every limit.</summary>
    private sealed class Report
    {
        public string Set { get; init; } = "normal.verified";

        public string Split { get; init; } = "gate";

        public string? Omit { get; init; }

        public Dictionary<string, (int FalsePositives, int Words)> FalsePositives { get; } = [];

        public Dictionary<string, (int Wrong, int Words)> Wrong { get; } = [];

        public Dictionary<string, (int Corrected, int Correctable)> Recall { get; } = [];

        public int? RegressionDifferences { get; init; } = 0;

        public int GoldenDifferences { get; init; }

        public string Json()
        {
            string[] languages = [.. _languages.Where(language => language != Omit)];
            var json = new StringBuilder();
            json.Append(CultureInfo.InvariantCulture, $$"""{ "format": 1, "inputs": { "split": "{{Split}}", "packs": { "en": "a", "ru": "b", "uk": "c" }, "thresholdsSha256": "d", "set": "{{Set}}" },""");
            json.Append(" \"clean\": [");
            json.AppendJoin(", ", languages.Select(language =>
            {
                (int fp, int words) = FalsePositives.GetValueOrDefault(language, (0, 20_000));
                return $$"""{ "language": "{{language}}", "words": {{words}}, "falsePositives": {{fp}}, "falsePositivesPer10k": {{Rate(fp * 10_000.0, words)}} }""";
            }));
            json.Append("], \"broken\": [");
            json.AppendJoin(", ", languages.SelectMany(from => languages.Where(to => to != from).Select(to => (from, to))).Select(pair =>
            {
                string direction = $"{pair.from}→{pair.to}";
                (int wrong, int words) = Wrong.GetValueOrDefault(direction, (0, 20_000));
                (int corrected, int correctable) = Recall.GetValueOrDefault(direction, (990, 1000));
                return $$"""{ "from": "{{pair.from}}", "to": "{{pair.to}}", "words": {{words}}, "wrong": {{wrong}}, "wrongPer10k": {{Rate(wrong * 10_000.0, words)}}, "correctable": {{correctable}}, "correctableCorrected": {{corrected}}, "recallPercent": {{Rate(corrected * 100.0, correctable)}} }""";
            }));
            json.Append("], ");
            json.Append(CultureInfo.InvariantCulture, $$"""
                "golden": { "cases": 110, "differences": [{{string.Join(", ", Enumerable.Repeat(Difference, GoldenDifferences))}}] },
                """);
            json.Append(RegressionDifferences is int count
                ? $$""" "regression": { "cases": 37, "differences": [{{string.Join(", ", Enumerable.Repeat(Difference, count))}}] } }"""
                : """ "regression": null }""");
            return json.ToString();
        }

        private const string Difference = """{ "id": "x", "file": "f.tsv", "line": 2, "expected": "a", "actual": "b" }""";

        private static string Rate(double numerator, int denominator) =>
            denominator == 0 ? "null" : (numerator / denominator).ToString("0.####", CultureInfo.InvariantCulture);
    }
}
