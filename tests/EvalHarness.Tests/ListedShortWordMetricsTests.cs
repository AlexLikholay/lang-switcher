using System.Text.Json;
using EvalHarness.Tests.Support;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness.Tests;

/// <summary>
/// The listed short words of a run (ADR-0049, ticket 039): a conversion of a listed short word in clean text is a false
/// positive of its own (<see cref="CleanMetrics.ShortWordConversions"/>, gated at 1 per 100,000 words), and in broken text
/// each wrong-layout occurrence of a word its target pack lists for the layout typed in counts toward its recall per
/// direction. ru lists <c>на</c> from en; the replay and the calibration decide such tokens with <c>short.verified</c>.
/// </summary>
public sealed class ListedShortWordMetricsTests
{
    private static TestLexicons Lexicons() =>
        new TestLexicons(("en", ["hello"]), ("ru", ["на", "привет"])) { FrequencyClass = 10 }.WithShortWord("ru", "на", "en");

    private static readonly CorpusDocument[] _documents = [new("ru", "на привет"), new("en", "hello yf hello")];

    [Fact]
    public void BrokenText_CountsTheListedWordsTypedInTheWrongLayout_AndThoseCorrected()
    {
        CorpusResult result = Evaluation.Run(_documents, new EvalSetup([Layouts.Us, Layouts.Russian], Lexicons(), Recording.Thresholds));

        BrokenMetrics enRu = result.Broken.Single(broken => broken.From == "en");
        Assert.Equal((1, 1), (enRu.ListedShortWords, enRu.ListedShortWordsCorrected));
        Assert.Equal([(new ShortWordChange("на", "на"), 1)], enRu.ShortWordChanges.Select(pair => (pair.Key, pair.Value)));
        BrokenMetrics ruEn = result.Broken.Single(broken => broken.From == "ru");
        Assert.Equal((0, 0), (ruEn.ListedShortWords, ruEn.ListedShortWordsCorrected));
    }

    [Fact]
    public void CleanText_CountsAListedWordsConversion_AsAShortWordConversion_AndAFalsePositive()
    {
        // `yf` in English text is no English word here: na converts, a false positive of the listed short words.
        CorpusResult result = Evaluation.Run(_documents, new EvalSetup([Layouts.Us, Layouts.Russian], Lexicons(), Recording.Thresholds));

        CleanMetrics en = result.Clean.Single(clean => clean.Language == "en");
        Assert.Equal((1, 1), (en.ShortWordConversions, en.FalsePositives));
        Assert.Equal(0, result.Clean.Single(clean => clean.Language == "ru").ShortWordConversions);
    }

    [Fact]
    public void CleanText_CountsASentenceStartWordsConversionToo_AndTheReplayDecidesItAsTheEngineDid()
    {
        // ADR-0056: `vs` first in an English document is a false positive of the short words, gated with them; the second stays.
        TestLexicons lexicons = new TestLexicons(("en", ["hello", "vs"]), ("ru", ["мы", "привет"])).WithClass("ru", "мы", 20).WithSentenceStartWord("ru", "мы", "en");
        CorpusDocument[] documents = [new("en", "vs hello vs"), new("ru", "мы привет")];

        CorpusResult result = Evaluation.Run(documents, new EvalSetup([Layouts.Us, Layouts.Russian], lexicons, Recording.Thresholds));

        CleanMetrics en = result.Clean.Single(clean => clean.Language == "en");
        Assert.Equal((1, 1), (en.ShortWordConversions, en.FalsePositives));
        Assert.Equal(0, Replay.Mismatches(Recording.Record(documents, [], [Layouts.Us, Layouts.Russian], lexicons), Recording.Thresholds));
    }

    [Fact]
    public void TheReplay_DecidesAPreferredTwinAsTheEngineDid_FromEitherLayout()
    {
        // ADR-0063: `добрій` gives way first in a Ukrainian document, and stays in the middle, where it labels the history; that label keeps the one after the full stop (ADR-0078).
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["добрый", "день"]), ("uk", ["добрій", "день"]))
            .WithClass("ru", "добрый", 16).WithClass("uk", "добрій", 9).WithPreferredTwin("ru", "добрый", "en", "uk");
        CorpusDocument[] documents = [new("uk", "добрій день"), new("uk", "день добрій. добрій день"), new("ru", "добрый день добрый")];
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        CorpusResult result = Evaluation.Run(documents, new EvalSetup(installed, lexicons, Recording.Thresholds));
        RecordedCorpus corpus = Recording.Record(documents, [], installed, lexicons);

        Assert.Equal(1, result.Clean.Single(clean => clean.Language == "uk").FalsePositives);
        Assert.Equal(0, Replay.Mismatches(corpus, Recording.Thresholds));

        // It leads by 7. The Margin decides, whatever the Act.
        Assert.Equal(1, Replay.Run(corpus, With(new ThresholdSet(1_000, 7))).FalsePositives.Sum());
        Assert.Equal(0, Replay.Run(corpus, With(new ThresholdSet(1_000, 7.5))).FalsePositives.Sum());
        Assert.Equal(0, Replay.Run(corpus, With(new ThresholdSet(double.Epsilon, 1_000))).FalsePositives.Sum());

        static ReplayParams With(ThresholdSet set) => new(Recording.Thresholds.Weights, set, set);
    }

    [Fact]
    public void TheReplay_DecidesAListedWordOverAWordOfTheCurrentLanguage_AsTheEngineDid()
    {
        // ADR-0063, decision 4: `Lt` first in an English document gives way to the listed `Де`; in its middle it stays.
        TestLexicons lexicons = new TestLexicons(("en", ["hello", "Lt"]), ("uk", ["де", "привіт"])).WithClass("uk", "де", 20).WithShortWord("uk", "де", "en");
        CorpusDocument[] documents = [new("en", "Lt hello Lt"), new("uk", "Де привіт")];
        LayoutInfo[] installed = [Layouts.Us, Layouts.Ukrainian];

        CorpusResult result = Evaluation.Run(documents, new EvalSetup(installed, lexicons, Recording.Thresholds));

        CleanMetrics en = result.Clean.Single(clean => clean.Language == "en");
        Assert.Equal((1, 1), (en.ShortWordConversions, en.FalsePositives));
        Assert.Equal(0, Replay.Mismatches(Recording.Record(documents, [], installed, lexicons), Recording.Thresholds));
    }

    [Fact]
    public void AListedWordOfOneLetter_IsCountedLikeAnyOther_AndTheReplayDecidesItAsTheEngineDid()
    {
        // ADR-0081: the engine decides the tokens of one key that the gate holds, `ы` here, and no other; after a Russian word `ы` stays.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["дом", "в"]), ("uk", ["і", "в", "тато"])) { FrequencyClass = 10 }.WithShortWord("uk", "і", "ru");
        CorpusDocument[] documents = [new("uk", "і тато в"), new("ru", "ы в дом ы")];
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        CorpusResult result = Evaluation.Run(documents, new EvalSetup(installed, lexicons, Recording.Thresholds));
        RecordedCorpus corpus = Recording.Record(documents, [], installed, lexicons);

        BrokenMetrics ruUk = result.Broken.Single(broken => broken.From == "ru" && broken.To == "uk");
        Assert.Equal((1, 1), (ruUk.ListedShortWords, ruUk.ListedShortWordsCorrected));
        CleanMetrics ru = result.Clean.Single(clean => clean.Language == "ru");
        Assert.Equal((1, 1), (ru.ShortWordConversions, ru.FalsePositives));
        Assert.Equal(0, Replay.Mismatches(corpus, Recording.Thresholds));
        Assert.Equal(1, Replay.Run(corpus, Calibrator.ReplayParamsOf(Recording.Thresholds)).ShortFalsePositives.Sum());
    }

    [Fact]
    public void TheReport_GivesTheShortWordConversions_AndTheListedWordsRecall()
    {
        CorpusResult result = Evaluation.Run(_documents, new EvalSetup([Layouts.Us, Layouts.Russian], Lexicons(), Recording.Thresholds));

        using JsonDocument json = JsonDocument.Parse(ReportWriter.Json(Report(result)));

        JsonElement en = json.RootElement.GetProperty("clean").EnumerateArray().Single(clean => clean.GetProperty("language").GetString() == "en");
        Assert.Equal(1, en.GetProperty("shortWordConversions").GetInt32());
        Assert.True(en.GetProperty("shortWordConversionsPer100k").GetDouble() > 0);
        JsonElement enRu = json.RootElement.GetProperty("broken").EnumerateArray().Single(broken => broken.GetProperty("from").GetString() == "en");
        Assert.Equal((1, 1, 100.0), (enRu.GetProperty("listedShortWords").GetInt32(), enRu.GetProperty("listedShortWordsCorrected").GetInt32(), enRu.GetProperty("listedShortWordRecallPercent").GetDouble()));
    }

    [Fact]
    public void TheReplay_DecidesTheListedWordsWithTheShortSet_AsTheEngineDid()
    {
        RecordedCorpus corpus = Recording.Record(_documents, [], [Layouts.Us, Layouts.Russian], Lexicons());

        Assert.Equal(0, Replay.Mismatches(corpus, Recording.Thresholds));
        Thresholds strict = Recording.Thresholds.WithShortVerified(new ThresholdSet(1_000, 1_000));
        ReplayMetrics lowest = Replay.Run(corpus, Calibrator.ReplayParamsOf(Recording.Thresholds));
        ReplayMetrics high = Replay.Run(corpus, Calibrator.ReplayParamsOf(strict));
        Assert.Equal((1, 1), (lowest.ShortCorrected.Sum(), lowest.ShortFalsePositives.Sum()));
        Assert.Equal((0, 0), (high.ShortCorrected.Sum(), high.ShortFalsePositives.Sum()));
    }

    [Fact]
    public void TheShortSetsSearch_KeepsItsTarget_AndIsNeverBelowNormalVerified()
    {
        RecordedCorpus corpus = Recording.Record(_documents, [], [Layouts.Us, Layouts.Russian], Lexicons());
        Thresholds thresholds = Recording.Thresholds;

        SearchResult result = Calibrator.SearchShort(corpus, ThresholdGrid.Default, thresholds);

        // The one listed word in clean text is a false positive at any set that converts the broken one: none is feasible
        // under 1 per 100,000 of 3 clean words, so the search keeps the excess least, converting neither.
        Assert.True(result.Set.Act >= thresholds.NormalVerified.Act && result.Set.Margin >= thresholds.NormalVerified.Margin);
        Assert.Equal(0, result.Metrics.ShortFalsePositives.Sum());
    }

    private static EvalReport Report(CorpusResult result) =>
        new(new EvalInputs(CorpusSplit.Gate, [("en", "aa"), ("ru", "bb")], "cc"), result, Golden: null, Regression: null);
}
