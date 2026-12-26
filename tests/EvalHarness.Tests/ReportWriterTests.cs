using System.Text.Json;
using EvalHarness.Tests.Support;

namespace EvalHarness.Tests;

public sealed class ReportWriterTests
{
    private static readonly EvalInputs _inputs = new(CorpusSplit.Gate, [("en", "aa"), ("ru", "bb")], "cc");

    [Fact]
    public void Json_GivesEveryCountAndItsRate()
    {
        using JsonDocument json = JsonDocument.Parse(ReportWriter.Json(Report()));
        JsonElement root = json.RootElement;

        Assert.Equal("gate", root.GetProperty("inputs").GetProperty("split").GetString());
        Assert.Equal("bb", root.GetProperty("inputs").GetProperty("packs").GetProperty("ru").GetString());
        JsonElement en = root.GetProperty("clean")[0];
        Assert.Equal((5, 1, 2000.0), (en.GetProperty("words").GetInt32(), en.GetProperty("falsePositives").GetInt32(), en.GetProperty("falsePositivesPer10k").GetDouble()));
        Assert.Equal(0.0, en.GetProperty("capitalisedFalsePositivesPer10k").GetDouble());
        Assert.Equal((1, 0), (en.GetProperty("skipped").GetInt32(), en.GetProperty("switched").GetInt32()));
        JsonElement enUk = root.GetProperty("broken").EnumerateArray().Single(direction => direction.GetProperty("from").GetString() == "en" && direction.GetProperty("to").GetString() == "uk");
        Assert.Equal(1, enUk.GetProperty("wrong").GetInt32());
        Assert.Equal(3333.3333, enUk.GetProperty("wrongPer10k").GetDouble());
        Assert.Equal(66.6667, enUk.GetProperty("recallPercent").GetDouble());
        Assert.Equal(JsonValueKind.Null, enUk.GetProperty("classZeroRecallPercent").ValueKind);
        JsonElement enRu = root.GetProperty("broken").EnumerateArray().Single(direction => direction.GetProperty("to").GetString() == "ru" && direction.GetProperty("from").GetString() == "en");
        Assert.Equal(1, enRu.GetProperty("lengthRuleCost").GetInt32());
        Assert.Equal(1, enRu.GetProperty("notCorrectable").GetProperty("ShortWord").GetInt32());
        Assert.Equal(3, enRu.GetProperty("counters").GetProperty("Outcome.Applied").GetInt32());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("golden").ValueKind);
        JsonElement regression = root.GetProperty("regression");
        Assert.Equal(2, regression.GetProperty("cases").GetInt32());
        Assert.Equal("x/y", regression.GetProperty("differences")[0].GetProperty("id").GetString());
    }

    [Fact]
    public void Markdown_HasARowPerLanguageAndDirection_AndListsTheDifferences()
    {
        string md = ReportWriter.Markdown(Report());

        Assert.Contains("| en | 1 | 5 | 1 | 0 | 1 | 2000 | 1 | 0 | 0 |", md, StringComparison.Ordinal);
        Assert.Contains("| en→uk | 3 | 3 | 2 | 66.6667 | 3 | 2 | 66.6667 | 1 | 3333.3333 | – (0/0) | – (0/0) | 0 |", md, StringComparison.Ordinal);
        Assert.Contains("| en→ru | 0 | 0 | 1 | 0 | 0 | 0 |", md, StringComparison.Ordinal); // not correctable: ShortWord 1
        Assert.Contains("| `x/y` | r.tsv:7 | text \"a\" | text \"b\\|c\" |", md, StringComparison.Ordinal);
        Assert.Contains("## Golden suite on the real packs\n\nNot run.", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_GivesTheTypoAndCombinedModes_AndTheTypoRatesOfCleanText()
    {
        using JsonDocument json = JsonDocument.Parse(ReportWriter.Json(TypoReport()));
        JsonElement root = json.RootElement;

        JsonElement ru = root.GetProperty("typo")[0];
        Assert.Equal("ru", ru.GetProperty("language").GetString());
        Assert.Equal((2, 40, 8, 6, 3), (ru.GetProperty("documents").GetInt32(), ru.GetProperty("words").GetInt32(), ru.GetProperty("typoTokens").GetInt32(), ru.GetProperty("correctable").GetInt32(), ru.GetProperty("correctableCorrected").GetInt32()));
        Assert.Equal(50.0, ru.GetProperty("recallPercent").GetDouble());
        Assert.Equal((4, 1, 125.0), (ru.GetProperty("corrected").GetInt32(), ru.GetProperty("wrongFixes").GetInt32(), ru.GetProperty("wrongFixesPer1k").GetDouble()));
        Assert.Equal((2, 250.0), (ru.GetProperty("hints").GetInt32(), ru.GetProperty("hintsPer1k").GetDouble()));
        Assert.Equal((5, 0, 3), (ru.GetProperty("kinds").GetProperty("Substitution").GetInt32(), ru.GetProperty("kinds").GetProperty("Deletion").GetInt32(), ru.GetProperty("kinds").GetProperty("Swap").GetInt32()));
        Assert.Equal(2, ru.GetProperty("notCorrectable").GetProperty("NotSentenceStart").GetInt32());

        JsonElement enRu = root.GetProperty("combined")[0];
        Assert.Equal(("en", "ru"), (enRu.GetProperty("from").GetString(), enRu.GetProperty("to").GetString()));
        Assert.Equal(JsonValueKind.Null, enRu.GetProperty("recallPercent").ValueKind); // nothing correctable
        Assert.Equal(JsonValueKind.Null, enRu.GetProperty("wrongFixesPer1k").ValueKind); // no typo token
        Assert.False(enRu.TryGetProperty("language", out _));

        JsonElement clean = root.GetProperty("clean")[0];
        Assert.Equal((1, 2000.0), (clean.GetProperty("typoCorrections").GetInt32(), clean.GetProperty("typoCorrectionsPer10k").GetDouble()));
        Assert.Equal((4, 800.0), (clean.GetProperty("typoHints").GetInt32(), clean.GetProperty("typoHintsPer1k").GetDouble()));
        Assert.Equal((2, 4000.0), (clean.GetProperty("combinedCorrections").GetInt32(), clean.GetProperty("combinedCorrectionsPer10k").GetDouble()));
        Assert.Equal((1, 20_000.0), (clean.GetProperty("spaceCorrections").GetInt32(), clean.GetProperty("spaceCorrectionsPer100k").GetDouble()));
        Assert.Equal((3, 1), (clean.GetProperty("corpusTypoFixes").GetInt32(), clean.GetProperty("corpusTypoHints").GetInt32()));
        Assert.Equal(JsonValueKind.Null, root.GetProperty("inputs").GetProperty("corpusTyposSha256").ValueKind); // no list
    }

    [Fact]
    public void Json_NamesTheCorpusTypoList_ItRanWith()
    {
        EvalReport report = TypoReport() with { Inputs = _inputs with { CorpusTyposSha256 = "dd" } };
        using JsonDocument json = JsonDocument.Parse(ReportWriter.Json(report));

        Assert.Equal("dd", json.RootElement.GetProperty("inputs").GetProperty("corpusTyposSha256").GetString());
        Assert.Contains("corpus typo list `dd`", ReportWriter.Markdown(report), StringComparison.Ordinal);
    }

    [Fact]
    public void Markdown_HasTheTypoTables()
    {
        string md = ReportWriter.Markdown(TypoReport());

        Assert.Contains("| ru typo | 2 | 40 | 8 | 6 | 3 | 50 | 4 | 1 | 125 | 2 | 250 |", md, StringComparison.Ordinal);
        Assert.Contains("| en→ru combined | 0 | 0 | 0 | 0 | 0 | – | 0 | 0 | – | 0 | – |", md, StringComparison.Ordinal);
        Assert.Contains("| ru typo | 5 (62.5 %) | 0 (0 %) | 0 (0 %) | 0 (0 %) | 3 (37.5 %) |", md, StringComparison.Ordinal);
        Assert.Contains("| ru typo | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 2 | 0 |", md, StringComparison.Ordinal); // NotSentenceStart 2, after LeftOutApostrophe (ADR-0042)
        Assert.Contains("| en | 5 | 1 | 2000 | 2 | 4000 | 3 | 4 | 800 | 1 |", md, StringComparison.Ordinal);
        Assert.Contains("| Counter | en clean | ru clean | en→ru | ru typo | en→ru combined |", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_GivesTheRealTypoMode_WithItsSkippedTyposAndNeighbouringKeys()
    {
        using JsonDocument json = JsonDocument.Parse(ReportWriter.Json(TypoReport()));
        JsonElement ru = json.RootElement.GetProperty("realTypo")[0];

        Assert.Equal("ru", ru.GetProperty("language").GetString());
        Assert.Equal((3, 30, 10, 2, 3), (ru.GetProperty("documents").GetInt32(), ru.GetProperty("words").GetInt32(), ru.GetProperty("typoTokens").GetInt32(), ru.GetProperty("skipped").GetInt32(), ru.GetProperty("neighbourKeys").GetInt32()));
        Assert.Equal((50.0, 100.0), (ru.GetProperty("recallPercent").GetDouble(), ru.GetProperty("wrongFixesPer1k").GetDouble()));
        Assert.Equal((6, 4, 0), (ru.GetProperty("kinds").GetProperty("Substitution").GetInt32(), ru.GetProperty("kinds").GetProperty("Deletion").GetInt32(), ru.GetProperty("kinds").GetProperty("Swap").GetInt32()));
        Assert.Equal(2, ru.GetProperty("notCorrectable").GetProperty("Veto").GetInt32());
        Assert.False(json.RootElement.GetProperty("typo")[0].TryGetProperty("skipped", out _)); // synthetic typos skip nothing
    }

    [Fact]
    public void Markdown_HasTheRealTypoTables_AndTheEditKindsOfSyntheticAndRealTyposSideBySide()
    {
        string md = ReportWriter.Markdown(TypoReport());

        Assert.Contains("## Real typos", md, StringComparison.Ordinal);
        Assert.Contains("| ru real typo | 3 | 30 | 10 | 2 | 8 | 4 | 50 | 5 | 1 | 100 | 0 | 0 |", md, StringComparison.Ordinal);
        Assert.Contains("| ru | 62.5 % | 60 % | 0 % | 40 % | 0 % | 0 % | 0 % | 0 % | 37.5 % | 0 % | 3 (50 %) |", md, StringComparison.Ordinal);
        Assert.Contains("| ru real typo | 0 | 0 | 0 | 0 | 2 | 0 | 0 | 0 | 0 |", md, StringComparison.Ordinal); // Veto 2
        Assert.Contains("| Counter | en clean | ru clean | en→ru | ru typo | en→ru combined | ru real typo |", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Markdown_SaysSo_WhereNoRealTypoCorpusRan()
    {
        string md = ReportWriter.Markdown(Report());

        Assert.Contains("## Real typos\n\nNot run.", md, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoRunsOnTheSameInputs_GiveIdenticalReports()
    {
        EvalReport first = new(_inputs, Evaluation.Run(Fixture.Documents, Fixture.Setup()), null, null);
        EvalReport second = new(_inputs, Evaluation.Run(Fixture.Documents, Fixture.Setup()), null, null);

        Assert.Equal(ReportWriter.Json(first), ReportWriter.Json(second));
        Assert.Equal(ReportWriter.Markdown(first), ReportWriter.Markdown(second));
    }

    [Fact]
    public void Histogram_PutsEachDecisionInTheFirstBucketItIsBelow()
    {
        TimeSpan[] durations = [Us(10), Us(25), Us(49.9), Us(300), Us(5000), Us(12000)];

        Assert.Equal(
            [("< 25", 1), ("< 50", 2), ("< 100", 0), ("< 250", 0), ("< 500", 1), ("< 1000", 0), ("< 2500", 0), ("< 5000", 0), ("≥ 5000", 2)],
            ReportWriter.Histogram(durations));
    }

    [Fact]
    public void Quantile_IsTheNearestRank()
    {
        TimeSpan[] durations = [.. Enumerable.Range(1, 100).Select(i => Us(i))];

        Assert.Equal((50.0, 99.0, 100.0), (ReportWriter.Quantile(durations, 0.5), ReportWriter.Quantile(durations, 0.99), ReportWriter.Quantile(durations, 1)));
        Assert.Null(ReportWriter.Quantile([], 0.5));
    }

    [Fact]
    public void Timing_GivesWordsPerSecondAndTheLatency()
    {
        var timing = new EvalTiming();
        timing.ByLanguage["ru"] = (300_000, TimeSpan.FromSeconds(4));
        timing.Decisions.AddRange([Us(40), Us(60)]);

        using JsonDocument json = JsonDocument.Parse(ReportWriter.TimingJson(timing));
        string md = ReportWriter.TimingMarkdown(timing);

        Assert.Equal(75000, json.RootElement.GetProperty("throughput")[0].GetProperty("wordsPerSecond").GetDouble());
        Assert.Equal(2, json.RootElement.GetProperty("decisionLatency").GetProperty("decisions").GetInt32());
        Assert.Contains("| ru | 300,000 | 4.000 | 75000 |", md, StringComparison.Ordinal);
        Assert.Contains("p50 40 µs, p99 60 µs, max 60 µs", md, StringComparison.Ordinal);
    }

    private static TimeSpan Us(double microseconds) => TimeSpan.FromMicroseconds(microseconds);

    /// <summary>
    /// A report with hand-made typo metrics: 8 ru typo tokens, 6 correctable, 3 of them corrected, 2 hints; and 10 real ru
    /// typo tokens, 8 correctable, 4 of them corrected (ticket 088).
    /// </summary>
    private static EvalReport TypoReport()
    {
        CleanMetrics en = new("en") { Documents = 1, Words = 5, FalsePositives = 3, TypoCorrections = 1, CombinedCorrections = 2, SpaceCorrections = 1, CorpusTypoFixes = 3, TypoHints = 4, CorpusTypoHints = 1 };
        CleanMetrics ru = new("ru") { Documents = 2, Words = 10 };
        BrokenMetrics enRu = new("en", "ru") { Words = 10 };
        TypoMetrics typo = new("ru", "ru") { Documents = 2, Words = 40, TypoTokens = 8, Correctable = 6, CorrectableCorrected = 3, Corrected = 4, WrongFixes = 1 };
        typo.Kinds[TypoEditKind.Substitution] = 5;
        typo.Kinds[TypoEditKind.Swap] = 3;
        typo.NotCorrectable[TypoCorrectability.NotSentenceStart] = 2;
        typo.Counters.Add(Counters.TypoHint, 2);
        TypoMetrics combined = new("en", "ru");
        TypoMetrics real = new("ru", "ru") { Documents = 3, Words = 30, TypoTokens = 10, Skipped = 2, NeighbourKeys = 3, Correctable = 8, CorrectableCorrected = 4, Corrected = 5, WrongFixes = 1 };
        real.Kinds[TypoEditKind.Substitution] = 6;
        real.Kinds[TypoEditKind.Deletion] = 4;
        real.NotCorrectable[TypoCorrectability.Veto] = 2;
        return new EvalReport(_inputs, new CorpusResult([en, ru], [enRu], new EvalTiming(), [typo], [combined]) { RealTypo = [real] }, null, null);
    }

    private static EvalReport Report() => new(
        _inputs,
        Evaluation.Run(Fixture.Documents, Fixture.Setup()),
        Golden: null,
        Regression: new GoldenResult(2, [new GoldenDifference("r.tsv", 7, "x/y", "text \"a\"", "text \"b|c\"")]));
}
