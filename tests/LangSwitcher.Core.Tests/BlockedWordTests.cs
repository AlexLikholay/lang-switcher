using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A blocked word (ADR-0066, ticket 123) gives way to the text of the same keys in another script where that leads by 17.5,
/// <c>short.verified</c>'s act, over its best reading in every enabled language, the context included. Streams on the fake platform with
/// the committed thresholds; every word has the same log-probability per symbol, so that a lead is a difference of classes, and a
/// history of one language adds 6 to its words.
/// </summary>
public sealed class BlockedWordTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(params (string Language, string Word, byte Class)[] changed)
    {
        Dictionary<(string Language, string Word), byte> words = new()
        {
            [("en", "hello")] = 17, [("en", "tot")] = 5, [("en", "dbl")] = 3, [("en", "db")] = 3, [("en", "the")] = 26, [("en", "but")] = 26, [("en", "if")] = 24,
            [("en", "world")] = 24, [("en", "csy")] = 2,
            [("ru", "привет")] = 18, [("ru", "еще")] = 22, [("ru", "вид")] = 22, [("ru", "еру")] = 5, [("ru", "иге")] = 5, [("ru", "ша")] = 3, [("ru", "цщкдв")] = 1,
            [("ru", "сын")] = 24, [("ru", "добрый")] = 28,
            [("uk", "привіт")] = 18, [("uk", "потім")] = 18, [("uk", "ви")] = 22, [("uk", "вид")] = 21, [("uk", "еру")] = 6, [("uk", "ша")] = 4, [("uk", "сін")] = 22, [("uk", "добрій")] = 2,
        };
        foreach ((string language, string word, byte frequencyClass) in changed)
        {
            words[(language, word)] = frequencyClass;
        }

        var lexicons = new TestLexicons([.. words.Keys.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
        {
            UnlistedPerSymbol = -4.5,
        };
        foreach (((string language, string word), byte frequencyClass) in words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, -2 * (word.Length + 1));
        }

        return lexicons;
    }

    // On its own.

    [Theory]
    [InlineData("", "dbl ", "вид ")] // First in a field: 18 over dbl.
    [InlineData("слово ", "dbl ", "слово вид ")] // No sentence start is needed.
    [InlineData("", "Dbl ", "Вид ")]
    [InlineData("", "(dbl) ", "(вид) ")]
    [InlineData("", "hello dbl ", "hello dbl ")] // One English word before it.
    [InlineData("", "tot ", "tot ")] // 17 is not enough.
    [InlineData("", "hello tot ", "hello tot ")]
    [InlineData("", "csy ", "csy ")] // Two texts too close to each other.
    [InlineData("", "db ", "db ")] // A short word on no list stays alone, however far it is led.
    [InlineData("", "hello ", "hello ")]
    public void OnUs_AWordGivesWay_WhereItIsLedFarEnough(string surface, string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type(typed, Layouts.Us), surface);

        Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AfterRussian_TheContextAddsToTheLead()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("привет ", Layouts.Russian).SwitchLayout(Layouts.Us.Id).Type("tot ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal("привет еще ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData(6, "the ")] // 20 over the Ukrainian reading.
    [InlineData(9, "еру ")] // 17: the Ukrainian reading counts, though the Russian one is 21 behind.
    public void AWordOfBothCyrillicLanguages_IsWeighedByItsBestReading(byte ukrainianClass, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("еру ", Layouts.Russian));

        Run(platform, Words(("uk", "еру", ukrainianClass)));

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(expected == "the " ? 0 : 1, _diagnostics.CountOf(NoActionReason.SharedWord));
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguage_GivesWayToo()
    {
        // `иге` is Russian only: ADR-0036 keeps it on the Ukrainian layout.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("иге ", Layouts.Ukrainian));

        Run(platform, Words());

        Assert.Equal("but ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguage_HasThatLanguagesContext()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("привет ", Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type("иге ", Layouts.Ukrainian));

        Run(platform, Words());

        Assert.Equal("привет иге ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.OtherLanguageWord));
    }

    [Fact]
    public void ATextOfTheSameScript_IsLeftToThePreferredTwins()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій ", Layouts.Ukrainian));

        Run(platform, Words());

        Assert.Equal("добрій ", platform.Surface.Text);
    }

    [Fact]
    public void AWordThatStays_LabelsTheHistoryAsBefore()
    {
        // The label of `tot` keeps `dbl`.
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("tot dbl ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal("tot dbl ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void AListedShortWord_StaysInTheMiddleOfASentence_HoweverFarItLeads()
    {
        // `Lt` gives way to `Де` at a sentence start alone (ADR-0063).
        TestLexicons lexicons = Words(("en", "Lt", 1), ("uk", "де", 40)).WithShortWord("uk", "де", "en");
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("xx Lt ", Layouts.Us));

        Run(platform, lexicons);

        Assert.Equal("xx Lt ", platform.Surface.Text);
    }

    [Fact]
    public void ATextOfMoreKeysThanTheWord_IsNoneItGivesWayTo()
    {
        // The quote key types э: `этот` is a word of other keys than `njn`. The comma key is another matter (ADR-0067).
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("'njn ", Layouts.Us));

        Run(platform, Words(("en", "njn", 1), ("ru", "этот", 40)));

        Assert.Equal("'njn ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(3, "tot ", "еще ")] // 20, and the history is not yet strongly Ukrainian.
    [InlineData(4, "tot ", "tot ")] // An unseen twin (ADR-0038): `еще` is no Ukrainian word.
    public void AStrongHistoryOfAnUnseenTwin_KeepsTheWord(int ukrainianWords, string typed, string expected)
    {
        string before = string.Concat(Enumerable.Repeat("привіт ", ukrainianWords));
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(before, Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type(typed, Layouts.Us));

        Run(platform, Words(("en", "tot", 2)));

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    [Fact]
    public void APreferredTwin_WinsOverTheOtherTextOfItsScript()
    {
        // ADR-0063: without the list `сын` and `сін` are too close to each other.
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("csy ", Layouts.Us));

        Run(platform, Words().WithPreferredTwin("ru", "сын", "en"));

        Assert.Equal("сын ", platform.Surface.Text);
    }

    [Fact]
    public void AScoredBlockedWordThatStays_StaysForItsOwnReason()
    {
        // EvalHarness's replay decides with it: the reason tells whether it labels the history.
        var scored = new ScoredToken(
            "en",
            [new ScoreTerms(10, -2, false)],
            [[new ScoredLayout(Layouts.Russian.Id, "ru", "Cyrillic", new ScoreTerms(20, -2, false))]],
            ThresholdSetId.BlockedWord)
        { Vetoed = NoActionReason.SharedWord };

        ScoreChoice choice = scored.Choose(TestThresholds.Committed.Weights, TestThresholds.Committed[ThresholdSetId.BlockedWord], [], new Dictionary<string, ManualLayout>());

        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.SharedWord), choice);
    }

    [Fact]
    public void TheThresholds_AreTheHigherActAndTheOtherSetsMargin()
    {
        Assert.Equal(new ThresholdSet(17.5, 5.5), TestThresholds.Committed[ThresholdSetId.BlockedWord]);
        Assert.Equal(new ThresholdSet(9, 3), Thresholds.BlockedOf(new ThresholdSet(9, 30), new ThresholdSet(8, 3)));
        Assert.Equal(new ThresholdSet(14, 6), Thresholds.BlockedOf(new ThresholdSet(9, 30), new ThresholdSet(14, 6)));
    }

    // A listed word at a sentence start (ADR-0069): `the` over `еру`, 17 without context.

    [Theory]
    [InlineData("", "еру ", "the ")]
    [InlineData("", "Еру ", "The ")]
    [InlineData("слово\n", "еру ", "слово\nthe ")] // The first word of a line (ADR-0064).
    [InlineData("", "ы. еру ", "ы. the ")] // After a sentence end, no label in the history.
    [InlineData("слово ", "еру ", "слово еру ")] // Only reading tells that it is no start.
    [InlineData("", "ы еру ", "ы еру ")]
    [InlineData("", "привет. еру ", "привет. еру ")] // A label of a language that has `еру`.
    public void AListedWord_GivesWayAtASentenceStart_WhereNoLabelIsOfALanguageThatHasTheTypedWord(string surface, string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(typed, Layouts.Russian), surface);

        Run(platform, Listed());

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(expected.EndsWith("еру ", StringComparison.Ordinal) ? 1 : 0, _diagnostics.CountOf(NoActionReason.SharedWord));
    }

    [Fact]
    public void AListedWord_StaysAfterALabelOfTheOtherLanguageThatHasTheTypedWord()
    {
        // A new line of the same message: a sentence start whose history is Ukrainian.
        KeystrokeScript script = new KeystrokeScript()
            .Type("привіт", Layouts.Ukrainian).Press(KeyKind.Enter, ModifierState.Shift).SwitchLayout(Layouts.Russian.Id).Type("еру ", Layouts.Russian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Listed());

        Assert.Equal("привіт\nеру ", platform.Surface.Text);
    }

    [Fact]
    public void AListedWord_GivesNoWayToATextOfTheSameScript()
    {
        // Between Russian and Ukrainian a preferred twin does (ADR-0063).
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій ", Layouts.Ukrainian));

        Run(platform, Words().WithSentenceStartWord("ru", "добрый", "uk"));

        Assert.Equal("добрій ", platform.Surface.Text);
    }

    [Fact]
    public void AListedWord_IsListedForTheLayoutsLanguageAlone()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("еру ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "еру", 9)).WithSentenceStartWord("en", "the", "ru"));

        Assert.Equal("еру ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(20, "the ")] // 6 over the Ukrainian reading.
    [InlineData(21, "еру ")] // 5: under the margin, though the Russian reading is 21 behind.
    public void AListedWord_LeadsEveryReadingByTheMargin(byte ukrainianClass, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("еру ", Layouts.Russian));

        Run(platform, Words(("uk", "еру", ukrainianClass)).WithSentenceStartWord("en", "the", "ru", "uk"));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AListedWordInTheUsersDictionary_NeedsTheMarginWithoutItsBoost()
    {
        _ = _userData.WithWord("en", "the");
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("еру ", Layouts.Russian));

        Run(platform, Words(("uk", "еру", 21)).WithSentenceStartWord("en", "the", "ru", "uk"));

        Assert.Equal("еру ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("ru")]
    [InlineData("uk")]
    public void ATypedWordOfTheUsersDictionary_StaysAtASentenceStart(string language)
    {
        _ = _userData.WithWord(language, "еру");
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("еру ", Layouts.Russian));

        Run(platform, Listed());

        Assert.Equal("еру ", platform.Surface.Text);
    }

    [Fact]
    public void AListedWordThatLeadsAsABlockedWord_NeedsNoSentenceStart()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("еру ", Layouts.Russian), "слово ");

        Run(platform, Words().WithSentenceStartWord("en", "the", "ru", "uk")); // 20.

        Assert.Equal("слово the ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndoOfAListedWord_RestoresTheTypedOne()
    {
        KeystrokeScript script = new KeystrokeScript()
            .Type("еру ", Layouts.Russian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nеру ", Layouts.Russian);
        FakePlatform platform = On(Layouts.Russian, script);

        Run(platform, Listed());

        Assert.Equal("еру\nеру ", platform.Surface.Text);
        Assert.Equal([("ru", "en")], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    private static TestLexicons Listed() => Words(("uk", "еру", 9)).WithSentenceStartWord("en", "the", "ru", "uk");

    // The conditions of ADR-0063.

    [Fact]
    public void TheConversion_NeedsTheVerifiersAnswer()
    {
        Assert.True(new Decision.Convert("ru", new ReplacementPlan(3, "вид", BoundaryKind.Space, null, "dbl"), ThresholdSetId.BlockedWord).NeedsVerification);
    }

    [Theory]
    [InlineData("цщкдв ", "world ")]
    [InlineData("ЦЩКДВ ", "ЦЩКДВ ")]
    public void InAllCaps_AWordStays(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(typed, Layouts.Russian));

        Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_AWordStays()
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("hello\ndbl ", Layouts.Us), focus: FocusSnapshots.UnreadableTextField);

        Run(platform, Words());

        Assert.Equal("hello\ndbl ", platform.Surface.Text);
    }

    [Fact]
    public void WithTheStrictProfile_AWordStays()
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("dbl ", Layouts.Us));
        AppProfiles strict = AppProfiles.Parse($$"""{ "format": 1, "profiles": [{ "processes": ["{{FocusSnapshots.TextField.ProcessName}}"], "mode": "strict" }] }""");

        Run(platform, Words(), strict);

        Assert.Equal("dbl ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("ru")]
    [InlineData("uk")]
    public void AWordOfTheUsersDictionary_Stays_InWhicheverLanguage(string language)
    {
        _ = _userData.WithWord(language, "цщкдв");
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("цщкдв ", Layouts.Russian));

        Run(platform, Words(("en", "world", 40)));

        Assert.Equal("цщкдв ", platform.Surface.Text);
    }

    [Fact]
    public void ATargetInTheUsersDictionary_NeedsTheLeadWithoutItsBoost()
    {
        // ADR-0043: such a word needs no Evidence, but the veto holds for it; `еще` leads by 17.
        _ = _userData.WithWord("ru", "еще");
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("tot ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal("tot ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndo_RestoresTheWord_AndRecordsItsExceptions()
    {
        KeystrokeScript script = new KeystrokeScript()
            .Type("dbl ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\ndbl ", Layouts.Us);
        FakePlatform platform = On(Layouts.Us, script);

        Run(platform, Words());

        Assert.Equal("dbl\ndbl ", platform.Surface.Text);
        Assert.Equal([("en", "ru"), ("en", "uk")], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    [Fact]
    public void AnUndoOfAWordOfAnotherLanguage_RecordsItsException()
    {
        KeystrokeScript script = new KeystrokeScript()
            .Type("иге ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nиге ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Words());

        Assert.Equal("иге\nиге ", platform.Surface.Text);
    }

    // In the retroactive pair.

    [Fact]
    public void ABlockedWordThatGivesWay_TakesTheShortWordsBeforeIt()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ш ша еру ", Layouts.Russian));

        Run(platform, Words(("en", "i", 24)));

        Assert.Equal("i if the ", platform.Surface.Text);
    }

    [Fact]
    public void WithThePairOff_ABlockedWordConvertsAlone()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ш ша еру ", Layouts.Russian));

        Run(platform, Words(("en", "i", 24)), pairOn: false);

        Assert.Equal("ш ша the ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("db gjnsv ", "привіт ви потім ")]
    [InlineData("hello db gjnsv ", "привіт hello db потім ")] // Half of the labels are English: 19.
    public void AfterUkrainian_AShortWordJoinsThePair_InTheMiddleOfASentence(string typed, string expected)
    {
        FakePlatform platform = AfterUkrainian(typed);

        // 16 without context.
        Run(platform, Words(("en", "db", 6)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AfterEnglish_AShortWordStaysOutOfThePair()
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("hello db gjnsv ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal("hello db потім ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(4, "hello if world ")] // 24 + 6 over `ша`.
    [InlineData(13, "hello ша world ")] // 17 over its Ukrainian reading.
    public void AShortWordOfBothCyrillicLanguages_JoinsThePair_ByItsBestReading(byte ukrainianClass, string expected)
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("hello ", Layouts.Us).SwitchLayout(Layouts.Russian.Id).Type("ша цщкдв ", Layouts.Russian));

        Run(platform, Words(("uk", "ша", ukrainianClass)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AShortWordOfTheUsersDictionary_StaysOutOfThePair()
    {
        _ = _userData.WithWord("en", "db");
        FakePlatform platform = AfterUkrainian("db gjnsv ");

        Run(platform, Words(("uk", "ви", 60)));

        Assert.Equal("привіт db потім ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("db gjnsv ", "привіт db потім ")] // Nothing the buffer knows is before it.
    [InlineData("xx db gjnsv ", "привіт xx db потім ")]
    public void AShortWordInTheUsersDictionary_NeedsTheLeadWithoutItsBoost(string typed, string expected)
    {
        _ = _userData.WithWord("uk", "ви");
        FakePlatform platform = AfterUkrainian(typed);

        Run(platform, Words(("en", "db", 11))); // 17 with the context.

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void WithTheStrictProfile_AShortWordStaysOutOfThePair()
    {
        FakePlatform platform = AfterUkrainian("db gjnsv ");
        AppProfiles strict = AppProfiles.Parse($$"""{ "format": 1, "profiles": [{ "processes": ["{{FocusSnapshots.TextField.ProcessName}}"], "mode": "strict" }] }""");

        Run(platform, Words(), strict);

        Assert.Equal("привіт db потім ", platform.Surface.Text);
    }

    private static FakePlatform AfterUkrainian(string typed) =>
        On(Layouts.Ukrainian, new KeystrokeScript().Type("привіт ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type(typed, Layouts.Us));

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, string surface = "", FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform(_three, current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private void Run(FakePlatform platform, TestLexicons lexicons, AppProfiles? profiles = null, bool pairOn = true)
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
            TestThresholds.Committed,
            _diagnostics,
            platform.Time,
            new EngineSettings { UndosBeforeException = 1, RetroactivePairCorrection = pairOn, Profiles = profiles ?? AppProfiles.BuiltIn });
        EngineThread.RunUntilStopped(engine);
    }
}
