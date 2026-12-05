using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.Golden;

namespace EvalHarness.Tests;

public sealed class GoldenRegressionTests
{
    private static readonly string _regression = Path.Combine(AppContext.BaseDirectory, "Fixtures", "regression");

    [Fact]
    public void TheCasesThatEndOtherwise_AreListedWithTheirFileLineAndOutcomes()
    {
        GoldenResult result = GoldenRegression.Run(GoldenRegression.ReadDirectory(_regression), GoldenRegression.OnPacks(Fixture.Lexicons(), Fixture.Thresholds));

        Assert.Equal(4, result.Cases);
        GoldenDifference difference = Assert.Single(result.Differences);
        Assert.Equal(
            new GoldenDifference("cases.tsv", 4, "report/hello-wrong", "text \"руддщ␣\", layout 00000419, reason Applied", "text \"hello␣\", layout 00000409, reason NoAction(Veto)"),
            difference);
    }

    [Fact]
    public void TheGoldenSuite_RunsOnOtherPacks_AndListsWhatTheyDecideOtherwise()
    {
        IReadOnlyList<GoldenCase> suite = GoldenRegression.ReadFile(Path.Combine(AppContext.BaseDirectory, "golden", "golden-pairs.tsv"));

        GoldenResult result = GoldenRegression.Run(suite, GoldenRegression.OnPacks(Fixture.Lexicons(), Fixture.Thresholds));

        Assert.Equal(suite.Count, result.Cases);
        Assert.NotEmpty(result.Differences); // the fixture of these tests lacks most of the suite's words
        Assert.DoesNotContain(result.Differences, difference => difference.Id == "en-ru/ghbdtn");
        Assert.All(result.Differences, difference => Assert.Equal("golden-pairs.tsv", difference.File));
    }

    [Fact]
    public void ACaseThatCannotRun_IsListedAsAnError()
    {
        GoldenCase broken = GoldenCase.Parse(
            [GoldenCase.Header, "x/fault\tghbdtn\t00000409\tfault=disk\tspace\tпривет␣\t00000419\tApplied"],
            "x.tsv")[0];

        GoldenResult result = GoldenRegression.Run([broken], GoldenRegression.OnPacks(Fixture.Lexicons(), Fixture.Thresholds));

        Assert.Equal("error FormatException", Assert.Single(result.Differences).Actual);
    }
}
