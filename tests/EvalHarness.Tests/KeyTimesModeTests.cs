using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The key-time mode of a run (ADR-0075, ticket 129) on the fixture lexicon: typos with an extra neighbouring letter, typed without key times and with the two
/// keys together. Every typo of привет has an Evidence of 18.5 less its edit term's; the auto sets ask for 20, which only the sign's 5 reach.
/// </summary>
public sealed class KeyTimesModeTests
{
    private static readonly CorpusDocument[] _documents =
        [.. Enumerable.Range(0, 24).Select(i => new CorpusDocument("ru", string.Join(' ', Enumerable.Repeat("привет как мир", 6)) + $" {i}"))];

    private static readonly Lazy<IReadOnlyList<KeyTimeMetrics>> _runs = new(() => KeyTimesMode.Run(_documents, Setup(together: 5)));

    private static EvalSetup Setup(double together)
    {
        Thresholds fixture = Fixture.Thresholds;
        var sets = new TypoThresholdSets(new(5, 1), new(20, 1), new(20, 1));
        return Fixture.Setup() with
        {
            Thresholds = new Thresholds(
                fixture.Weights with { Together = together }, fixture.NormalVerified, fixture.NormalUnverified, fixture.StrictVerified, fixture.StrictUnverified, fixture.Pair, sets, sets),
        };
    }

    [Fact]
    public void TheDocuments_AreTypedInEachLayout_AndTheGeneratorsExtraLettersCounted()
    {
        var generator = new TypoGenerator(Layouts.Russian, Fixture.Setup().Installed, Fixture.Lexicons());
        int extra = _documents.Sum(document => generator.Generate(document.Text, Corpus.Tokens(document.Text)).Count(typo => typo.Edit.Kind == TypoEditKind.Insertion));

        Assert.Equal([("en", "ru"), ("ru", "ru"), ("uk", "ru")], _runs.Value.Select(run => (run.From, run.To)));
        Assert.True(extra > 0, "No extra letter among the typos.");
        Assert.Equal(extra, _runs.Value[1].Extra);
        Assert.True(_runs.Value[1].Correctable > _runs.Value[1].ExtraCorrectable, "The other kinds of typos count as correctable too.");
    }

    [Theory]
    [InlineData(0)] // Typed on US: a combined correction.
    [InlineData(1)]
    public void OnlyTheKeysPressedTogether_BringTheCorrection(int run)
    {
        KeyTimeMetrics metrics = _runs.Value[run];

        Assert.True(metrics.ExtraCorrectable > 0, "No correctable extra letter.");
        Assert.Equal((0, metrics.ExtraCorrectable), (metrics.Corrected, metrics.CorrectedTogether));
        Assert.Equal((0, 0), (metrics.WrongFixes, metrics.WrongFixesTogether));
        Assert.Equal(42.0 * metrics.ExtraCorrectable / metrics.Correctable, metrics.GainPoints!.Value, precision: 9);
    }

    [Fact]
    public void WithoutTheWeight_TheTimesChangeNothing() =>
        Assert.All(KeyTimesMode.Run(_documents, Setup(together: 0)), metrics => Assert.Equal(metrics.Corrected, metrics.CorrectedTogether));

    [Fact]
    public void TheReport_GivesTheKeyTimes_AndTheOtherModesAreTheSame()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        var plain = new EvalReport(inputs, Evaluation.Run(_documents, Setup(together: 5)), null, null);
        var timed = new EvalReport(inputs, Evaluation.Run(_documents, Setup(together: 5), keyTimes: true), null, null);
        JsonObject without = JsonNode.Parse(ReportWriter.Json(plain))!.AsObject();
        JsonObject with = JsonNode.Parse(ReportWriter.Json(timed))!.AsObject();

        Assert.Empty(without["keyTimes"]!.AsArray());
        JsonNode ru = with["keyTimes"]!.AsArray().Single(run => (string?)run!["from"] == "ru")!;
        Assert.Equal((_runs.Value[1].Extra, _runs.Value[1].CorrectedTogether), ((int)ru["extra"]!, (int)ru["correctedTogether"]!));
        without.Remove("keyTimes");
        with.Remove("keyTimes");
        Assert.Equal(without.ToJsonString(), with.ToJsonString());

        Assert.DoesNotContain("## Keys pressed together", ReportWriter.Markdown(plain), StringComparison.Ordinal);
        Assert.Contains("## Keys pressed together", ReportWriter.Markdown(timed), StringComparison.Ordinal);
    }
}
