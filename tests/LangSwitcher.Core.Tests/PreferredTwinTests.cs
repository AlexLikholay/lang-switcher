using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A preferred twin (ADR-0063, ticket 120): <c>добрый</c>, listed in ru from en and uk, over Ukrainian <c>добрій</c>, which the same
/// keys type. From US the twin is no rival until the history is strongly Ukrainian; on the Ukrainian layout it gives way at a
/// sentence start alone, where <c>добрый</c> leads by the Margin, the context included. Streams on the fake platform with the classes
/// of the real packs and the committed thresholds.
/// </summary>
public sealed class PreferredTwinTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Unlisted
    {
        get
        {
            (string Language, string Word, byte Class, double PerSymbol)[] words =
            [
                ("en", "hello", 17, -2),
                ("ru", "добрый", 16, -1.5), ("ru", "день", 19, -1.5), ("ru", "милый", 16, -1.5), ("ru", "привет", 18, -1.5),
                ("uk", "добрій", 9, -2), ("uk", "добрий", 17, -1.5), ("uk", "день", 19, -1.5), ("uk", "милій", 6, -2), ("uk", "привіт", 18, -1.5),
                ("uk", "людині", 15, -1.5),
            ];
            var lexicons = new TestLexicons([.. words.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
            {
                UnlistedPerSymbol = -4.5,
            };
            foreach ((string language, string word, byte frequencyClass, double perSymbol) in words)
            {
                _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, perSymbol * (word.Length + 1));
            }

            return lexicons;
        }
    }

    private static TestLexicons Listed => Unlisted.WithPreferredTwin("ru", "добрый", "en", "uk");

    // From US.

    [Theory]
    [InlineData(0, "добрый ")]
    [InlineData(1, "добрый ")]
    [InlineData(3, "добрый ")]
    [InlineData(4, "добрій ")] // A strong history (ADR-0038): the scores decide as before.
    [InlineData(8, "добрій ")]
    public void FromUs_TheTwinIsNoRival_UntilTheHistoryIsStronglyItsLanguage(int ukrainianWords, string expected)
    {
        string before = string.Concat(Enumerable.Repeat("привіт ", ukrainianWords));
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(before, Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type("lj,hsq ", Layouts.Us));

        Run(platform, Listed);

        Assert.Equal(before + expected, platform.Surface.Text);
        Assert.Equal(expected == "добрый " ? Layouts.Russian.Id : Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void FromUs_AWordThatIsNotListed_LosesToItsTwinAfterOneWordOfItsLanguage()
    {
        FakePlatform platform = AfterOneUkrainianWord("lj,hsq ");

        Run(platform, Unlisted);

        Assert.Equal("привіт добрій ", platform.Surface.Text);
    }

    [Fact]
    public void FromUs_AWordListedForAnotherLayoutsLanguageOnly_IsNotPreferred()
    {
        FakePlatform platform = AfterOneUkrainianWord("lj,hsq ");

        Run(platform, Unlisted.WithPreferredTwin("ru", "добрый", "uk"));

        Assert.Equal("привіт добрій ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("Lj,hsq ", "Добрый ")]
    [InlineData("lj,hsq? ", "добрый, ")]
    public void FromUs_TheWordIsPreferredInAnyCase_WithItsPunctuation(string typed, string expected)
    {
        FakePlatform platform = AfterOneUkrainianWord(typed);

        Run(platform, Listed);

        Assert.Equal("привіт " + expected, platform.Surface.Text);
    }

    [Fact]
    public void FromUs_ATwinInTheUsersDictionary_IsARivalStill()
    {
        _ = _userData.WithWord("uk", "добрій");
        FakePlatform platform = AfterOneUkrainianWord("lj,hsq ");

        Run(platform, Listed);

        Assert.Equal("привіт добрій ", platform.Surface.Text);
    }

    [Fact]
    public void FromUs_TheUkrainianWordOfOtherKeys_Stays()
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("lj,hbq ", Layouts.Us));

        Run(platform, Listed);

        Assert.Equal("добрий ", platform.Surface.Text);
    }

    // On the Ukrainian layout.

    [Theory]
    [InlineData("", "добрій ", "добрый ")] // The first word of a field.
    [InlineData("", "Добрій ", "Добрый ")]
    [InlineData("", "добрій, ", "добрый, ")]
    [InlineData("", "привіт\nдобрій ", "привіт\nдобрый ")] // Enter ends the message, its history too.
    [InlineData("", "день. добрій ", "день. добрый ")] // A word of both languages gives no label.
    [InlineData("", "привіт. добрій ", "привіт. добрій ")] // One Ukrainian label is enough to keep it.
    [InlineData("", "день добрій ", "день добрій ")] // In the middle of a sentence.
    [InlineData("день ", "добрій ", "день добрій ")] // Text the buffer never saw is before it.
    [InlineData("", "ДОБРІЙ ", "ДОБРІЙ ")]
    [InlineData("", "милій ", "милій ")] // Not listed, though its Russian twin leads by more.
    [InlineData("", "добрий ", "добрий ")]
    public void OnTheTwinsLayout_ItGivesWay_AtASentenceStartAlone(string surface, string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian), surface);

        Run(platform, Listed);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(expected.Contains('ы', StringComparison.Ordinal) ? Layouts.Russian.Id : Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void OnTheTwinsLayout_AWordThatStays_IsVetoedAndLabelsTheHistoryAsBefore()
    {
        // The label of `добрій` keeps the second one, after a full stop.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("день добрій. добрій ", Layouts.Ukrainian));

        Run(platform, Listed);

        Assert.Equal("день добрій. добрій ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void OnTheTwinsLayout_AWordListedFromAnotherLayoutOnly_Stays()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій ", Layouts.Ukrainian));

        Run(platform, Unlisted.WithPreferredTwin("ru", "добрый", "en"));

        Assert.Equal("добрій ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_ATwinCloserThanTheMargin_Stays()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій ", Layouts.Ukrainian));

        Run(platform, Listed.WithClass("uk", "добрій", 12)); // It leads by 5 only; the Margin is 5.5.

        Assert.Equal("добрій ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_OneLabelOfItsLanguageKeepsTheWord_HoweverFarThePreferredTwinLeads()
    {
        // ADR-0078, decision 2.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("привіт. добрій ", Layouts.Ukrainian));

        Run(platform, Listed.WithClass("ru", "добрый", 28));

        Assert.Equal("привіт. добрій ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_AWordOfTheUsersDictionary_Stays()
    {
        // However far the preferred twin leads, the boost of the user lexicon (10) included.
        _ = _userData.WithWord("uk", "добрій");
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій ", Layouts.Ukrainian));

        Run(platform, Listed.WithClass("ru", "добрый", 28));

        Assert.Equal("добрій ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_AWordOfMoreKeysThanTheTwin_Stays()
    {
        // The last key types ґ in Ukrainian and a backslash in Russian: `добрый` is then the core of other keys than the word's.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрійґ ", Layouts.Ukrainian));
        TestLexicons lexicons = new TestLexicons(("ru", ["добрый"]), ("uk", ["добрійґ"])).WithClass("ru", "добрый", 28).WithPreferredTwin("ru", "добрый", "uk");

        Run(platform, lexicons);

        Assert.Equal("добрійґ ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_AListedTextOfAnotherScript_IsNoTwin()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("руддщ ", Layouts.Ukrainian));
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("uk", ["руддщ"])).WithClass("en", "hello", 18).WithPreferredTwin("en", "hello", "uk");

        // It leads by the Margin, but not by what a blocked word gives way to (ADR-0066): the list does nothing here.
        Run(platform, lexicons);

        Assert.Equal("руддщ ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_WhereTheTextCannotBeRead_ItStays_EvenAfterEnter()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій\nдобрій ", Layouts.Ukrainian), focus: FocusSnapshots.UnreadableTextField);

        Run(platform, Listed);

        Assert.Equal("добрій\nдобрій ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void OnTheTwinsLayout_InAnApplicationWithTheStrictProfile_ItStays()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("добрій ", Layouts.Ukrainian));
        AppProfiles strict = AppProfiles.Parse($$"""{ "format": 1, "profiles": [{ "processes": ["{{FocusSnapshots.TextField.ProcessName}}"], "mode": "strict" }] }""");

        Run(platform, Listed, strict);

        Assert.Equal("добрій ", platform.Surface.Text);
    }

    [Fact]
    public void OnTheTwinsLayout_AnUndoRestoresIt_AndRecordsItsException()
    {
        KeystrokeScript script = new KeystrokeScript()
            .Type("добрій ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nдобрій ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Listed);

        Assert.Equal("добрій\nдобрій ", platform.Surface.Text);
        Assert.Contains(_userData.Exceptions, exception => (exception.From, exception.To) == ("uk", "ru"));
    }

    // The scores (ScoredToken), which EvalHarness's replay decides with too.

    [Theory]
    [InlineData("uk uk uk uk", 1)] // Four labels, all of them.
    [InlineData("uk uk uk", 0)]
    [InlineData("uk uk uk uk uk ru ru", 0)] // Five of seven are less than three quarters.
    [InlineData("uk uk uk uk uk uk ru ru", 1)] // Six of eight are three quarters.
    public void TheTwinIsARival_FromFourLabelsAndThreeQuartersOn(string history, int expected)
    {
        var scored = new ScoredToken(
            "en",
            [new ScoreTerms(0, -4.5, false)],
            [[Layout(Layouts.Russian, "ru", 9)], [Layout(Layouts.Ukrainian, "uk", 9)]],
            ThresholdSetId.NormalVerified)
        { Preferred = 0 };

        // Equal but for the context: where the twin is a rival, the tie-break picks the history's language.
        ScoreChoice choice = scored.Choose(TestThresholds.Committed.Weights, new ThresholdSet(1, 6), history.Split(' '), new Dictionary<string, ManualLayout>());

        Assert.Equal(expected, Assert.IsType<ScoreChoice.Convert>(choice).Text);
    }

    [Fact]
    public void ATextOfAnotherScript_IsARivalOfAPreferredTwinStill()
    {
        var scored = new ScoredToken(
            "uk",
            [new ScoreTerms(0, -4.5, false)],
            [[Layout(Layouts.Russian, "ru", 9)], [new ScoredLayout(Layouts.Us.Id, "en", "Latin", new ScoreTerms(9, -2, false))]],
            ThresholdSetId.NormalVerified)
        { Preferred = 0 };

        ScoreChoice choice = scored.Choose(TestThresholds.Committed.Weights, TestThresholds.Committed.NormalVerified, [], new Dictionary<string, ManualLayout>());

        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.Ambiguous), choice);
    }

    [Fact]
    public void ATextOfTheSameLanguage_IsARivalOfAPreferredTwinStill()
    {
        // Another Russian layout types another text with the same keys.
        var scored = new ScoredToken(
            "en",
            [new ScoreTerms(0, -4.5, false)],
            [[Layout(Layouts.Russian, "ru", 16)], [Layout(Layouts.RussianTypewriter, "ru", 16)]],
            ThresholdSetId.NormalVerified)
        { Preferred = 0 };

        ScoreChoice choice = scored.Choose(TestThresholds.Committed.Weights, TestThresholds.Committed.NormalVerified, [], new Dictionary<string, ManualLayout>());

        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.Ambiguous), choice);
    }

    private static ScoredLayout Layout(LayoutInfo layout, string language, byte frequencyClass) =>
        new(layout.Id, language, "Cyrillic", new ScoreTerms(frequencyClass, -2, false));

    private static FakePlatform AfterOneUkrainianWord(string typed) =>
        On(Layouts.Ukrainian, new KeystrokeScript().Type("привіт ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type(typed, Layouts.Us));

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, string surface = "", FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform(_three, current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private void Run(FakePlatform platform, TestLexicons lexicons, AppProfiles? profiles = null)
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
            new EngineSettings { UndosBeforeException = 1, Profiles = profiles ?? AppProfiles.BuiltIn });
        EngineThread.RunUntilStopped(engine);
    }
}
