using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core;

namespace EvalHarness.Tests;

/// <summary>
/// The space-slip mode of a run (ADR-0076, ticket 131) on the fixture lexicon, and what a moved Space counts in clean text: Spaces between `привет` and `как` or `мир` typed one key
/// early or late. The words' classes (15) lead what they become by far more than the fixture's <c>space.auto</c> asks for.
/// </summary>
public sealed class SpaceSlipModeTests
{
    private static readonly CorpusDocument[] _documents =
        [.. Enumerable.Range(0, 12).Select(i => new CorpusDocument("ru", string.Join(' ', Enumerable.Repeat("привет как мир", 8)) + $" {i}"))];

    private static readonly Lazy<IReadOnlyList<SpaceSlipMetrics>> _runs = new(() => SpaceSlipMode.Run(_documents, Fixture.Setup()));

    private static readonly CorpusDocument[] _slipInCleanText = [new("ru", "мир приве ткак это")];

    [Fact]
    public void EachLayout_GetsTheSameSlips_EarlyAndLateInTurn()
    {
        // The Ukrainian layout types these letters alike: the slips are the Russian layout's own there.
        Assert.Equal([("en", "ru"), ("ru", "ru")], _runs.Value.Select(run => (run.From, run.To)));
        SpaceSlipMetrics own = _runs.Value[1];

        // `привет` stands beside another word twice in every three pairs, 15 times in a document's 24 words; a pair ends before the next begins.
        Assert.True(own.Slips > 10, $"Only {own.Slips} slips.");
        Assert.InRange(own.Early - own.Late, -1, 1);
        Assert.Equal(own.Slips, _runs.Value[0].Slips);
    }

    [Fact]
    public void TheEngine_MovesTheSpacesOfTheirOwnLayout()
    {
        SpaceSlipMetrics own = _runs.Value[1];

        Assert.Equal((own.Early, own.Late, 0), (own.EarlyCorrected, own.LateCorrected, own.WrongFixes));
    }

    [Fact]
    public void WhereNoScoreReachesTheSet_NoneIsCorrected()
    {
        Thresholds fixture = Fixture.Thresholds;
        EvalSetup setup = Fixture.Setup() with
        {
            Thresholds = new Thresholds(
                fixture.Weights, fixture.NormalVerified, fixture.NormalUnverified, fixture.StrictVerified, fixture.StrictUnverified, fixture.Pair, fixture.Typo, fixture.Combined),
        };

        Assert.All(SpaceSlipMode.Run(_documents, setup), run => Assert.Equal((0, 0, 0), (run.EarlyCorrected, run.LateCorrected, run.WrongFixes)));
    }

    [Fact]
    public void AMovedSpaceOfCleanText_IsTwoFalsePositives_AndOneCorrection_UnlessItIsListed()
    {
        CleanMetrics without = Evaluation.Run(_slipInCleanText, Fixture.Setup()).Clean.Single();
        CorpusTypoList list = CorpusTypoList.Parse(new Dictionary<string, string>(StringComparer.Ordinal) { ["ru"] = "приве ткак\tпривет как\n" });
        CleanMetrics with = Evaluation.Run(_slipInCleanText, Fixture.Setup() with { CorpusTypos = list }).Clean.Single();

        Assert.Equal((2, 1, 0, 0), (without.FalsePositives, without.SpaceCorrections, without.TypoCorrections, without.CorpusTypoFixes));
        Assert.Equal((0, 0, 0, 1), (with.FalsePositives, with.SpaceCorrections, with.TypoCorrections, with.CorpusTypoFixes));
    }

    [Fact]
    public void TheReport_GivesTheSlips_WhereAsked()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        var plain = new EvalReport(inputs, Evaluation.Run(_documents, Fixture.Setup()), null, null);
        var slipped = new EvalReport(inputs, Evaluation.Run(_documents, Fixture.Setup(), spaceSlips: true), null, null);

        Assert.Empty(JsonNode.Parse(ReportWriter.Json(plain))!["spaceSlips"]!.AsArray());
        JsonNode ru = JsonNode.Parse(ReportWriter.Json(slipped))!["spaceSlips"]!.AsArray().Single(run => (string?)run!["from"] == "ru")!;
        SpaceSlipMetrics own = _runs.Value[1];
        Assert.Equal((own.Early, own.LateCorrected, own.Slips, 0), ((int)ru["early"]!, (int)ru["lateCorrected"]!, (int)ru["slips"]!, (int)ru["wrongFixes"]!));
        Assert.DoesNotContain("## A Space one key early or late", ReportWriter.Markdown(plain), StringComparison.Ordinal);
        Assert.Contains("## A Space one key early or late", ReportWriter.Markdown(slipped), StringComparison.Ordinal);
    }
}
