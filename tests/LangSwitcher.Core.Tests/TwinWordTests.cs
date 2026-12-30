using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A word of the current language gives way to its twin, the text of the same keys in another language of its script, in a message that is strongly of
/// that language (ADR-0070, ticket 127). Streams on the fake platform with the committed thresholds (act 10.75); every word has the same log-probability per symbol, so
/// that a lead is a difference of classes, and a history of one language adds 6 to its words.
/// </summary>
public sealed class TwinWordTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(params (string Language, string Word, byte Class)[] changed)
    {
        Dictionary<(string Language, string Word), byte> words = new()
        {
            [("en", "hello")] = 17,
            [("ru", "привет")] = 18, [("ru", "буквы")] = 15, [("ru", "вы")] = 24, [("ru", "добрый")] = 16, [("ru", "мыло")] = 9,
            [("uk", "привіт")] = 18, [("uk", "потім")] = 18, [("uk", "букві")] = 9, [("uk", "добрій")] = 9, [("uk", "міло")] = 15,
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

    [Theory]
    [InlineData(4, "букві ", "буквы ")]
    [InlineData(4, "Букві ", "Буквы ")]
    [InlineData(4, "(букві) ", "(буквы) ")]
    [InlineData(8, "букві ", "буквы ")]
    [InlineData(3, "букві ", "букві ")] // Too few labels.
    [InlineData(0, "букві ", "букві ")] // First in a message.
    public void AfterRussian_AWordOnTheUkrainianLayoutGivesWay(int russianWords, string typed, string expected)
    {
        FakePlatform platform = AfterRussian(russianWords, typed);

        Run(platform, Words());

        Assert.Equal(Repeat("привет ", russianWords) + expected, platform.Surface.Text);
        Assert.Equal(expected.Contains('ы', StringComparison.Ordinal) ? Layouts.Russian.Id : Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData(4, "міло ")]
    [InlineData(3, "мыло ")]
    public void AfterUkrainian_AWordOnTheRussianLayoutGivesWay(int ukrainianWords, string expected)
    {
        string before = Repeat("привіт ", ukrainianWords);
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(before, Layouts.Ukrainian).SwitchLayout(Layouts.Russian.Id).Type("мыло ", Layouts.Russian));

        Run(platform, Words());

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(10, "буквы ")] // 5, and 6 of the context.
    [InlineData(11, "букві ")] // 10 is under the act.
    public void TheTwin_NeedsTheActOfAnyConversion(byte typedClass, string expected)
    {
        FakePlatform platform = AfterRussian(4, "букві ");

        Run(platform, Words(("uk", "букві", typedClass)));

        Assert.Equal(Repeat("привет ", 4) + expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(1, "буквы ")] // 4 of 5 labels.
    [InlineData(2, "букві ")] // 4 of 6.
    public void ThreeQuartersOfTheLabels_AreOfTheTwinsLanguage(int ukrainianWords, string expected)
    {
        string before = Repeat("привіт ", ukrainianWords);
        KeystrokeScript script = new KeystrokeScript().Type(before, Layouts.Ukrainian)
            .SwitchLayout(Layouts.Russian.Id).Type(Repeat("привет ", 4), Layouts.Russian)
            .SwitchLayout(Layouts.Ukrainian.Id).Type("букві ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Words(("ru", "буквы", 40))); // The lead alone is enough.

        Assert.Equal(before + Repeat("привет ", 4) + expected, platform.Surface.Text);
    }

    [Fact]
    public void AfterAWordOfTheLayoutsLanguage_TheNextOneStays()
    {
        // A quotation: `потім` labels the history Ukrainian, though 7 of its 8 labels are Russian.
        FakePlatform platform = AfterRussian(7, "потім букві ");

        Run(platform, Words(("ru", "буквы", 40)));

        Assert.Equal(Repeat("привет ", 7) + "потім букві ", platform.Surface.Text);
        Assert.Equal(9, _diagnostics.CountOf(NoActionReason.Veto)); // It stays for its own reason.
    }

    [Fact]
    public void AfterEnter_ANewMessageHasNoLanguageYet()
    {
        KeystrokeScript script = new KeystrokeScript().Type(Repeat("привет ", 4) + "привет\n", Layouts.Russian)
            .SwitchLayout(Layouts.Ukrainian.Id).Type("букві ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Russian, script);

        Run(platform, Words());

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AWordOfBothLanguages_Stays()
    {
        FakePlatform platform = AfterRussian(4, "букві ");

        Run(platform, Words(("ru", "букві", 1), ("ru", "буквы", 40)));

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.SharedWord));
    }

    [Fact]
    public void AShortWordThatAListLetsTheRulesJudge_GivesWayAsAnyTwin()
    {
        // `ds` is listed from the Ukrainian layout (ADR-0049); since ADR-0078 two letters give way too.
        FakePlatform platform = AfterRussian(4, "ві ");

        Run(platform, Words(("uk", "ві", 1), ("en", "ds", 1)).WithShortWord("en", "ds", "uk"));

        Assert.EndsWith("вы ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "вы буквы ")]
    [InlineData(false, "ві буквы ")]
    public void AWordThatGivesWay_TakesTheShortWordBeforeIt_WithThePairOn(bool pairOn, string expected)
    {
        FakePlatform platform = AfterRussian(4, "ві букві ");

        Run(platform, Words(), pairOn: pairOn);

        Assert.Equal(Repeat("привет ", 4) + expected, platform.Surface.Text);
    }

    [Fact]
    public void APreferredTwin_WhoseWordStartsNoSentence_GivesWayAsAnyTwin()
    {
        // Right after the user's switch only reading tells that `добрій` starts no sentence (ADR-0063); the message is Russian all the same.
        FakePlatform platform = AfterRussian(4, "добрій ");

        Run(platform, Words().WithPreferredTwin("ru", "добрый", "en", "uk"));

        Assert.Equal(Repeat("привет ", 4) + "добрый ", platform.Surface.Text);
    }

    [Fact]
    public void ATextOfAnotherScript_NeedsABlockedWordsLead()
    {
        // `туче` is `next`: it leads by 7, and by 13 after English; ADR-0066 asks for 17.5.
        string before = Repeat("hello ", 4);
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type(before, Layouts.Us).SwitchLayout(Layouts.Russian.Id).Type("туче ", Layouts.Russian));

        Run(platform, Words(("ru", "туче", 10), ("en", "next", 17)));

        Assert.Equal(before + "туче ", platform.Surface.Text);
    }

    [Fact]
    public void ATextOfMoreKeysThanTheWord_IsNoTwin()
    {
        // The key left of Z types ґ in Ukrainian and \ in Russian: `мілоґ` is a word of other keys than `мыло`.
        string before = Repeat("привіт ", 4);
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(before, Layouts.Ukrainian).SwitchLayout(Layouts.Russian.Id).Type("мілоґ ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "мілоґ", 40)));

        Assert.Equal(before + "мыло\\ ", platform.Surface.Text);
    }

    [Fact]
    public void AnotherLayoutOfTheSameLanguage_TypesNoTwin()
    {
        // A second Ukrainian layout that types ы where the first types і, as a phonetic layout types other letters.
        var second = new LayoutInfo(new LayoutId("test:uk-second"), "uk", Layouts.Russian.Map);
        var platform = new FakePlatform([Layouts.Us, Layouts.Ukrainian, second], Layouts.Ukrainian.Id, new KeystrokeScript().Type(Repeat("привіт ", 4) + "букві ", Layouts.Ukrainian));
        platform.Focus.Publish(FocusSnapshots.TextField);

        Run(platform, Words(("uk", "буквы", 40)));

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
    }

    // What the observer sees, which EvalHarness's replay decides again.

    [Fact]
    public void WhereABlockedWordsRuleScoredTheWordToo_TheObserverSeesTheTwinThatConverts()
    {
        // `міло` is `vskj` on US, a word here, which leads too little.
        var observer = new RecordingObserver();
        FakePlatform platform = AfterRussian(4, "міло ");

        Run(platform, Words(("uk", "міло", 1), ("ru", "мыло", 9), ("en", "vskj", 9)), observer: observer);

        Assert.EndsWith("мыло ", platform.Surface.Text, StringComparison.Ordinal);
        Assert.Equal(ThresholdSetId.TwinWord, observer.Last!.Set);
    }

    [Fact]
    public void WhereAPreferredTwinConvertsAtASentenceStart_TheObserverSeesThatToken()
    {
        var observer = new RecordingObserver();
        FakePlatform platform = AfterRussian(4, "добрій ");

        Run(platform, Words().WithPreferredTwin("ru", "добрый", "en", "uk"), observer: observer);

        Assert.Equal(ThresholdSetId.NormalVerified, observer.Last!.Set);
    }

    // The conditions of ADR-0066.

    [Fact]
    public void TheConversion_NeedsTheVerifiersAnswer()
    {
        Assert.True(new Decision.Convert("ru", new ReplacementPlan(5, "буквы", BoundaryKind.Space, null, "букві"), ThresholdSetId.TwinWord).NeedsVerification);
        Assert.Equal(TestThresholds.Committed.NormalVerified, TestThresholds.Committed[ThresholdSetId.TwinWord]);
    }

    [Fact]
    public void InAllCaps_AWordStays()
    {
        FakePlatform platform = AfterRussian(4, "БУКВІ ");

        Run(platform, Words(("ru", "буквы", 40)));

        Assert.EndsWith("БУКВІ ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_AWordStays()
    {
        FakePlatform platform = AfterRussian(4, "букві ", FocusSnapshots.UnreadableTextField);

        Run(platform, Words(("ru", "буквы", 40)));

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithTheStrictProfile_AWordStays()
    {
        FakePlatform platform = AfterRussian(4, "букві ");
        AppProfiles strict = AppProfiles.Parse($$"""{ "format": 1, "profiles": [{ "processes": ["{{FocusSnapshots.TextField.ProcessName}}"], "mode": "strict" }] }""");

        Run(platform, Words(("ru", "буквы", 40)), strict);

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AWordOfTheUsersDictionary_Stays()
    {
        _ = _userData.WithWord("uk", "букві");
        FakePlatform platform = AfterRussian(4, "букві ");

        Run(platform, Words(("ru", "буквы", 40)));

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ATwinInTheUsersDictionary_NeedsTheActWithoutItsBoost()
    {
        _ = _userData.WithWord("ru", "буквы");
        FakePlatform platform = AfterRussian(4, "букві ");

        Run(platform, Words(("uk", "букві", 11)));

        Assert.EndsWith("букві ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUndo_RestoresTheWord_AndRecordsItsException()
    {
        KeystrokeScript script = new KeystrokeScript().Type(Repeat("привет ", 4), Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id)
            .Type("букві ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type(" букві ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Russian, script);

        Run(platform, Words());

        Assert.Equal(Repeat("привет ", 4) + "букві букві ", platform.Surface.Text);
        Assert.Equal([("uk", "ru")], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    private static string Repeat(string text, int times) => string.Concat(Enumerable.Repeat(text, times));

    /// <summary>Russian words on the Russian layout, then the user's switch to the Ukrainian one.</summary>
    private static FakePlatform AfterRussian(int words, string typed, FocusSnapshot? focus = null) =>
        On(Layouts.Russian, new KeystrokeScript().Type(Repeat("привет ", words), Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type(typed, Layouts.Ukrainian), focus: focus);

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, string surface = "", FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform(_three, current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private void Run(FakePlatform platform, TestLexicons lexicons, AppProfiles? profiles = null, bool pairOn = true, IDecisionObserver? observer = null)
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
            new EngineSettings { UndosBeforeException = 1, RetroactivePairCorrection = pairOn, Profiles = profiles ?? AppProfiles.BuiltIn, Observer = observer });
        EngineThread.RunUntilStopped(engine);
    }

    /// <summary>Keeps the last token as the scores saw it.</summary>
    private sealed class RecordingObserver : IDecisionObserver
    {
        internal ScoredToken? Last { get; private set; }

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) =>
            Last = scored;
    }
}
