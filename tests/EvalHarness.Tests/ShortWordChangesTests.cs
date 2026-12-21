using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The short words a run changed (ADR-0048, ticket 037): a token of 1–2 keys, which only the retroactive pair changes, is
/// counted by its own text and the text it became, per clean language and per direction, so that each short word's pair
/// conversions can be told right or wrong.
/// </summary>
public sealed class ShortWordChangesTests
{
    private static readonly TestLexicons _lexicons = new(("en", ["hello", "i"]), ("ru", ["я", "привет"])) { FrequencyClass = 10 };

    [Fact]
    public void ThePairsShortWords_AreCountedByTheirOwnTextAndWhatTheyBecame_InEveryDirection()
    {
        CorpusDocument[] documents = [new("ru", "я привет"), new("en", "i hello")];
        var setup = new EvalSetup([Layouts.Us, Layouts.Russian], _lexicons, Recording.Thresholds, EvalSet.Pair);

        CorpusResult result = Evaluation.Run(documents, setup);

        Assert.Equal([(new ShortWordChange("я", "я"), 1)], Changes(result.Broken.Single(broken => broken.From == "en")));
        Assert.Equal([(new ShortWordChange("i", "i"), 1)], Changes(result.Broken.Single(broken => broken.From == "ru")));
        Assert.All(result.Clean, clean => Assert.Empty(clean.ShortWordChanges));
    }

    [Fact]
    public void WithoutThePair_NoShortWordChanges()
    {
        CorpusDocument[] documents = [new("ru", "я привет"), new("en", "i hello")];
        var setup = new EvalSetup([Layouts.Us, Layouts.Russian], _lexicons, Recording.Thresholds);

        CorpusResult result = Evaluation.Run(documents, setup);

        Assert.All(result.Broken, broken => Assert.Empty(broken.ShortWordChanges));
    }

    [Fact]
    public void TheReport_ListsEachDirectionsShortWords_RightAndWrong()
    {
        var broken = new BrokenMetrics("en", "ru");
        broken.ShortWordChanges[new ShortWordChange("я", "я")] = 3;
        broken.ShortWordChanges[new ShortWordChange("в", "и")] = 1;
        var clean = new CleanMetrics("en");
        clean.ShortWordChanges[new ShortWordChange("b", "и")] = 1;

        string md = ReportWriter.ShortWords([clean], [broken]);

        Assert.Contains("| en→ru | 4 | 3 | 1 |", md, StringComparison.Ordinal);
        Assert.Contains("| en→ru | я | я | 3 | yes |", md, StringComparison.Ordinal);
        Assert.Contains("| en→ru | в | и | 1 | no |", md, StringComparison.Ordinal);
        Assert.Contains("| en clean | b | и | 1 | no |", md, StringComparison.Ordinal);
    }

    private static (ShortWordChange, int)[] Changes(BrokenMetrics broken) =>
        [.. broken.ShortWordChanges.Select(pair => (pair.Key, pair.Value))];
}
