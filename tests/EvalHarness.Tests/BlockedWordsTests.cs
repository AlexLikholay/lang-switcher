using EvalHarness.Tests.Support;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The words of every length the current layout's lexicon blocks (ticket 123): found by walking the target language's
/// lexicon, with the lead of the scores, the blocker's clean tokens and what a conversion wins back by position.
/// </summary>
public sealed class BlockedWordsTests : IDisposable
{
    private static readonly Dictionary<string, string[]> _words = new(StringComparer.Ordinal)
    {
        ["en"] = ["tot", "db", "Lt", "elm", "here", "hello", "YT"],
        ["ru"] = ["еще", "вид", "не", "руку", "привет"],
        ["uk"] = ["ви", "де", "будь"],
    };

    private readonly string _directory = Directory.CreateTempSubdirectory("eval-blocked-words-").FullName;

    [Fact]
    public void AWordWhoseKeysTypeAWordOfTheOtherScript_IsBlocked_InTheCasesTheLexiconHolds()
    {
        string[] blocked = [.. Measure([]).Where(row => row.Layout == "en").Select(row => $"{row.Language} {row.Word} {row.AsTyped}")];

        // `Lt` keeps `Де`, not `де`; `YT` keeps neither `не` nor `Не`; the comma key's letter is split off `,elm`.
        Assert.Equal(
            ["ru Еще Tot", "ru Руку Here", "ru еще tot", "ru руку here", "uk Будь <elm", "uk Ви Db", "uk Де Lt", "uk будь ,elm", "uk ви db"],
            blocked.Order(StringComparer.Ordinal));
        Assert.Equal("elm", Row(Measure([]), "uk", "будь").Blocker);
    }

    [Fact]
    public void TheOtherDirection_IsMeasuredToo_AndPairsOfOneScriptAreNot()
    {
        IReadOnlyList<BlockedWord> rows = Measure([]);

        // A word of Russian only is kept on the Ukrainian layout too (ADR-0036).
        Assert.Equal(["ru"], rows.Single(row => row.Direction == "uk→en" && row.Word == "tot").BlockedBy);
        Assert.Equal(["ru"], rows.Single(row => row.Direction == "ru→en" && row.Word == "tot").BlockedBy);
        Assert.Equal(
            ["ru→en Db", "ru→en Here", "ru→en Lt", "ru→en Tot", "ru→en db", "ru→en here", "ru→en tot"],
            rows.Where(row => row.Layout == "ru").Select(row => $"{row.Direction} {row.Word}").Order(StringComparer.Ordinal));
        Assert.DoesNotContain(rows, row => row.Direction is "ru→uk" or "uk→ru");
    }

    [Fact]
    public void TheLead_IsTheWordsScoreLessTheBlockers_WithoutContext()
    {
        BlockedWord row = Row(Measure([]), "uk", "ви");

        // Class 22 and −2 per symbol against class 9 and −4 per symbol, the character model weighed 2.
        Assert.Equal((22, 9), (row.FrequencyClass, row.BlockerClass));
        Assert.Equal(22 - 9 + (2 * (-2.0 + 4.0)), row.Lead, 6);
    }

    [Fact]
    public void ABlockerOfTwoLanguages_IsWeighedByItsBestReading()
    {
        TestLexicons lexicons = new TestLexicons(("en", ["the"]), ("ru", ["еру"]), ("uk", ["еру"])).WithClass("en", "the", 25).WithClass("ru", "еру", 7).WithClass("uk", "еру", 12);
        Dictionary<string, IEnumerable<string>> forms = new(StringComparer.Ordinal) { ["en"] = ["the"], ["ru"] = ["еру"], ["uk"] = ["еру"] };

        IReadOnlyList<BlockedWord> rows = BlockedWords.Measure([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, forms, new ScoringWeights(1, 2, 6, 10), [], []);

        BlockedWord onRussian = rows.Single(row => row.Direction == "ru→en" && row.Word == "the");
        Assert.Equal(["ru", "uk"], onRussian.BlockedBy);
        Assert.Equal((12, 13.0), (onRussian.BlockerClass, onRussian.Lead));
        Assert.Equal(["uk", "ru"], rows.Single(row => row.Direction == "uk→en" && row.Word == "the").BlockedBy);
    }

    [Fact]
    public void CleanAndWonBackTokens_AreCountedByPosition_InTheirCase_PunctuationAside()
    {
        IReadOnlyList<BlockedWord> rows = Measure(
            [new("en", "tot (tot) ok. tot Tot"), new("uk", "ви тут. ви і Ви, ви!")]);

        Assert.Equal(new PositionCounts(1, 1, 1), Row(rows, "ru", "еще").Clean);
        Assert.Equal(new PositionCounts(0, 0, 1), Row(rows, "ru", "Еще").Clean);
        Assert.Equal(new PositionCounts(1, 1, 1), Row(rows, "uk", "ви").WinsBack);
        Assert.Equal(new PositionCounts(0, 0, 1), Row(rows, "uk", "Ви").WinsBack);
    }

    [Fact]
    public void AnAuthoredDocument_IsCleanText_AndWinsNothingBack()
    {
        IReadOnlyList<BlockedWord> rows = Measure([], [new("en", "the db is down"), new("uk", "ви тут")]);

        Assert.Equal(new PositionCounts(0, 0, 1), Row(rows, "uk", "ви").Clean);
        Assert.Equal(0, Row(rows, "uk", "ви").WinsBack.Total);
    }

    [Fact]
    public void TheMarkdown_ListsWhatWinsFiveBack_AndTheOtherCommonWords_TheTsvEveryRow()
    {
        BlockedWord[] rows =
        [
            new("uk", "ви", 22, "en", "db", "db", ["en"], 9, 20.64, new(1, 0, 2), new(3, 1, 1)),
            new("uk", "гра", 13, "en", "uhf", "uhf", ["en"], 8, 12.5, default, new(4, 0, 0)),
            new("uk", "рідке", 12, "en", "hslrt", "hslrt", ["en"], 8, 2, default, new(0, 0, 4)),
        ];

        string md = BlockedWordsWriter.Markdown(rows);
        string[] tsv = BlockedWordsWriter.Tsv(rows).TrimEnd('\n').Split('\n');

        Assert.Contains("3 blocked words; 1 win back 5 tokens or more, 5 in all; 1 others", md, StringComparison.Ordinal);
        Assert.Contains("| ви | db | en | 22, 9 | 20.6 | 1 / 0 / 2 | 3 / 1 / 1 |", md, StringComparison.Ordinal);
        Assert.Contains("| гра |", md, StringComparison.Ordinal);
        Assert.DoesNotContain("рідке", md, StringComparison.Ordinal);
        Assert.Equal(4, tsv.Length);
        Assert.Equal("en→uk\tви\t22\tdb\tdb\ten\t9\t20.6\t1\t0\t2\t3\t1\t1", tsv[1]);
    }

    [Fact]
    public void TheCommand_ReadsEveryFormOfThePacks_AndWritesBothReports()
    {
        string packs = Directory.CreateDirectory(Path.Combine(_directory, "packs")).FullName;
        FixturePacks.Write(packs);
        Directory.CreateDirectory(Path.Combine(_directory, "corpus", "ru"));
        File.WriteAllText(Path.Combine(_directory, "corpus", "ru", "a.txt"), "вын вын\n");
        string thresholds = Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json");
        string outDirectory = Path.Combine(_directory, "out");

        Assert.Equal(0, Cli.Run(["blocked-words", "--corpus", Path.Combine(_directory, "corpus"), "--packs", packs, "--thresholds", thresholds, "--out", outDirectory], TextWriter.Null, TextWriter.Null));
        Assert.Equal(2, Cli.Run(["blocked-words", "--corpus", packs], TextWriter.Null, TextWriter.Null));

        // No fixture word of one script is typed as one of the other, so only the header is written.
        Assert.StartsWith("direction\tword", File.ReadAllText(Path.Combine(outDirectory, "blocked-words.tsv")), StringComparison.Ordinal);
        Assert.StartsWith("# Words the current layout's lexicon blocks", File.ReadAllText(Path.Combine(outDirectory, "blocked-words.md")), StringComparison.Ordinal);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static IReadOnlyList<BlockedWord> Measure(CorpusDocument[] corpus, CorpusDocument[]? authored = null)
    {
        TestLexicons lexicons = new TestLexicons([.. _words.Select(language => (language.Key, language.Value))]) { UnlistedPerSymbol = -4 }
            .WithClass("uk", "ви", 22)
            .WithLogProb("uk", "ви", -6)
            .WithClass("en", "db", 9);
        return BlockedWords.Measure(
            [Layouts.Us, Layouts.Russian, Layouts.Ukrainian],
            lexicons,
            _words.ToDictionary(language => language.Key, language => language.Value.AsEnumerable(), StringComparer.Ordinal),
            new ScoringWeights(1, 2, 6, 10),
            corpus,
            authored ?? []);
    }

    private static BlockedWord Row(IReadOnlyList<BlockedWord> rows, string language, string word) =>
        rows.Single(row => row.Language == language && row.Word == word && row.Layout == (language == "en" ? "ru" : "en"));
}
