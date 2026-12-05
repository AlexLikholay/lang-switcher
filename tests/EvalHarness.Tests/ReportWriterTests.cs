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

    private static EvalReport Report() => new(
        _inputs,
        Evaluation.Run(Fixture.Documents, Fixture.Setup()),
        Golden: null,
        Regression: new GoldenResult(2, [new GoldenDifference("r.tsv", 7, "x/y", "text \"a\"", "text \"b|c\"")]));
}
