using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// Short words measured for conversion on their own (ticket 038): each word of 1–2 letters of each pack, rendered in each
/// other installed layout, with whether the rendering is a word of an enabled language, how often it stands in clean text
/// (each a false positive of a conversion) and how often the word is typed in the wrong layout (what a conversion wins back).
/// </summary>
public sealed class ShortWordsTests : IDisposable
{
    private static readonly TestLexicons _lexicons = new TestLexicons(
            ("en", ["ok", "vs", "i", "hello"]),
            ("ru", ["мы", "да", "он", "бы", "я", "привет"]))
        .WithClass("ru", "мы", 22)
        .WithClass("en", "ok", 18);

    private static readonly CorpusDocument[] _corpus =
    [
        new("en", "Team A vs team B, ok."),
        new("en", "VS (vs) is ,s and s."),
        new("ru", "Мы дома, мы тут."),
        new("ru", "Да, он пришёл бы."),
    ];

    private static readonly CorpusDocument[] _authored = [new("en", "lf ok")];

    private readonly string _directory = Directory.CreateTempSubdirectory("eval-short-words-").FullName;

    [Fact]
    public void EachShortWordOfEachPack_IsRenderedInEachOtherLayout_LongerWordsAreNot()
    {
        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], _lexicons, _corpus, _authored);

        string[] expected = ["en i→ш", "en ok→щл", "en vs→мы", "ru бы→,s", "ru да→lf", "ru мы→vs", "ru он→jy", "ru я→z"];
        Assert.Equal(expected.Order(StringComparer.Ordinal), rows.Select(row => $"{row.Language} {row.Word}→{row.Rendering}").Order(StringComparer.Ordinal));
        Assert.All(rows, row => Assert.NotEqual(row.Language, row.Layout));
    }

    [Fact]
    public void TheWordsClass_AndWhetherItsRenderingIsAWord_AreReported()
    {
        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], _lexicons, _corpus, _authored);

        ShortWordRendering my = Row(rows, "ru", "мы");
        Assert.Equal(22, my.FrequencyClass);
        Assert.Equal("en", my.Layout);
        Assert.Equal(["en"], my.WordOf);
        Assert.Empty(Row(rows, "ru", "он").WordOf);
        Assert.Equal(18, Row(rows, "en", "ok").FrequencyClass);
    }

    [Fact]
    public void AWordTheLexiconHoldsInUpperCaseOnly_IsListedInThatForm_AndARenderingInThatForm_IsAWord()
    {
        var lexicons = new TestLexicons(("en", ["OK", "VS"]), ("ru", ["мы"]));

        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], lexicons, [], []);

        Assert.Equal("щл", Row(rows, "en", "OK").Rendering);
        Assert.Equal(["en"], Row(rows, "ru", "мы").WordOf);
    }

    [Fact]
    public void ARenderingsCleanOccurrences_AreCountedPerCorpus_WithoutRegardToCase_PunctuationAroundItAside()
    {
        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], _lexicons, _corpus, _authored);

        // `vs`, `VS` and `(vs)`: three tokens of the en corpus.
        Assert.Equal([new CleanCount("en", 3)], Row(rows, "ru", "мы").Clean);
        Assert.Equal([new CleanCount("authored en", 1)], Row(rows, "ru", "да").Clean);
        Assert.Empty(Row(rows, "ru", "он").Clean);
    }

    [Fact]
    public void ARenderingWithAPunctuationKey_IsCountedWithIt_NotAsItsLetterAlone()
    {
        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], _lexicons, _corpus, _authored);

        // `,s` once; the lone `s` and the `s.` are no `,s`.
        Assert.Equal([new CleanCount("en", 1)], Row(rows, "ru", "бы").Clean);
    }

    [Fact]
    public void WhatAWordWinsBack_IsItsTokensInItsOwnCorpus_WithoutRegardToCase()
    {
        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], _lexicons, _corpus, _authored);

        Assert.Equal(2, Row(rows, "ru", "мы").WinsBack);
        Assert.Equal(1, Row(rows, "ru", "да").WinsBack);
        Assert.Equal(1, Row(rows, "en", "ok").WinsBack);
        Assert.Equal(0, Row(rows, "ru", "я").WinsBack);
    }

    [Fact]
    public void ACandidate_IsNoWordOfAnyLanguage_AndInNoCleanText()
    {
        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Us, Layouts.Russian], _lexicons, _corpus, _authored);

        Assert.False(Row(rows, "ru", "мы").IsCandidate);
        Assert.False(Row(rows, "ru", "да").IsCandidate);
        Assert.True(Row(rows, "en", "ok").IsCandidate);
        Assert.True(Row(rows, "ru", "он").IsCandidate);
    }

    [Fact]
    public void ARenderingThatIsTheWordItself_IsNoWrongLayout_AndNotListed()
    {
        var lexicons = new TestLexicons(("ru", ["а", "мы"]), ("uk", ["а", "ми"]));

        IReadOnlyList<ShortWordRendering> rows = ShortWords.Measure([Layouts.Russian, Layouts.Ukrainian], lexicons, [], []);

        Assert.DoesNotContain(rows, row => row.Word == "а");
        Assert.Equal("мі", Row(rows, "ru", "мы").Rendering);
    }

    [Fact]
    public void ABlockedShortWord_IsOneWhoseRenderingIsAWordOfTheCurrentLayoutsLanguage_InTheCasesItsLexiconHolds()
    {
        var lexicons = new TestLexicons(("en", ["vs", "Zr", "YT", "ok"]), ("ru", ["мы", "не", "он"]), ("uk", ["як", "ок"]));

        IReadOnlyList<BlockedShortWord> rows = ShortWords.MeasureBlocked([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, [], []);

        // `vs` keeps `Vs` and `VS` too (the lower-cased lookup form); `Zr` and `YT` keep only their own case.
        Assert.Equal(["en→ru мы vs Lower+Title+Upper", "en→ru не yt Upper", "en→uk як zr Title"],
            rows.Where(row => row.Layout == "en").Select(row => $"{row.Layout}→{row.Language} {row.Word} {row.Rendering} {string.Join("+", row.BlockedIn)}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ABlockedShortWordsTokens_AreCountedByPositionAndCase_InCleanTextAndInItsOwnCorpus()
    {
        CorpusDocument[] corpus =
        [
            new("en", "Vs them. VS us… vs you, (vs) me"),
            new("ru", "Мы тут. Мы там, мы здесь! мы"),
        ];

        BlockedShortWord my = Assert.Single(
            ShortWords.MeasureBlocked([Layouts.Us, Layouts.Russian], _lexicons, corpus, [new("en", "a vs b")]), row => row.Word == "мы");

        Assert.Equal(
            [
                new ShortWordUse(ShortWordPosition.First, ShortWordCase.Title, 1),
                new ShortWordUse(ShortWordPosition.AfterSentenceEnd, ShortWordCase.Lower, 1),
                new ShortWordUse(ShortWordPosition.AfterSentenceEnd, ShortWordCase.Upper, 1),
                new ShortWordUse(ShortWordPosition.Elsewhere, ShortWordCase.Lower, 2),
            ],
            my.Clean);
        Assert.Equal(
            [
                new ShortWordUse(ShortWordPosition.First, ShortWordCase.Title, 1),
                new ShortWordUse(ShortWordPosition.AfterSentenceEnd, ShortWordCase.Lower, 1),
                new ShortWordUse(ShortWordPosition.AfterSentenceEnd, ShortWordCase.Title, 1),
                new ShortWordUse(ShortWordPosition.Elsewhere, ShortWordCase.Lower, 1),
            ],
            my.WinsBack);
    }

    [Fact]
    public void TheBlockedReport_ListsThoseThatWinSomethingBack_WithTheirCountsByPositionAndCase()
    {
        BlockedShortWord[] rows =
        [
            new("ru", "мы", "en", "vs", [ShortWordCase.Lower, ShortWordCase.Title, ShortWordCase.Upper],
                [new(ShortWordPosition.Elsewhere, ShortWordCase.Lower, 4)],
                [new(ShortWordPosition.First, ShortWordCase.Title, 3), new(ShortWordPosition.AfterSentenceEnd, ShortWordCase.Lower, 1), new(ShortWordPosition.Elsewhere, ShortWordCase.Lower, 5)]),
            new("ru", "ил", "en", "bk", [ShortWordCase.Title], [], []),
        ];

        string md = ShortWordsWriter.BlockedMarkdown(rows);

        Assert.Contains("| en→ru | мы | vs | vs, Vs, VS | 0 / 0 | 0 / 0 | 4 / 0 | 0 / 3 | 1 / 0 | 5 / 0 |", md, StringComparison.Ordinal);
        Assert.DoesNotContain("| ил |", md, StringComparison.Ordinal);
        Assert.Contains("1 more that wins nothing back is left out", md, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReport_ListsTheCandidatesByWhatTheyWinBack_AndTheOthersWithTheirReasons_ThoseWinningNothingBackAside()
    {
        ShortWordRendering[] rows =
        [
            new("ru", "он", 20, "en", "jy", [], [], 5),
            new("ru", "мы", 22, "en", "vs", ["en"], [new CleanCount("en", 3)], 9),
            new("en", "ok", 18, "ru", "щл", [], [], 7),
            new("ru", "я", 25, "en", "z", [], [], 0),
        ];

        string md = ShortWordsWriter.Markdown(rows, "calibration", [("en", "abc"), ("ru", "def")], 4, 1);

        Assert.Contains("| en→ru | он | 20 | jy | 5 |", md, StringComparison.Ordinal);
        Assert.Contains("| ru→en | ok | 18 | щл | 7 |", md, StringComparison.Ordinal);
        Assert.True(md.IndexOf("| ru→en | ok |", StringComparison.Ordinal) < md.IndexOf("| en→ru | он |", StringComparison.Ordinal));
        Assert.Contains("| en→ru | мы | 22 | vs | en | en 3 | 9 |", md, StringComparison.Ordinal);
        Assert.DoesNotContain("| я |", md, StringComparison.Ordinal);
        Assert.Contains("1 more that wins nothing back is in `short-words.tsv`", md, StringComparison.Ordinal);
        Assert.Contains("| en→ru | 3 | 1 | 1 | 2 | 5 |", md, StringComparison.Ordinal);
        Assert.Contains("en `abc`", md, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTsv_HasEveryRow()
    {
        ShortWordRendering[] rows =
        [
            new("ru", "мы", 22, "en", "vs", ["en"], [new CleanCount("en", 3), new CleanCount("authored en", 1)], 9),
            new("ru", "он", 20, "en", "jy", [], [], 5),
        ];

        string[] lines = ShortWordsWriter.Tsv(rows).ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');

        Assert.Equal("direction\tword\tclass\trendering\twordOf\tclean\twinsBack\tcandidate", lines[0]);
        Assert.Equal("en→ru\tмы\t22\tvs\ten\ten 3, authored en 1\t9\tno", lines[1]);
        Assert.Equal("en→ru\tон\t20\tjy\t\t\t5\tyes", lines[2]);
    }

    [Fact]
    public void TheCommand_WritesTheReportAndTheTsv_IdenticallyTwice()
    {
        string packs = Path.Combine(_directory, "packs");
        Directory.CreateDirectory(packs);
        FixturePacks.Write(packs);
        string corpus = Path.Combine(_directory, "corpus");
        foreach (CorpusDocument document in _corpus)
        {
            Directory.CreateDirectory(Path.Combine(corpus, document.Language));
            File.AppendAllText(Path.Combine(corpus, document.Language, "a.txt"), document.Text + "\n");
        }

        string[] Args(string split, string outDirectory) =>
            ["short-words", "--corpus", corpus, "--authored", corpus, "--packs", packs, "--split", split, "--out", Path.Combine(_directory, outDirectory)];

        Assert.Equal(0, Cli.Run(Args("calibration", "one"), TextWriter.Null, TextWriter.Null));
        Assert.Equal(0, Cli.Run(Args("calibration", "two"), TextWriter.Null, TextWriter.Null));
        Assert.Equal(2, Cli.Run(Args("both", "three"), TextWriter.Null, TextWriter.Null));

        foreach (string file in new[] { "short-words.md", "short-words.tsv", "blocked-short-words.md" })
        {
            Assert.Equal(File.ReadAllText(Path.Combine(_directory, "one", file)), File.ReadAllText(Path.Combine(_directory, "two", file)));
        }

        Assert.StartsWith("# Short words", File.ReadAllText(Path.Combine(_directory, "one", "short-words.md")), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_directory, "three")));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static ShortWordRendering Row(IReadOnlyList<ShortWordRendering> rows, string language, string word) =>
        rows.Single(row => row.Language == language && row.Word == word);
}
