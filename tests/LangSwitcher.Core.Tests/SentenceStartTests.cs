using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Short words the current language's lexicon blocks, at a sentence start (ADR-0056, ticket 112): there a word of the
/// current language gives way, in the retroactive pair and, for a listed sentence-start word, on its own; elsewhere it stays.
/// A sentence start is after <c>.</c>, <c>!</c>, <c>?</c>, <c>…</c> or Enter, or where nothing is before the word in its field.
/// Streams on the fake platform with the lexicons {en: vs, is, hello; ru: мы, пошли, привет, ты; uk: ми, ті, пішли}; <c>мы</c> is
/// listed from en in ru, <c>ми</c> in uk; the lowest thresholds, the pair on, unless a test says otherwise.
/// </summary>
public sealed class SentenceStartTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    /// <summary>The lowest thresholds, but for the pair's Margin: <c>ты</c> leads <c>ті</c> by 3.</summary>
    private static readonly Thresholds _pairMarginOfSix = PairMarginOf(6);

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Unlisted => new TestLexicons(
            ("en", ["vs", "vb", "is", "hello"]), ("ru", ["мы", "пошли", "привет", "ты", "так"]), ("uk", ["ми", "ті", "пішли", "так"]))
        .WithClass("en", "vs", 11).WithClass("en", "vb", 11).WithClass("en", "is", 24).WithClass("en", "hello", 20)
        .WithClass("ru", "мы", 22).WithClass("ru", "пошли", 20).WithClass("ru", "привет", 20).WithClass("ru", "ты", 22).WithClass("ru", "так", 20)
        .WithClass("uk", "ми", 22).WithClass("uk", "ті", 19).WithClass("uk", "пішли", 20).WithClass("uk", "так", 20);

    private static TestLexicons Listed => Unlisted.WithSentenceStartWord("ru", "мы", "en").WithSentenceStartWord("uk", "ми", "en");

    // The pair.

    [Theory]
    [InlineData("", "vs gjikb ", "мы пошли ")] // The first word of a field.
    [InlineData("", "Vs gjikb ", "Мы пошли ")]
    [InlineData("", "hello\nvs gjikb ", "hello\nмы пошли ")] // After Enter.
    [InlineData("", "hello. vs gjikb ", "hello. мы пошли ")]
    [InlineData("", "hello! vs gjikb ", "hello! мы пошли ")]
    [InlineData("", "hello? vs gjikb ", "hello? мы пошли ")]
    [InlineData("", "hello vs gjikb ", "hello vs пошли ")] // In the middle of a sentence.
    [InlineData("", "hello, vs gjikb ", "hello, vs пошли ")]
    [InlineData("", "hello.  vs gjikb ", "hello.  vs пошли ")] // An empty token is before it: no known start.
    [InlineData("hello ", "vs gjikb ", "hello vs пошли ")] // Text the buffer never saw is before it.
    [InlineData("hello. ", "vs gjikb ", "hello. vs пошли ")] // Only what the buffer saw ends a sentence.
    [InlineData(" ", "vs gjikb ", " vs пошли ")]
    [InlineData("hello\n", "vs gjikb ", "hello\nмы пошли ")] // The first word of a line whose start the buffer never saw (ADR-0064).
    [InlineData("hello\n ", "vs gjikb ", "hello\n vs пошли ")]
    public void ThePairsShortWordThatIsAWord_GivesWayAtASentenceStartAlone(string surface, string typed, string expected)
    {
        FakePlatform platform = On(surface, new KeystrokeScript().Type(typed, Layouts.Us));

        Run(platform, Unlisted);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AfterAConvertedTextThatEndsASentence_TheShortWordGivesWay_ThoughItsKeysTypeNoFullStopOnTheLayoutKept()
    {
        // `nfr/` on US becomes `так.` with US kept: the text on screen ends the sentence, its keys on US do not.
        FakePlatform platform = On("", new KeystrokeScript().Type("nfr/ vs gjikb ", Layouts.Us), _three);

        Run(platform, Unlisted);

        Assert.Equal("так. мы пошли ", platform.Surface.Text);
    }

    [Fact]
    public void AWordRetypedAfterItsSentencesEndWasDeleted_IsAtNoKnownStart()
    {
        KeystrokeScript script = new KeystrokeScript().Type("hello. ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type(" vs gjikb ", Layouts.Us);
        FakePlatform platform = On("", script);

        Run(platform, Unlisted);

        Assert.Equal("hello vs пошли ", platform.Surface.Text);
    }

    [Fact]
    public void AWordOfTheCurrentLanguage_DoesNotGiveWay_ToALongerWordTypedWithItsPunctuation()
    {
        // `vs.` is `мыю` in Russian, where the dot key types ю: other keys than the word `vs` has.
        TestLexicons lexicons = new TestLexicons(("en", ["vs"]), ("ru", ["мыю", "пошли"])).WithClass("ru", "мыю", 22).WithClass("ru", "пошли", 20);
        FakePlatform platform = On("", new KeystrokeScript().Type("vs. gjikb ", Layouts.Us));

        Run(platform, lexicons);

        Assert.Equal("vs. пошли ", platform.Surface.Text);
    }

    [Fact]
    public void WithThePairOff_NothingChanges()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("vs gjikb ", Layouts.Us));

        Run(platform, Unlisted, pairOn: false);

        Assert.Equal("vs пошли ", platform.Surface.Text);
    }

    [Fact]
    public void AMoreFrequentWordOfTheCurrentLanguage_StaysAtASentenceStart_ByThePairsEvidence()
    {
        TestLexicons lexicons = Unlisted.WithClass("en", "vs", 24);
        FakePlatform platform = On("", new KeystrokeScript().Type("vs gjikb ", Layouts.Us));

        Run(platform, lexicons);

        Assert.Equal("vs пошли ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_TheFirstWordOfAFieldIsNoSentenceStart_AfterEnterItIs()
    {
        FakePlatform first = On("", new KeystrokeScript().Type("vs gjikb ", Layouts.Us), focus: FocusSnapshots.UnreadableTextField);
        FakePlatform afterEnter = On("", new KeystrokeScript().Type("hello\nvs gjikb ", Layouts.Us), focus: FocusSnapshots.UnreadableTextField);

        Run(first, Unlisted);
        Run(afterEnter, Unlisted);

        Assert.Equal("vs пошли ", first.Surface.Text);
        Assert.Equal("hello\nмы пошли ", afterEnter.Surface.Text);
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguage_StaysAtASentenceStartToo()
    {
        // ADR-0036 is not lifted: here `vs` is no word of en but one of uk.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["мы", "пошли"]), ("uk", ["vs"])).WithClass("ru", "мы", 22).WithClass("ru", "пошли", 20);
        FakePlatform platform = On("", new KeystrokeScript().Type("vs gjikb ", Layouts.Us));

        Run(platform, lexicons);

        Assert.Equal("vs пошли ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndoOfThePair_RestoresBothWords_AndTheShortWordStaysAsTyped()
    {
        KeystrokeScript script = new KeystrokeScript().Type("vs gjikb ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace);
        FakePlatform platform = On("", script);

        Run(platform, Unlisted);

        Assert.Equal("vs gjikb", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    // On its own.

    [Theory]
    [InlineData("", "vs ", "мы ")]
    [InlineData("", "Vs ", "Мы ")]
    [InlineData("", "vs? ", "мы, ")]
    [InlineData("", "hello\nvs ", "hello\nмы ")]
    [InlineData("", "hello. vs ", "hello. мы ")]
    [InlineData("", "hello vs ", "hello vs ")]
    [InlineData("hello ", "vs ", "hello vs ")]
    [InlineData("\n", "vs ", "\nмы ")] // An application may show a line break before the first word of an empty field (ADR-0064).
    [InlineData("\t", "vs ", "\tvs ")]
    [InlineData("", "VS ", "VS ")]
    [InlineData("", "is ", "is ")]
    public void AListedSentenceStartWord_ConvertsOnItsOwn_AtASentenceStartAlone(string surface, string typed, string expected)
    {
        FakePlatform platform = On(surface, new KeystrokeScript().Type(typed, Layouts.Us));

        Run(platform, Listed, pairOn: false);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void TheFirstWordOfAField_IsReadOnce()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("vs ", Layouts.Us));

        Run(platform, Listed);

        Assert.Equal("мы ", platform.Surface.Text);
        Assert.Single(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void ASentenceStartWordThatStays_IsCountedAsAShortWord()
    {
        FakePlatform platform = On("hello ", new KeystrokeScript().Type("vs ", Layouts.Us));

        Run(platform, Listed);

        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.ShortWord));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void ASentenceStartWordTypedAfterADeletion_ThatIsNotAllTheText_IsCountedAsIncomplete()
    {
        // The Backspace deleted text the buffer never saw: the token may join what is left of it (ADR-0043).
        FakePlatform platform = On("hello ", new KeystrokeScript().Press(KeyKind.Backspace).Type("vs ", Layouts.Us));

        Run(platform, Listed);

        Assert.Equal("hellovs ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    [Fact]
    public void ASentenceStartWordTypedAfterAllTheTextWasDeleted_Converts()
    {
        FakePlatform platform = On("x", new KeystrokeScript().Press(KeyKind.Backspace).Type("vs ", Layouts.Us));

        Run(platform, Listed);

        Assert.Equal("мы ", platform.Surface.Text);
    }

    [Fact]
    public void AWordOfTheCurrentLanguageThatIsNotListed_StaysOnItsOwn()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("vs ", Layouts.Us));

        Run(platform, Unlisted);

        Assert.Equal("vs ", platform.Surface.Text);
    }

    [Fact]
    public void ALayoutWhosePackDoesNotListTheWord_IsNoCandidate_TheListingOneIsSwitchedTo()
    {
        // `vb` is `ми` on both Cyrillic layouts, a word of both here; only uk lists it.
        TestLexicons lexicons = new TestLexicons(("en", ["vb"]), ("ru", ["ми"]), ("uk", ["ми"])).WithClass("ru", "ми", 20).WithClass("uk", "ми", 20).WithSentenceStartWord("uk", "ми", "en");
        FakePlatform platform = On("", new KeystrokeScript().Type("vb ", Layouts.Us), _three);

        Run(platform, lexicons);

        Assert.Equal("ми ", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_ASentenceStartWordStays_EvenAfterEnter()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("hello\nvs ", Layouts.Us), focus: FocusSnapshots.UnreadableTextField);

        Run(platform, Listed);

        Assert.Equal("hello\nvs ", platform.Surface.Text);
    }

    [Fact]
    public void ASentenceStartWord_DecidesWithNormalVerified_NotWithTheShortSet()
    {
        Thresholds thresholds = TestThresholds.Lowest.WithShortVerified(new ThresholdSet(1_000, 1_000));
        FakePlatform platform = On("", new KeystrokeScript().Type("vs ", Layouts.Us));

        Run(platform, Listed, thresholds: thresholds);

        Assert.Equal("мы ", platform.Surface.Text);
    }

    [Fact]
    public void AfterAnUndo_TheWordStaysAsTyped_AndTheRuleOfUndosRecordsItsException()
    {
        KeystrokeScript script = new KeystrokeScript().Type("vs ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nvs ", Layouts.Us);
        FakePlatform platform = On("", script);

        Run(platform, Listed);

        // One undo is enough here (UndosBeforeException = 1): the second `vs`, after Enter, stays by the exception.
        Assert.Equal("vs\nvs ", platform.Surface.Text);
    }

    [Fact]
    public void AfterAnUndo_AListedShortWordsExceptionIsRecordedToo()
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["на"])).WithClass("ru", "на", 25).WithShortWord("ru", "на", "en");
        KeystrokeScript script = new KeystrokeScript().Type("yf ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type(" yf ", Layouts.Us);
        FakePlatform platform = On("", script);

        Run(platform, lexicons, TestThresholds.LowestWithShortWords);

        Assert.Equal("yf yf ", platform.Surface.Text);
    }

    // A listed short word whose as-typed text is a word (ADR-0063, decision 4): `Де` over `Lt`, with the classes of the real packs.

    [Theory]
    [InlineData("", "Lt ", "Де ")] // The first word of a field.
    [InlineData("", "Lt? ", "Де, ")]
    [InlineData("", "hello\nLt ", "hello\nДе ")] // Enter ends the message, its history too.
    [InlineData("", "hello. Lt ", "hello. Lt ")] // The English label keeps it.
    [InlineData("", "xx Lt ", "xx Lt ")] // In the middle of a sentence.
    [InlineData("\n", "Lt ", "\nДе ")]
    [InlineData("hello ", "Lt ", "hello Lt ")] // Text the buffer never saw is before it.
    [InlineData("", "-Lt ", "-Lt ")]
    [InlineData("", "LT ", "LT ")]
    public void AListedShortWord_WinsOverAWordOfTheCurrentLanguage_AtASentenceStartAlone(string surface, string typed, string expected)
    {
        FakePlatform platform = On(surface, new KeystrokeScript().Type(typed, Layouts.Us), _three);

        Run(platform, De(classOfLt: 17), TestThresholds.Committed);

        // `де` is a word of ru too, which does not list it: the language is Ukrainian.
        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(expected.Contains("Де", StringComparison.Ordinal) ? Layouts.Ukrainian.Id : Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void OnTheLineAfterTheUsersOwnSwitch_TheListedShortWordWinsAgain()
    {
        // The switch makes the buffer forget the Enter; the text read shows the line break (ADR-0064).
        KeystrokeScript script = new KeystrokeScript().Type("Lt ", Layouts.Us).Type("\n", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type("Lt ", Layouts.Us);
        FakePlatform platform = On("", script, _three);

        Run(platform, De(classOfLt: 17), TestThresholds.Committed);

        Assert.Equal("Де \nДе ", platform.Surface.Text);
    }

    [Fact]
    public void AListedShortWord_CloserThanTheMargin_LeavesTheWordOfTheCurrentLanguage_VetoedAsBefore()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("Lt ", Layouts.Us), _three);

        Run(platform, De(classOfLt: 18), TestThresholds.Committed);

        Assert.Equal("Lt ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void AListedShortWordThatWon_IsUndone_AndRecordsItsException()
    {
        KeystrokeScript script = new KeystrokeScript().Type("Lt ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nLt ", Layouts.Us);
        FakePlatform platform = On("", script, _three);

        Run(platform, De(classOfLt: 17), TestThresholds.Committed);

        Assert.Equal("Lt\nLt ", platform.Surface.Text);
        Assert.Contains(_userData.Exceptions, exception => (exception.From, exception.To) == ("en", "uk"));
    }

    /// <summary><c>де</c> of class 21 listed in uk from en, and <c>Lt</c> of the class given, which it leads by 6 at class 17.</summary>
    private static TestLexicons De(byte classOfLt) =>
        new TestLexicons(("en", ["Lt", "hello"]), ("ru", ["де"]), ("uk", ["де"]))
            .WithClass("ru", "де", 21).WithLogProb("ru", "Де", -6).WithClass("en", "Lt", classOfLt).WithClass("en", "hello", 20).WithClass("uk", "де", 21)
            .WithLogProb("en", "Lt", -9).WithLogProb("uk", "Де", -6).WithShortWord("uk", "де", "en");

    // The pair's Margin (ADR-0056, decision 5).

    [Fact]
    public void WhereTheLongWordNamesItsLanguage_AShortWordsTextOfAnotherLanguage_IsNoRival()
    {
        // `ns` is `ты` in Russian and `ті` in Ukrainian; `привет` is Russian alone.
        FakePlatform platform = On("", new KeystrokeScript().Type("ns ghbdtn ", Layouts.Us), _three);

        Run(platform, Unlisted, _pairMarginOfSix);

        Assert.Equal("ты привет ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheLongWordNamesNoLanguage_TheTextOfTheOtherLanguage_IsARivalStill()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("ns nfr ", Layouts.Us), _three);

        Run(platform, Unlisted, _pairMarginOfSix);

        Assert.Equal("ns так ", platform.Surface.Text);
    }

    private static Thresholds PairMarginOf(double margin)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var typo = new TypoThresholdSets(lowest, lowest, lowest);
        return new Thresholds(new ScoringWeights(1, 1, 1, 1, 1), lowest, lowest, lowest, lowest, new ThresholdSet(double.Epsilon, margin), typo, typo);
    }

    private static FakePlatform On(string surface, KeystrokeScript script, LayoutInfo[]? installed = null, FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform(installed ?? [Layouts.Us, Layouts.Russian], Layouts.Us.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private void Run(FakePlatform platform, TestLexicons lexicons, Thresholds? thresholds = null, bool pairOn = true)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons,
            _userData,
            TestLanguages.Enabled,
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            new EngineSettings { RetroactivePairCorrection = pairOn, UndosBeforeException = 1 });
        EngineThread.RunUntilStopped(engine);
    }
}
