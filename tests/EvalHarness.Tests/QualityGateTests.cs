using System.Globalization;
using System.Text;

namespace EvalHarness.Tests;

/// <summary>
/// The quality gate of ticket 054 (ADR-0023, ADR-0039): on the corpora's gate split with <c>normal.verified</c>, FP at most
/// 1 per 10,000 clean words per language, wrong-language at most 1 per 10,000 broken words and correctable recall at least
/// 90 % per direction, and no failed regression case; on the authored sets, FP alone. The golden suite's differences are a
/// review list, not a failure. Ticket 084 (ADR-0035, ADR-0041): typo corrections of clean text at most 1 per 30,000 words
/// and combined corrections at most 1 per 100,000 per language, on both; wrong fixes at most 1 per 1,000 typo tokens per
/// language and combined direction; combined recall and typo hints reported. Ticket 130: typo recall at least 60 % per
/// language, on the corpora.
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
        Assert.Equal(18, result.Rows.Count(row => row.Corpus == "authored"));
    }

    [Fact]
    public void TheListedShortWords_HaveAGatedFpRowPerLanguage_OnBoth_AndARecallRowPerDirection_ReportedOnly()
    {
        // ADR-0049: listed short words changed in clean text at most 1 per 100,000 words; recall per direction reported.
        GateResult result = QualityGate.Evaluate(new Report().Json(), new Report().Json());

        Assert.Equal(6, result.Rows.Count(row => row.Check == "Short-word FP per 100k" && row.Gated));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Short-word recall %" && !row.Gated));
    }

    [Fact]
    public void OneListedShortWordChangedPer100kCleanWords_Passes_AndOneMore_Fails_OnTheAuthoredSetsToo()
    {
        Assert.True(QualityGate.Evaluate(new Report { ShortWordConversions = { ["uk"] = (2, 200_000) } }.Json(), new Report().Json()).Passed);

        GateResult corpora = QualityGate.Evaluate(new Report { ShortWordConversions = { ["uk"] = (3, 200_000) } }.Json(), new Report().Json());
        GateResult authored = QualityGate.Evaluate(new Report().Json(), new Report { ShortWordConversions = { ["en"] = (1, 50_000) } }.Json());

        GateRow failed = Assert.Single(corpora.Rows, row => !row.Passed);
        Assert.Equal(("corpora", "Short-word FP per 100k", "uk", "≤ 1 / 100,000"), (failed.Corpus, failed.Check, failed.Scope, failed.Limit));
        Assert.Equal(("authored", "Short-word FP per 100k", "en"), Assert.Single(authored.Rows, row => !row.Passed) is var row ? (row.Corpus, row.Check, row.Scope) : default);
    }

    [Fact]
    public void TheTypoChecks_HaveARowPerLanguageAndDirection_CombinedRecallAndHintsReportedOnly()
    {
        GateResult result = QualityGate.Evaluate(new Report().Json(), new Report().Json());

        Assert.Equal(6, result.Rows.Count(row => row.Check == "Typo FP per 10k" && row.Gated));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Combined FP per 10k" && row.Gated));
        Assert.Equal(3, result.Rows.Count(row => row.Check == "Typo wrong fixes per 1k" && row.Gated));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Combined wrong fixes per 1k" && row.Gated));
        Assert.Equal(3, result.Rows.Count(row => row.Check == "Typo recall %" && row.Gated));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Combined recall %" && !row.Gated));
        Assert.Equal(6, result.Rows.Count(row => row.Check == "Typo hints per 1k" && !row.Gated));
    }

    [Fact]
    public void OneTypoCorrectionPer30kCleanWords_Passes_AndOneMore_Fails()
    {
        Assert.True(QualityGate.Evaluate(new Report { TypoCorrections = { ["ru"] = (2, 60_000) } }.Json(), new Report().Json()).Passed);

        GateResult result = QualityGate.Evaluate(new Report { TypoCorrections = { ["ru"] = (3, 60_000) } }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("corpora", "Typo FP per 10k", "ru", "≤ 1 / 30,000"), (failed.Corpus, failed.Check, failed.Scope, failed.Limit));
    }

    [Fact]
    public void OneCombinedCorrectionPer100kCleanWords_Passes_AndOneMore_Fails_OnTheAuthoredSetsToo()
    {
        Assert.True(QualityGate.Evaluate(new Report().Json(), new Report { CombinedCorrections = { ["en"] = (2, 200_000) } }.Json()).Passed);

        GateResult result = QualityGate.Evaluate(new Report().Json(), new Report { CombinedCorrections = { ["en"] = (3, 200_000) } }.Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("authored", "Combined FP per 10k", "en", "≤ 1 / 100,000"), (failed.Corpus, failed.Check, failed.Scope, failed.Limit));
    }

    [Fact]
    public void OneMovedSpacePer100kCleanWords_Passes_AndOneMore_Fails()
    {
        Report Moved(int count) => new() { SpaceCorrections = { ["ru"] = count }, FalsePositives = { ["ru"] = (0, 200_000) } };
        Assert.True(QualityGate.Evaluate(Moved(2).Json(), new Report().Json()).Passed);

        GateRow failed = Assert.Single(QualityGate.Evaluate(Moved(3).Json(), new Report().Json()).Rows, row => !row.Passed);

        Assert.Equal(("corpora", "Moved-Space FP per 100k", "ru", "≤ 1 / 100,000"), (failed.Corpus, failed.Check, failed.Scope, failed.Limit));
    }

    [Fact]
    public void OneWrongFixPer1kSpaceSlips_Passes_AndOneMore_Fails_WhereTheyWereTyped()
    {
        Report Slips(int wrong) => new() { SpaceSlips = { ("ru", "ru", 0, 1_000), ("en", "ru", wrong, 1_000) } };
        Assert.True(QualityGate.Evaluate(Slips(1).Json(), new Report().Json()).Passed);

        GateRow failed = Assert.Single(QualityGate.Evaluate(Slips(2).Json(), new Report().Json()).Rows, row => !row.Passed);

        Assert.Equal(("Moved-Space wrong fixes per 1k", "en→ru", "2"), (failed.Check, failed.Scope, failed.Value));
        Assert.DoesNotContain(QualityGate.Evaluate(new Report().Json(), new Report().Json()).Rows, row => row.Check == "Moved-Space wrong fixes per 1k");
    }

    [Fact]
    public void OneWrongFixPer1kTypoTokens_Passes_AndOneMore_Fails_PerLanguageAndDirection()
    {
        Assert.True(QualityGate.Evaluate(new Report { TypoWrongFixes = { ["uk"] = (10, 10_000) }, CombinedWrongFixes = { ["en→ru"] = (10, 10_000) } }.Json(), new Report().Json()).Passed);

        GateResult typo = QualityGate.Evaluate(new Report { TypoWrongFixes = { ["uk"] = (11, 10_000) } }.Json(), new Report().Json());
        GateResult combined = QualityGate.Evaluate(new Report { CombinedWrongFixes = { ["en→ru"] = (11, 10_000) } }.Json(), new Report().Json());

        GateRow failedTypo = Assert.Single(typo.Rows, row => !row.Passed);
        Assert.Equal(("Typo wrong fixes per 1k", "uk", "1.1"), (failedTypo.Check, failedTypo.Scope, failedTypo.Value));
        GateRow failedCombined = Assert.Single(combined.Rows, row => !row.Passed);
        Assert.Equal(("Combined wrong fixes per 1k", "en→ru"), (failedCombined.Check, failedCombined.Scope));
    }

    [Fact]
    public void ADirectionWithoutTypoTokens_Fails_AsNothingWasMeasured()
    {
        GateResult result = QualityGate.Evaluate(new Report { CombinedWrongFixes = { ["uk→ru"] = (0, 0) } }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("Combined wrong fixes per 1k", "uk→ru", "–"), (failed.Check, failed.Scope, failed.Value));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("uk")]
    public void TypoRecallOfSixtyPercent_Passes_AndBelow_FailsNamingTheLanguage(string language)
    {
        // ADR-0035's target, gated since the gate split meets it (ADR-0041, ticket 130). On the counts: 59.999 % is below.
        Assert.True(QualityGate.Evaluate(new Report { TypoRecall = { [language] = (60_000, 100_000) } }.Json(), new Report().Json()).Passed);

        GateResult result = QualityGate.Evaluate(new Report { TypoRecall = { [language] = (59_999, 100_000) } }.Json(), new Report().Json());

        Assert.False(result.Passed);
        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("corpora", "Typo recall %", language, "≥ 60"), (failed.Corpus, failed.Check, failed.Scope, failed.Limit));
        Assert.Contains($"| corpora | Typo recall % | {language} | 59.999 | ≥ 60 | **fail** |", QualityGate.Markdown(result), StringComparison.Ordinal);
    }

    [Fact]
    public void ALanguageWithNoCorrectableTypo_Fails_AsNothingWasMeasured()
    {
        GateResult result = QualityGate.Evaluate(new Report { TypoRecall = { ["ru"] = (0, 0) } }.Json(), new Report().Json());

        GateRow failed = Assert.Single(result.Rows, row => !row.Passed);
        Assert.Equal(("Typo recall %", "ru", "–"), (failed.Check, failed.Scope, failed.Value));
    }

    [Fact]
    public void LowCombinedRecall_AndManyHints_AreReported_NotFailed()
    {
        // ADR-0035: combined recall is not gated; hint rates are reported (ticket 084).
        GateResult result = QualityGate.Evaluate(new Report { CombinedRecall = { ["en→ru"] = (1, 1000) }, TypoHints = { ["ru"] = (500, 20_000) } }.Json(), new Report().Json());

        Assert.True(result.Passed);
        Assert.Contains("| corpora | Combined recall % | en→ru | 0.1 | reported | reported |", QualityGate.Markdown(result), StringComparison.Ordinal);
        Assert.Contains("| corpora | Typo hints per 1k | ru | 25 | reported | reported |", QualityGate.Markdown(result), StringComparison.Ordinal);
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
    public void ThePairsReports_AreGatedAtTheSameLimits()
    {
        // ADR-0061 (ticket 122): the set users get by default.
        Report authored = new() { Set = "pair" };

        GateResult passed = QualityGate.Evaluate(new Report { Set = "pair" }.Json(), authored.Json());
        GateResult failed = QualityGate.Evaluate(new Report { Set = "pair", FalsePositives = { ["en"] = (3, 20_000) } }.Json(), authored.Json());

        Assert.True(passed.Passed);
        Assert.Equal(QualityGate.Evaluate(new Report().Json(), new Report().Json()).Rows, passed.Rows);
        Assert.Contains("`pair` on the gate split", QualityGate.Markdown(passed), StringComparison.Ordinal);
        GateRow row = Assert.Single(failed.Rows, row => !row.Passed);
        Assert.Equal(("corpora", "FP per 10k", "en"), (row.Corpus, row.Check, row.Scope));
    }

    [Theory]
    [InlineData("pair", "normal.verified")]
    [InlineData("normal.verified", "pair")]
    [InlineData("strict.verified", "strict.verified")]
    [InlineData("normal.unverified", "normal.unverified")]
    public void ReportsOfTwoSets_OrOfASetThatIsNotGated_AreRefused(string corpora, string authored) =>
        Assert.Throws<InvalidOperationException>(() => QualityGate.Evaluate(new Report { Set = corpora }.Json(), new Report { Set = authored }.Json()));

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
        string other = Write("other.json", new Report { Set = "strict.verified" }.Json());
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

        public Dictionary<string, (int Corrections, int Words)> TypoCorrections { get; } = [];

        public Dictionary<string, (int Corrections, int Words)> CombinedCorrections { get; } = [];

        public Dictionary<string, int> SpaceCorrections { get; } = [];

        public List<(string From, string To, int WrongFixes, int Slips)> SpaceSlips { get; } = [];

        public Dictionary<string, (int Hints, int Words)> TypoHints { get; } = [];

        public Dictionary<string, (int Conversions, int Words)> ShortWordConversions { get; } = [];

        public Dictionary<string, (int WrongFixes, int TypoTokens)> TypoWrongFixes { get; } = [];

        public Dictionary<string, (int WrongFixes, int TypoTokens)> CombinedWrongFixes { get; } = [];

        public Dictionary<string, (int Corrected, int Correctable)> TypoRecall { get; } = [];

        public Dictionary<string, (int Corrected, int Correctable)> CombinedRecall { get; } = [];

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
                (int typo, int typoWords) = TypoCorrections.GetValueOrDefault(language, (0, words));
                (int combined, int combinedWords) = CombinedCorrections.GetValueOrDefault(language, (0, words));
                (int hints, int hintWords) = TypoHints.GetValueOrDefault(language, (0, words));
                (int shortWords, int shortWordWords) = ShortWordConversions.GetValueOrDefault(language, (0, words));
                words = Math.Max(words, Math.Max(typoWords, Math.Max(combinedWords, Math.Max(hintWords, shortWordWords))));
                return $$"""{ "language": "{{language}}", "words": {{words}}, "shortWordConversions": {{shortWords}}, "shortWordConversionsPer100k": {{Rate(shortWords * 100_000.0, words)}}, "falsePositives": {{fp}}, "falsePositivesPer10k": {{Rate(fp * 10_000.0, words)}}, "typoCorrections": {{typo}}, "typoCorrectionsPer10k": {{Rate(typo * 10_000.0, words)}}, "spaceCorrections": {{SpaceCorrections.GetValueOrDefault(language)}}, "spaceCorrectionsPer100k": {{Rate(SpaceCorrections.GetValueOrDefault(language) * 100_000.0, words)}}, "combinedCorrections": {{combined}}, "combinedCorrectionsPer10k": {{Rate(combined * 10_000.0, words)}}, "typoHints": {{hints}}, "typoHintsPer1k": {{Rate(hints * 1_000.0, words)}} }""";
            }));
            json.Append("], \"broken\": [");
            json.AppendJoin(", ", languages.SelectMany(from => languages.Where(to => to != from).Select(to => (from, to))).Select(pair =>
            {
                string direction = $"{pair.from}→{pair.to}";
                (int wrong, int words) = Wrong.GetValueOrDefault(direction, (0, 20_000));
                (int corrected, int correctable) = Recall.GetValueOrDefault(direction, (990, 1000));
                return $$"""{ "from": "{{pair.from}}", "to": "{{pair.to}}", "words": {{words}}, "wrong": {{wrong}}, "wrongPer10k": {{Rate(wrong * 10_000.0, words)}}, "correctable": {{correctable}}, "correctableCorrected": {{corrected}}, "recallPercent": {{Rate(corrected * 100.0, correctable)}}, "listedShortWords": 100, "listedShortWordsCorrected": 90, "listedShortWordRecallPercent": 90 }""";
            }));
            json.Append("], \"spaceSlips\": [");
            json.AppendJoin(", ", SpaceSlips.Select(slips =>
                $$"""{ "from": "{{slips.From}}", "to": "{{slips.To}}", "slips": {{slips.Slips}}, "wrongFixes": {{slips.WrongFixes}}, "wrongFixesPer1k": {{Rate(slips.WrongFixes * 1_000.0, slips.Slips)}} }"""));
            json.Append("], \"typo\": [");
            json.AppendJoin(", ", languages.Select(language =>
            {
                (int wrong, int tokens) = TypoWrongFixes.GetValueOrDefault(language, (0, 10_000));
                (int corrected, int correctable) = TypoRecall.GetValueOrDefault(language, (700, 1000));
                return TypoJson($""" "language": "{language}",""", wrong, tokens, corrected, correctable);
            }));
            json.Append("], \"combined\": [");
            json.AppendJoin(", ", languages.SelectMany(from => languages.Where(to => to != from).Select(to => (from, to))).Select(pair =>
            {
                (int wrong, int tokens) = CombinedWrongFixes.GetValueOrDefault($"{pair.from}→{pair.to}", (0, 10_000));
                (int corrected, int correctable) = CombinedRecall.GetValueOrDefault($"{pair.from}→{pair.to}", (50, 1000));
                return TypoJson($""" "from": "{pair.from}", "to": "{pair.to}",""", wrong, tokens, corrected, correctable);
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

        private static string TypoJson(string scope, int wrong, int tokens, int corrected, int correctable) =>
            $$"""{ {{scope}} "typoTokens": {{tokens}}, "correctable": {{correctable}}, "correctableCorrected": {{corrected}}, "recallPercent": {{Rate(corrected * 100.0, correctable)}}, "wrongFixes": {{wrong}}, "wrongFixesPer1k": {{Rate(wrong * 1_000.0, tokens)}} }""";

        private const string Difference = """{ "id": "x", "file": "f.tsv", "line": 2, "expected": "a", "actual": "b" }""";

        private static string Rate(double numerator, int denominator) =>
            denominator == 0 ? "null" : (numerator / denominator).ToString("0.####", CultureInfo.InvariantCulture);
    }
}
