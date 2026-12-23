using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The retroactive pair correction of ticket 030 (ADR-0006, ARCHITECTURE §5.4 step 9): with the setting on (off by
/// default), when a token is converted, the short word right before it, one Space away, is converted to the same target
/// language in the same replacement plan, if (a) it was not converted, (b) only that Space separates them, with no edit or
/// reset between, (c) its rendering in the target language is a word of its lexicon, (d) its as-typed form is no word of
/// the source language, and (e) it meets the <c>pair</c> threshold set. Replayed keystroke streams on the fake platform:
/// the engine decides with the lexicon {ru: не, буду, был, делать; en: hello} and the lowest thresholds, the pair set
/// included, unless a test says otherwise; en, ru and uk are enabled; the focus is a text field whose text can be read.
/// </summary>
public sealed class RetroactivePairTests
{
    private static readonly EngineSettings _pairOn = new() { RetroactivePairCorrection = true, UndosBeforeException = 1 };

    private static TestLexicons Fixture => new(("ru", ["не", "буду", "был", "делать"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    // The setting.

    [Fact]
    public void TheSetting_IsOffByDefault()
    {
        Assert.False(EngineSettings.Default.RetroactivePairCorrection);
        Assert.False(new EngineSettings().RetroactivePairCorrection);
    }

    [Fact]
    public void SettingOff_YtSpaceBuduTypedOnUs_OnlyTheLongWordIsCorrected()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform, pairOn: false);

        Assert.Equal("yt буду ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    // Golden pair.

    [Fact]
    public void SettingOn_YtSpaceBuduTypedOnUs_BecomesNeBudu_WithOnePlan()
    {
        var injector = new RecordingInjector();
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));
        injector.Inner = platform.Injector;

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("не буду ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal([new ReplacementPlan(7, "не буду", BoundaryKind.Space, Layouts.Russian.Id, "yt ,ele")], injector.Plans);
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal(("yt ,ele", "не буду", "en", "ru"), (entry.AsTyped, entry.Text, entry.SourceLanguage, entry.TargetLanguage));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Theory]
    [InlineData("yt ,ele\n", "не буду\n")]
    [InlineData("yt ,ele\t", "не буду\t")]
    public void TheLongWordsOwnBoundary_IsReEmitted_WhateverItIs(string typed, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(typed, Layouts.Us));

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AThreeLetterWordWithAnAmbiguousEdgeKey_IsAShortWord_TheRuleMayWinBack()
    {
        // ,sk is a short word on US (the comma is punctuation there), though in Russian the comma key types б: был.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(",sk ltkfnm ", Layouts.Us));

        Run(platform);

        Assert.Equal("был делать ", platform.Surface.Text);
    }

    // Forbidden: (a) a short word converted already.

    [Fact]
    public void AListedShortWordConvertedOnItsOwn_IsNotTakenAgain_ByTheNextWordsPair()
    {
        // ADR-0049: `yf` → на (ru and uk both list it from en, so US is kept), then `,ele` → буду alone. Taken again, the plan
        // would expect `yf ,ele` before the caret, find `на ,ele` and convert nothing.
        TestLexicons lexicons = new TestLexicons(("ru", ["на", "буду"]), ("uk", ["на"]), ("en", ["hello"]))
            .WithShortWord("ru", "на", "en")
            .WithShortWord("uk", "на", "en");
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yf ,ele ", Layouts.Us), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, lexicons);

        Assert.Equal("на буду ", platform.Surface.Text);
    }

    // Forbidden: (b) a single boundary, no edits or resets in between.

    [Theory]
    [InlineData("yt\n,ele ", "yt\nбуду ")]
    [InlineData("yt\t,ele ", "yt\tбуду ")]
    [InlineData("yt  ,ele ", "yt  буду ")]
    public void AShortWordSeparatedByEnterTabOrTwoSpaces_IsNeverCorrected(string typed, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(typed, Layouts.Us));

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AnEditBetweenTheTokens_TheBoundaryDeletedAndTypedAgain_KeepsTheShortWord()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ", Layouts.Us).Press(KeyKind.Backspace).Type(" ,ele ", Layouts.Us));

        Run(platform);

        Assert.Equal("yt буду ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("click")]
    [InlineData("foreign input")]
    [InlineData("navigation keys")]
    public void AResetBetweenTheTokens_KeepsTheShortWord(string reset)
    {
        KeystrokeScript script = new KeystrokeScript().Type("yt ", Layouts.Us);
        script = reset switch
        {
            "click" => script.Click(),
            "foreign input" => script.ForeignInput(),
            _ => script.Press(KeyKind.Navigation).Press(KeyKind.Navigation),
        };
        FakePlatform platform = OnTextField(script.Type(",ele ", Layouts.Us));

        Run(platform);

        Assert.Equal("yt буду ", platform.Surface.Text);
    }

    // Forbidden: (a) unconverted, and complete.

    [Fact]
    public void AnIncompleteShortToken_IsNeverCorrected()
    {
        // The Backspace deletes the Space the buffer saw: yt joins x, which the buffer dropped, so the token is incomplete
        // and the text before the caret is xyt, though it ends with what the keys of yt type.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("x ", Layouts.Us).Press(KeyKind.Backspace).Type("yt ,ele ", Layouts.Us));

        Run(platform);

        Assert.Equal("xyt буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortTokenConvertedManually_IsLeftAlone()
    {
        // The policy alone: the token before was converted manually (ticket 028), so its text is the user's choice.
        DecisionPolicy policy = Policy(Fixture, [Layouts.Us, Layouts.Russian]);

        Decision decision = Decide(policy, ",ele", previous: new Token(Typing.Keys(Layouts.Us, "yt"), BoundaryKind.Space, isIncomplete: false, isManual: true));

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(new ReplacementPlan(4, "буду", BoundaryKind.Space, Layouts.Russian.Id, ",ele"), convert.Plan);
    }

    [Fact]
    public void WithoutTheSettingInThePolicy_ThePreviousTokenIsNotRead()
    {
        DecisionPolicy policy = Policy(Fixture, [Layouts.Us, Layouts.Russian], retroactivePair: false);

        Decision decision = Decide(policy, ",ele", previous: new Token(Typing.Keys(Layouts.Us, "yt"), BoundaryKind.Space, isIncomplete: false));

        Assert.Equal(new ReplacementPlan(4, "буду", BoundaryKind.Space, Layouts.Russian.Id, ",ele"), Assert.IsType<Decision.Convert>(decision).Plan);
    }

    [Fact]
    public void ALongPreviousWord_IsNoPartOfThePair()
    {
        // ghbdtn, a word of English here, is decided at its own boundary: it is no short word. буду is of class 3, so that
        // the en label the veto leaves in the context history (a prior of 1) does not outweigh it; привет is a word too.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["привет", "буду"]), ("en", ["hello", "ghbdtn"])).WithClass("ru", "буду", 3));

        Assert.Equal("ghbdtn буду ", platform.Surface.Text);
    }

    [Fact]
    public void ALongPreviousWordLeftAsTyped_IsNeverConvertedByThePairRule()
    {
        // привет (class 1) has an Evidence of 1, below the normal set's T_act of 2: ghbdtn stays. буду (class 3) converts.
        // The pair set's T_act is the lowest, so only the length rule keeps ghbdtn.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ,ele ", Layouts.Us));
        var normal = new ThresholdSet(2, double.Epsilon);

        Run(
            platform,
            new TestLexicons(("ru", ["привет", "буду"]), ("en", ["hello"])).WithClass("ru", "буду", 3),
            new Thresholds(new ScoringWeights(1, 1, 1, 1), normal, normal, normal, normal, pair: new ThresholdSet(double.Epsilon, double.Epsilon), new TypoThresholdSets(normal, normal, normal), new TypoThresholdSets(normal, normal, normal)));

        Assert.Equal("ghbdtn буду ", platform.Surface.Text);
    }

    // Forbidden: (c), (d), exceptions.

    [Fact]
    public void AShortWordWhoseAsTypedFormIsAWordOfTheSourceLanguage_IsKept()
    {
        // on types щт in Russian, made a word here so that only the veto stops it.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("on ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["щт", "буду"]), ("en", ["hello", "on"])));

        Assert.Equal("on буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordWhoseAsTypedCoreIsAWordOfTheSourceLanguage_IsKept_ThoughItsTargetCoreIsLonger()
    {
        // it. on US: the core it is an English word; in Russian the dot key types ю, and the core шею is a word, of class
        // 3, so that its score alone would outweigh it.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("it. ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["шею", "буду"]), ("en", ["hello", "it"])).WithClass("ru", "шею", 3));

        Assert.Equal("it. буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordWhoseAsTypedCoreIsAWordOfAnotherEnabledLanguage_IsKept()
    {
        // ну typed on Ukrainian is a Russian word, no Ukrainian one (ADR-0036); its keys type ye on US. руддщ becomes hello.
        KeystrokeScript Script() => new KeystrokeScript().SwitchLayout(Layouts.Ukrainian.Id).Type("ну руддщ ", Layouts.Ukrainian);
        FakePlatform other = OnTextField(Script(), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);
        FakePlatform notOther = OnTextField(Script(), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(other, new TestLexicons(("ru", ["ну"]), ("uk", ["привіт"]), ("en", ["hello", "ye"])));
        Run(notOther, new TestLexicons(("ru", ["привет"]), ("uk", ["привіт"]), ("en", ["hello", "ye"])));

        Assert.Equal("ну hello ", other.Surface.Text);
        Assert.Equal("ye hello ", notOther.Surface.Text);
    }

    [Fact]
    public void AShortWordInTheSourceUserLexicon_IsKept()
    {
        _userData.WithWord("en", "yt");
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform);

        Assert.Equal("yt буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordWhoseTargetRenderingIsNoLexiconWord_IsKept()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["буду"]), ("en", ["hello"])));

        Assert.Equal("yt буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordWhoseTargetRenderingIsInTheTargetUserLexicon_IsCorrected()
    {
        _userData.WithWord("ru", "не");
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["буду"]), ("en", ["hello"])));

        Assert.Equal("не буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordWithAnExceptionToTheTargetLanguage_IsKept()
    {
        _userData.WithException(Typing.Keys(Layouts.Us, "yt"), "en", "ru");
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform);

        Assert.Equal("yt буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordTheTokenFilterBlocks_IsKept()
    {
        // YT in ALL CAPS of 2 characters is blocked by the shape rule (ADR-0022), though НЕ would be a word.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("YT ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["НЕ", "буду"]), ("en", ["hello"])));

        Assert.Equal("YT буду ", platform.Surface.Text);
    }

    // Forbidden: (e) the pair threshold set.

    [Fact]
    public void AShortWordBelowThePairsTAct_IsKept()
    {
        // не scores 1 (class 1) over yt's 0: Evidence 1, below the pair set's T_act of 2; буду converts on the lowest set.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform, thresholds: LowestWithPair(new ThresholdSet(2, double.Epsilon)));

        Assert.Equal("yt буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordThatReachesThePairsTAct_IsCorrected()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["не", "буду"]), ("en", ["hello"])).WithClass("ru", "не", 2), thresholds: LowestWithPair(new ThresholdSet(2, double.Epsilon)));

        Assert.Equal("не буду ", platform.Surface.Text);
    }

    [Fact]
    public void AShortWordWithAnotherTextOfAnotherLanguage_IsCorrected_WhereTheLongWordNamesItsLanguage()
    {
        // ds types вы in Russian and ві in Ukrainian, both words of one class. буду is no Ukrainian word, so it names Russian and
        // ві is no rival (ADR-0056, decision 5; before it the Margin of 0 kept ds).
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ds ,ele ", Layouts.Us), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["вы", "буду"]), ("uk", ["ві"]), ("en", ["hello"])));

        Assert.Equal("вы буду ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AShortWordWhoseOtherLanguagesTextIsNoWord_IsCorrected()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ds ,ele ", Layouts.Us), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["вы", "буду"]), ("uk", ["дякую"]), ("en", ["hello"])));

        Assert.Equal("вы буду ", platform.Surface.Text);
    }

    // The long word's language is open (ADR-0055): мама, дома and так are typed alike in Russian and Ukrainian and are words of
    // both, so at session start the conversion keeps US and names no language (ticket 025).

    private static TestLexicons BothCyrillic =>
        new(("ru", ["я", "в", "не", "и", "вы", "мама", "дома", "так"]), ("uk", ["я", "в", "не", "і", "ві", "мама", "дома", "так"]), ("en", ["hello", "on"]));

    [Theory]
    [InlineData("z ljvf ", "я дома ")]
    [InlineData("d ljvf ", "в дома ")]
    [InlineData("yt nfr ", "не так ")]
    public void WhereTheTargetLanguageIsOpen_AShortWordOfEveryLanguageLeft_IsCorrected_AndTheLanguageStaysOpen(string typed, string expected)
    {
        FakePlatform platform = OnTextFieldWithBothCyrillic(typed);

        Engine engine = Run(platform, BothCyrillic);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Null(Assert.Single(engine.Journal.Entries).TargetLanguage);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Theory]
    [InlineData("b vfvf ", "и мама ", "ru")]
    [InlineData("s vfvf ", "і мама ", "uk")]
    public void WhereTheTargetLanguageIsOpen_AShortWordOfOneLanguageLeft_IsCorrected_AndTellsTheLanguage(string typed, string expected, string language)
    {
        FakePlatform platform = OnTextFieldWithBothCyrillic(typed);

        Engine engine = Run(platform, BothCyrillic);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal((language == "ru" ? Layouts.Russian : Layouts.Ukrainian).Id, platform.Layouts.Current);
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal((language, platform.Layouts.Current), (entry.TargetLanguage, entry.TargetLayout));
        Assert.Equal([language], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Theory]
    [InlineData(9, "вы дома ", "00000419")]
    [InlineData(1, "ds дома ", "00000409")]
    public void WhereTheTargetLanguageIsOpen_AShortWordOfTwoTexts_TellsTheLanguageOnlyWithThePairsMargin(byte russianClass, string expected, string layout)
    {
        // ds types вы in Russian and ві in Ukrainian, words of both: the class of вы over that of ві (1) is the Margin.
        FakePlatform platform = OnTextFieldWithBothCyrillic("ds ljvf ");

        Run(platform, BothCyrillic.WithClass("ru", "вы", russianClass), LowestWithPair(new ThresholdSet(double.Epsilon, 8)));

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(new LayoutId(layout), platform.Layouts.Current);
    }

    [Theory]
    [InlineData("b vfvf ", "b мама ")]
    [InlineData("z ljvf ", "z дома ")]
    public void WhereTheTargetLanguageIsOpen_AShortWordBelowThePairsTAct_IsKept_AndTellsNothing(string typed, string expected)
    {
        FakePlatform platform = OnTextFieldWithBothCyrillic(typed);

        Engine engine = Run(platform, BothCyrillic, LowestWithPair(new ThresholdSet(2, double.Epsilon)));

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Theory]
    [InlineData("on ljvf ", "on дома ")]
    [InlineData("x ljvf ", "x дома ")]
    [InlineData("z\nljvf ", "z\nдома ")]
    [InlineData("YT ljvf ", "YT дома ")]
    public void WhereTheTargetLanguageIsOpen_EveryOtherConditionOfThePairHolds(string typed, string expected)
    {
        // An English word, no word of Russian or Ukrainian, an Enter between, and what the token filter blocks.
        FakePlatform platform = OnTextFieldWithBothCyrillic(typed);

        Run(platform, BothCyrillic);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AShortWordOfAnotherLanguageThanTheOneNamed_IsKept_AndChangesNothingOfIt()
    {
        // мамы is a Russian word only, so the conversion names Russian; і is no Russian word.
        FakePlatform named = OnTextFieldWithBothCyrillic("s vfvs ");
        Run(named, new TestLexicons(("ru", ["мамы"]), ("uk", ["і"]), ("en", ["hello"])));

        Assert.Equal("s мамы ", named.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, named.Layouts.Current);
    }

    [Fact]
    public void AShortWordThatTellsALanguageWithTwoLayouts_NamesIt_AndSwitchesToNeither()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("b vfvf ", Layouts.Us), Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter, Layouts.Ukrainian);

        Engine engine = Run(platform, BothCyrillic);

        Assert.Equal("и мама ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal("ru", Assert.Single(engine.Journal.Entries).TargetLanguage);
    }

    [Theory]
    [InlineData("вы", "ві", "")]
    [InlineData("", "ві", "ві")]
    public void WhereTheTargetLanguageIsOpen_AShortWordOfALanguageTheLongWordIsNotOf_IsKept(string russian, string belarusian, string ukrainian)
    {
        // A fourth layout, of a language of its own, which types as the Ukrainian one: мама is no word of it, and ві is a word
        // of it alone, scoring over вы, or of it and Ukrainian: neither tells Russian from Ukrainian.
        var fourth = new LayoutInfo(new LayoutId("test:be"), "be", Layouts.Ukrainian.Map);
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian, fourth];
        TestLexicons lexicons = new TestLexicons(("ru", ["мама", russian]), ("uk", ["мама", ukrainian]), ("be", [belarusian]), ("en", ["hello"])).WithClass("be", "ві", 9);

        Decision decision = Policy(lexicons, installed).Decide(
            new Token(Typing.Keys(Layouts.Us, "vfvf"), BoundaryKind.Space, isIncomplete: false),
            Layouts.Us.Id,
            installed,
            FocusSnapshots.TextField,
            AppProfile.Default,
            contextHistory: [],
            ManualLayouts.None,
            new Token(Typing.Keys(Layouts.Us, "ds"), BoundaryKind.Space, isIncomplete: false));

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Null(convert.TargetLanguage);
        Assert.Equal(new ReplacementPlan(4, "мама", BoundaryKind.Space, null, "vfvf"), convert.Plan);
    }

    [Fact]
    public void AnUndoOfAPairOfNoNamedLanguage_ForbidsTheShortWordInEveryLanguageLeft()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("z ljvf ", Layouts.Us).Undo(), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, BothCyrillic);

        Assert.Equal("z ljvf", platform.Surface.Text);
        Assert.Equal(
            [("ljvf", "ru"), ("ljvf", "uk"), ("z", "ru"), ("z", "uk")],
            _userData.Exceptions.Select(exception => (WithoutTime(exception.Keys).SequenceEqual(KeysOf("z")) ? "z" : "ljvf", exception.To)).Order());
    }

    [Fact]
    public void AnUndoOfAPairWhoseShortWordToldTheLanguage_RestoresTheTextTheLayoutAndTheHistory()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("b vfvf ", Layouts.Us).Undo(), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Engine engine = Run(platform, BothCyrillic);

        Assert.Equal("b vfvf", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    // Undo.

    // ADR-0047 and ADR-0048: one-letter short words.

    [Theory]
    [InlineData("z ljvf ", "я дома ")]
    [InlineData("d gfhrt ", "в парке ")]
    public void AOneLetterShortWord_IsCorrectedIntoCyrillicText(string typed, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(typed, Layouts.Us));

        Run(platform, new TestLexicons(("ru", ["я", "в", "дома", "парке"]), ("en", ["hello"])));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData("ш руддщ ", "i hello ")]
    [InlineData("ф руддщ ", "a hello ")]
    public void AOneLetterShortWord_IsCorrectedIntoLatinText_AsIntoAnyOther(string typed, string expected)
    {
        // ADR-0048 replaces ADR-0047's decision 2: i and a are English words, ш and ф no Russian ones.
        FakePlatform platform = OnRussianTextField(new KeystrokeScript().Type(typed, Layouts.Russian));

        Run(platform, new TestLexicons(("ru", ["дома"]), ("en", ["hello", "i", "a"])));

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ATwoLetterShortWord_IsCorrectedIntoLatinText()
    {
        // шы on the Russian layout is is.
        FakePlatform platform = OnRussianTextField(new KeystrokeScript().Type("шы руддщ ", Layouts.Russian));

        Run(platform, new TestLexicons(("ru", ["дома"]), ("en", ["hello", "is"])));

        Assert.Equal("is hello ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndoOfAPair_RestoresBothWords_AndForbidsBothAgain()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("yt ,ele ", Layouts.Us).Undo().Type(" yt ,ele ", Layouts.Us));

        Run(platform);

        Assert.Equal("yt ,ele yt ,ele ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(2, _userData.Exceptions.Count);
        Assert.Contains(_userData.Exceptions, exception => Is(exception, ",ele"));
        Assert.Contains(_userData.Exceptions, exception => Is(exception, "yt"));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    /// <summary>Whether an exception is the undo's for the keys of a text on US, from en to ru.</summary>
    private static bool Is((Keystroke[] Keys, string From, string To, ExceptionSource Source) exception, string text) =>
        WithoutTime(exception.Keys).SequenceEqual(KeysOf(text)) && (exception.From, exception.To, exception.Source) == ("en", "ru", ExceptionSource.Undo);

    private static Keystroke[] KeysOf(string text) => WithoutTime(Typing.Keys(Layouts.Us, text));

    private static Keystroke[] WithoutTime(Keystroke[] keys) => [.. keys.Select(key => key with { TimestampMs = 0 })];

    /// <summary>The lowest thresholds (<see cref="TestThresholds.Lowest"/>) with the pair set given.</summary>
    private static Thresholds LowestWithPair(ThresholdSet pair)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        return new Thresholds(new ScoringWeights(1, 1, 1, 1), lowest, lowest, lowest, lowest, pair, new TypoThresholdSets(pair, pair, pair), new TypoThresholdSets(pair, pair, pair));
    }

    /// <summary>The policy on the lexicons given, no user data, every installed layout's language enabled and the lowest thresholds.</summary>
    private static DecisionPolicy Policy(TestLexicons lexicons, LayoutInfo[] installed, bool retroactivePair = true) =>
        new(
            lexicons,
            new TestUserData(),
            installed.Select(layout => layout.Language).ToHashSet(StringComparer.Ordinal),
            TestThresholds.Lowest,
            NoDiagnostics.Instance,
            retroactivePair);

    /// <summary>Decides on a text typed on US and ended by Space, after the previous token given, in a text field at session start.</summary>
    private static Decision Decide(DecisionPolicy policy, string typed, Token previous) =>
        policy.Decide(
            new Token(Typing.Keys(Layouts.Us, typed), BoundaryKind.Space, isIncomplete: false),
            Layouts.Us.Id,
            [Layouts.Us, Layouts.Russian],
            FocusSnapshots.TextField,
            AppProfile.Default,
            contextHistory: [],
            ManualLayouts.None,
            previous);

    /// <summary>US current, the layouts given installed (US and Russian by default), and a text field published.</summary>
    private static FakePlatform OnTextField(KeystrokeScript script, params LayoutInfo[] installed)
    {
        var platform = new FakePlatform(installed.Length == 0 ? [Layouts.Us, Layouts.Russian] : installed, Layouts.Us.Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    /// <summary>US current, US, Russian and Ukrainian installed, a text typed on US, and a text field published.</summary>
    private static FakePlatform OnTextFieldWithBothCyrillic(string typed) =>
        OnTextField(new KeystrokeScript().Type(typed, Layouts.Us), Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

    /// <summary>Russian current, US and Russian installed, and a text field published.</summary>
    private static FakePlatform OnRussianTextField(KeystrokeScript script)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Russian.Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    /// <summary>
    /// Runs the engine on the platform until the script has played, with the lexicons given (the fixture by default), the
    /// test's user data, en, ru and uk enabled, the thresholds given (the lowest by default) and the injector given (the
    /// platform's by default); with the pair rule on by default, else with the engine's default settings.
    /// </summary>
    private Engine Run(
        FakePlatform platform, TestLexicons? lexicons = null, Thresholds? thresholds = null, ITextInjector? injector = null, bool pairOn = true)
    {
        Engine engine = pairOn
            ? new Engine(
                platform.Keyboard,
                platform.Layouts,
                platform.Focus,
                injector ?? platform.Injector,
                platform.Verifier,
                platform.Selection,
                platform.Clipboard,
                lexicons ?? Fixture,
                _userData,
                TestLanguages.Enabled,
                thresholds ?? TestThresholds.Lowest,
                _diagnostics,
                platform.Time,
                _pairOn)
            : new Engine(
                platform.Keyboard,
                platform.Layouts,
                platform.Focus,
                injector ?? platform.Injector,
                platform.Verifier,
                lexicons ?? Fixture,
                _userData,
                TestLanguages.Enabled,
                thresholds ?? TestThresholds.Lowest,
                _diagnostics,
                platform.Time);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }

    /// <summary>Records every plan and passes it to the platform's injector.</summary>
    private sealed class RecordingInjector : ITextInjector
    {
        internal ITextInjector? Inner { get; set; }

        internal List<ReplacementPlan> Plans { get; } = [];

        public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Plans.Add(plan);
            return Inner!.ApplyAsync(plan, heldGate);
        }
    }
}
