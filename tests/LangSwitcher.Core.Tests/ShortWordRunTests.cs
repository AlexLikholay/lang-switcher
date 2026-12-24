using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The short-word run of ticket 113 (ADR-0057, ARCHITECTURE §5.4 step 9): with the retroactive pair on, a converted token takes
/// up to four short words before it, the nearest first, each under every condition of the pair, and the run stops at the first
/// that does not convert. Replayed keystroke streams on the fake platform with the lowest thresholds; US and Russian are
/// installed, and the focus is a text field whose text can be read, unless a test says otherwise.
/// </summary>
public sealed class ShortWordRunTests
{
    private static readonly EngineSettings _pairOn = new() { RetroactivePairCorrection = true };

    private static readonly EngineSettings _pairOff = new() { RetroactivePairCorrection = false };

    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private static TestLexicons Russian =>
        new(("ru", ["я", "в", "и", "а", "не", "то", "мы", "буду", "магазине"]), ("en", ["hello", "I", "on", "vs"]));

    /// <summary>дома and так are words of Russian and Ukrainian typed alike, so they name no language at session start (ADR-0055).</summary>
    private static TestLexicons BothCyrillic =>
        new(("ru", ["я", "в", "и", "на", "дома", "буду"]), ("uk", ["я", "в", "і", "на", "дома"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    // What is taken.

    [Theory]
    [InlineData("z d vfufpbyt ", "я в магазине ")]
    [InlineData("nj z yt ,ele ", "то я не буду ")]
    [InlineData("b nj z yt ,ele ", "и то я не буду ")]
    [InlineData("f b nj z yt ,ele ", "f и то я не буду ")]
    [InlineData("Z yt ,ele\n", "Я не буду\n")]
    [InlineData("hello z yt ,ele ", "hello я не буду ")]
    public void UpToFourShortWords_AreCorrectedWithTheLongOne(string typed, string expected)
    {
        FakePlatform platform = On(typed);

        Run(platform, Russian.WithClass("ru", "буду", 9).WithClass("ru", "не", 9).WithClass("ru", "я", 9));

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ARun_IsOneCorrection_WithOnePlanOneLabelAndOneJournalEntry()
    {
        FakePlatform platform = On("nj z yt ,ele ");
        var injector = new SpyInjector(platform.Injector);

        Engine engine = Run(platform, Russian, injector: injector);

        Assert.Equal([new ReplacementPlan(12, "то я не буду", BoundaryKind.Space, Layouts.Russian.Id, "nj z yt ,ele")], injector.Plans);
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal(("nj z yt ,ele", "то я не буду"), (entry.AsTyped, entry.Text));
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void WithThePairOff_NoShortWordIsTaken()
    {
        FakePlatform platform = On("z d vfufpbyt ");

        Run(platform, Russian, _pairOff);

        Assert.Equal("z d магазине ", platform.Surface.Text);
    }

    [Fact]
    public void ARunIsTakenAgain_AfterTheNextWords()
    {
        // US is kept after дома, which names no language, so the second run follows a converted token and ends there.
        FakePlatform platform = On("z d ljvf z d ljvf ", _three);

        Run(platform, BothCyrillic);

        Assert.Equal("я в дома я в дома ", platform.Surface.Text);
    }

    // Where it stops.

    [Theory]
    [InlineData("I z yt ,ele ", "I я не буду ")]
    [InlineData("z on yt ,ele ", "z on не буду ")]
    [InlineData("z x yt ,ele ", "z x не буду ")]
    [InlineData("z YT ,ele ", "z YT буду ")]
    [InlineData("z yt on ,ele ", "z yt on буду ")]
    public void TheRunStops_AtTheFirstWordThatDoesNotConvert(string typed, string expected)
    {
        // An English word, no word of Russian, and what the token filter blocks.
        FakePlatform platform = On(typed);

        Run(platform, Russian);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void TheRunStops_AtAWordBelowThePairsThresholds()
    {
        // не is of class 1, below the pair's T_act of 2; я and в before it reach it.
        FakePlatform platform = On("z yt d vfufpbyt ");

        Run(platform, Russian.WithClass("ru", "я", 3).WithClass("ru", "в", 3), thresholds: LowestWithPair(new ThresholdSet(2, double.Epsilon)));

        Assert.Equal("z yt в магазине ", platform.Surface.Text);
    }

    [Fact]
    public void TheRunStops_AtAWordWithAnException()
    {
        _userData.WithException(Typing.Keys(Layouts.Us, "yt"), "en", "ru");
        FakePlatform platform = On("z yt d vfufpbyt ");

        Run(platform, Russian);

        Assert.Equal("z yt в магазине ", platform.Surface.Text);
    }

    [Fact]
    public void TheRunStops_AtAListedShortWordConvertedOnItsOwn()
    {
        // yf becomes на at its own boundary (ADR-0049) and takes z with it (ADR-0059), US kept as both languages list it; the run of
        // дома ends there: на is converted already.
        TestLexicons lexicons = BothCyrillic.WithShortWord("ru", "на", "en").WithShortWord("uk", "на", "en");
        FakePlatform platform = On("z yf d ljvf ", _three);

        Run(platform, lexicons, thresholds: TestThresholds.LowestWithShortWords);

        Assert.Equal("я на в дома ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    // Before a listed short word (ADR-0059).

    [Theory]
    [InlineData("z yf ", "я на ")]
    [InlineData("b z yf ", "и я на ")]
    [InlineData("z d yt b yf ", "я в не и на ")]
    [InlineData("I yf ", "I на ")]
    [InlineData("hello z yf ", "hello я на ")]
    [InlineData("z\nyf ", "z\nна ")]
    public void AListedShortWord_TakesTheShortWordsBeforeIt(string typed, string expected)
    {
        FakePlatform platform = On(typed);

        Engine engine = Run(platform, Listed.WithClass("ru", "на", 9).WithClass("ru", "я", 9), thresholds: TestThresholds.LowestWithShortWords);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void WithThePairOff_AListedShortWord_ConvertsAlone()
    {
        FakePlatform platform = On("z yf ");

        Run(platform, Listed, _pairOff, TestThresholds.LowestWithShortWords);

        Assert.Equal("z на ", platform.Surface.Text);
    }

    [Fact]
    public void ShortWordsBelowThePairsThresholds_StayBeforeAListedOne()
    {
        // я is of class 1, below the pair's T_act of 2.
        FakePlatform platform = On("z yf ");

        Run(platform, Listed, thresholds: LowestWithPair(new ThresholdSet(2, double.Epsilon)));

        Assert.Equal("z на ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndoOfAListedShortWordWithItsRun_RestoresEveryWord()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("z yf ", Layouts.Us).Undo());

        Run(platform, Listed, thresholds: TestThresholds.LowestWithShortWords);

        Assert.Equal("z yf", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    /// <summary>на is listed from en.</summary>
    private static TestLexicons Listed =>
        new TestLexicons(("ru", ["я", "в", "и", "не", "на", "буду"]), ("en", ["hello", "I"])).WithShortWord("ru", "на", "en");

    /// <summary>What separates the two short words <c>z</c> and <c>d</c> of <c>z d vfufpbyt</c>, and the text after all of it.</summary>
    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>, string> WhatEndsTheRun => new()
    {
        { "Enter", script => script.Type("z\nd ", Layouts.Us), "z\nв магазине " },
        { "Tab", script => script.Type("z\td ", Layouts.Us), "z\tв магазине " },
        { "two Spaces", script => script.Type("z  d ", Layouts.Us), "z  в магазине " },
        { "a click", script => script.Type("z ", Layouts.Us).Click().Type("d ", Layouts.Us), "z в магазине " },
        { "foreign input", script => script.Type("z ", Layouts.Us).ForeignInput().Type("d ", Layouts.Us), "z в магазине " },
        { "a navigation key", script => script.Type("z ", Layouts.Us).Press(KeyKind.Navigation).Type("d ", Layouts.Us), "z в магазине " },
        { "another focus and back", script => script.Type("z ", Layouts.Us).Focus(FocusSnapshots.OtherTextField).Focus(FocusSnapshots.TextField).Type("d ", Layouts.Us), "z в магазине " },
        { "a Space deleted and typed again", script => script.Type("z ", Layouts.Us).Press(KeyKind.Backspace).Type(" d ", Layouts.Us), "z в магазине " },
    };

    [Theory]
    [MemberData(nameof(WhatEndsTheRun))]
    public void AnythingButOneSpaceBetweenTwoShortWords_EndsTheRunThere(string what, Func<KeystrokeScript, KeystrokeScript> between, string expected)
    {
        _ = what;
        FakePlatform platform = On(between(new KeystrokeScript()).Type("vfufpbyt ", Layouts.Us));

        Run(platform, Russian);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AnIncompleteShortWord_EndsTheRun()
    {
        // The Backspace joined z to x, so the text before d is xz.
        FakePlatform platform = On(new KeystrokeScript().Type("x ", Layouts.Us).Press(KeyKind.Backspace).Type("z d vfufpbyt ", Layouts.Us));

        Run(platform, Russian);

        Assert.Equal("xz в магазине ", platform.Surface.Text);
    }

    // Text that may join other text (ADR-0045).

    [Fact]
    public void WhereTheTextCannotBeRead_AnUnprovedFirstShortWord_IsNotTaken_AndTheOthersAre()
    {
        FakePlatform platform = On("z d vfufpbyt ", focus: FocusSnapshots.TextField with { CanReadText = false });

        Run(platform, Russian);

        Assert.Equal("z в магазине ", platform.Surface.Text);
    }

    [Fact]
    public void ARunWhoseFirstWordJoinsOtherText_ConvertsNothing()
    {
        // As a pair does (ADR-0045): the text read is teamz d vfufpbyt.
        FakePlatform platform = On("z d vfufpbyt ", surface: "team");

        Run(platform, Russian);

        Assert.Equal("teamz d vfufpbyt ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    // The language (ADR-0055).

    [Theory]
    [InlineData("z d ljvf ", "я в дома ", "00000409", null)]
    [InlineData("b z ljvf ", "и я дома ", "00000419", "ru")]
    [InlineData("s z ljvf ", "і я дома ", "00000422", "uk")]
    [InlineData("z b ljvf ", "я и дома ", "00000419", "ru")]
    [InlineData("s b ljvf ", "s и дома ", "00000419", "ru")]
    public void WhereTheTargetLanguageIsOpen_TheNearestShortWordThatTellsIt_TellsItForTheRest(string typed, string expected, string layout, string? language)
    {
        FakePlatform platform = On(typed, _three);

        Engine engine = Run(platform, BothCyrillic);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(new LayoutId(layout), platform.Layouts.Current);
        Assert.Equal(language, Assert.Single(engine.Journal.Entries).TargetLanguage);
        Assert.Equal(language is null ? [] : [language], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    // A sentence start (ADR-0056).

    [Theory]
    [InlineData("", "vs yt ,ele ", "мы не буду ")]
    [InlineData("team ", "vs yt ,ele ", "team vs не буду ")]
    [InlineData("", "hello\nvs yt ,ele ", "hello\nмы не буду ")]
    [InlineData("", "hello vs yt ,ele ", "hello vs не буду ")]
    [InlineData("", "z vs yt ,ele ", "z vs не буду ")]
    [InlineData("", "z! vs yt ,ele ", "я! мы не буду ")]
    public void AnEnglishShortWord_GivesWayInARun_AtASentenceStartAlone(string surface, string typed, string expected)
    {
        FakePlatform platform = On(typed, surface: surface);

        Run(platform, Russian.WithClass("ru", "буду", 9).WithClass("ru", "не", 9).WithClass("ru", "мы", 9).WithClass("ru", "я", 9));

        Assert.Equal(expected, platform.Surface.Text);
    }

    // Undo (ADR-0050, ADR-0051, ADR-0043).

    [Fact]
    public void AnUndo_RestoresEveryWordAndTheLayout()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("nj z yt ,ele ", Layouts.Us).Undo());

        Engine engine = Run(platform, Russian);

        Assert.Equal("nj z yt ,ele", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void UnderTheRuleOfUndos_AnUndo_RecordsTheExceptionsOfEveryWord()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("nj z yt ,ele ", Layouts.Us).Undo());

        Run(platform, Russian, _pairOn with { UndosBeforeException = 1 });

        Assert.Equal([1, 2, 2, 4], _userData.Exceptions.Select(exception => exception.Keys.Length).Order());
        Assert.All(_userData.Exceptions, exception => Assert.Equal(("en", "ru"), (exception.From, exception.To)));
    }

    [Fact]
    public void AfterAnUndo_TheRunIsTakenAgain_WhereUndoneTokensAreCorrected()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("nj z yt ,ele ", Layouts.Us).Undo().Type(" ", Layouts.Us));

        Run(platform, Russian, _pairOn with { CorrectsUndoneTokens = true });

        Assert.Equal("то я не буду ", platform.Surface.Text);
    }

    [Fact]
    public void AThirdBackspace_DeletesTheWholeRun_AndItIsDecidedAnewWhenTypedAgain()
    {
        EngineSettings deletes = _pairOn with { DeletesUndoneText = true };
        KeystrokeScript Deleted() => new KeystrokeScript().Type("nj z yt ,ele ", Layouts.Us).Undo().Press(KeyKind.Backspace);
        FakePlatform deleted = On(Deleted());
        FakePlatform again = On(Deleted().Type("z yt ,ele ", Layouts.Us));

        Run(deleted, Russian, deletes);
        Run(again, Russian, deletes);

        Assert.Equal(string.Empty, deleted.Surface.Text);
        Assert.Equal("я не буду ", again.Surface.Text);
    }

    /// <summary>The lowest thresholds with the pair set given.</summary>
    private static Thresholds LowestWithPair(ThresholdSet pair)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        return new Thresholds(new ScoringWeights(1, 1, 1, 1), lowest, lowest, lowest, lowest, pair, new TypoThresholdSets(pair, pair, pair), new TypoThresholdSets(pair, pair, pair));
    }

    private static FakePlatform On(string typed, LayoutInfo[]? installed = null, FocusSnapshot? focus = null, string surface = "") =>
        On(new KeystrokeScript().Type(typed, Layouts.Us), installed, focus, surface);

    /// <summary>US current, US and Russian installed by default, in a field with the text given before the caret.</summary>
    private static FakePlatform On(KeystrokeScript script, LayoutInfo[]? installed = null, FocusSnapshot? focus = null, string surface = "")
    {
        var platform = new FakePlatform(installed ?? [Layouts.Us, Layouts.Russian], Layouts.Us.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    /// <summary>Runs the engine until the script has played, with the pair rule on by default, en, ru and uk enabled.</summary>
    private Engine Run(FakePlatform platform, TestLexicons lexicons, EngineSettings? settings = null, Thresholds? thresholds = null, ITextInjector? injector = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            injector ?? platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons,
            _userData,
            TestLanguages.Enabled,
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings ?? _pairOn);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }

    /// <summary>Records every plan and passes it to the platform's injector.</summary>
    private sealed class SpyInjector(ITextInjector inner) : ITextInjector
    {
        internal List<ReplacementPlan> Plans { get; } = [];

        public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Plans.Add(plan);
            return inner.ApplyAsync(plan, heldGate);
        }
    }
}
