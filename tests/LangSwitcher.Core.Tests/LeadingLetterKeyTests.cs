using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A leading letter key (ADR-0067, ticket 119): the comma or semicolon key a token starts with on US is the first letter of the word in Russian and
/// Ukrainian, so the text after it neither is too short nor vetoes, but it still weighs. Streams on the fake platform with the committed thresholds
/// (act 10.75, margin 5.5); every word has the same log-probability per symbol, so that an Evidence is a difference of classes, and a history of one
/// language adds 6 to its words.
/// </summary>
public sealed class LeadingLetterKeyTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(params (string Language, string Word, byte Class)[] changed)
    {
        Dictionary<(string Language, string Word), byte> words = new()
        {
            [("en", "hello")] = 17, [("en", "elm")] = 8, [("en", "the")] = 26, [("en", "ed")] = 14, [("en", "fps")] = 6,
            [("ru", "привет")] = 18, [("ru", "был")] = 24, [("ru", "беру")] = 16, [("ru", "базы")] = 18, [("ru", "жил")] = 18, [("ru", "я")] = 25, [("ru", "эти")] = 24, [("ru", "юга")] = 24,
            [("uk", "привіт")] = 18, [("uk", "будь")] = 22, [("uk", "Будь")] = 22, [("uk", "був")] = 22, [("uk", "базі")] = 18,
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
    [InlineData(",elm ", "будь ")] // `elm` is an English word, led by 14.
    [InlineData("<elm ", "Будь ")]
    [InlineData(",sk ", "был ")] // `sk` has 2 characters.
    [InlineData("<sk ", "Был ")]
    [InlineData(";bk ", "жил ")]
    [InlineData(":bk ", "Жил ")]
    [InlineData(",elm& ", "будь? ")] // Punctuation after the word stays punctuation.
    [InlineData("hello ,sk ", "hello был ")]
    public void ALeadingLetterKey_IsTheFirstLetterOfTheWord(string typed, string expected)
    {
        FakePlatform platform = OnUs(typed);

        Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData("<br ", 12, "<br ")] // An HTML tag: 17 is under 17.5.
    [InlineData("<br ", 13, "Бик ")]
    [InlineData(":br ", 12, ":br ")]
    [InlineData(":br ", 13, "Жик ")]
    [InlineData(",br ", 12, "бик ")]
    [InlineData(";br ", 12, "жик ")]
    [InlineData(",br ", 5, ",br ")] // 10 is under 10.75.
    public void AShortRestAfterTheKeyWithShift_NeedsABlockedWordsAct(string typed, byte frequencyClass, string expected)
    {
        FakePlatform platform = OnUs(typed);

        Run(platform, Words([.. new[] { "бик", "Бик", "жик", "Жик" }.Select(word => ("uk", word, frequencyClass))]));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void TheEnglishWordAfterAComma_StillWeighs_AndLabelsTheHistoryAsBefore()
    {
        // `беру` leads `,the` by 21, but `the` leads `беру`. Its label keeps `,elm` (14, less 6) after it.
        FakePlatform platform = OnUs(",the ,elm ");

        Run(platform, Words());

        Assert.Equal(",the ,elm ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Theory]
    [InlineData("", ",ed ")] // 8.
    [InlineData("привіт ", "був ")] // 14 with the context.
    public void TheContext_AddsToTheEvidence(string ukrainian, string expected)
    {
        FakePlatform platform = On(
            Layouts.Ukrainian, new KeystrokeScript().Type(ukrainian, Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type(",ed ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal(ukrainian + expected, platform.Surface.Text);
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguage_AfterTheComma_WeighsToo()
    {
        FakePlatform platform = OnUs(",sk ");

        Run(platform, Words(("uk", "sk", 20)));

        Assert.Equal(",sk ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.ShortWord));
    }

    [Theory]
    [InlineData("uk")] // ADR-0036 keeps `erdf`.
    [InlineData("en", "uk")] // A shared word.
    public void ARestThatIsAWordOfAnotherLanguage_GivesWayToo(params string[] languages)
    {
        FakePlatform platform = OnUs(",erdf ");

        Run(platform, Words([("ru", "буква", 24), .. languages.Select(language => (language, "erdf", (byte)2))]));

        Assert.Equal("буква ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("(,sk ")] // Not the first key.
    [InlineData(",,sk ")]
    [InlineData("'nb ")] // The quote opens English quotations.
    [InlineData(".uf ")] // The full stop: a file's name.
    [InlineData(",s ")] // Two keys are a short word whatever the first one is.
    public void AnyOtherPunctuation_IsSplitOffAsBefore(string typed)
    {
        FakePlatform platform = OnUs(typed);

        Run(platform, Words(("ru", "бы", 30), ("ru", "(был", 30), ("ru", "ббыл", 30)));

        Assert.Equal(typed, platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.ShortWord));
    }

    [Fact]
    public void PunctuationAfterTheWordThatWouldBeALetter_LeavesTheToken()
    {
        // `,sk.` types `былю`: the full stop key is no leading one.
        FakePlatform platform = OnUs(",sk. ");

        Run(platform, Words(("ru", "былю", 40)));

        Assert.Equal(",sk. ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(",Sk ")] // бЫл
    [InlineData("<Sk ")] // БЫл
    [InlineData("<SK ")] // ALL CAPS
    public void AnOddCase_LeavesTheToken(string typed)
    {
        FakePlatform platform = OnUs(typed);

        Run(platform, Words(("ru", "был", 60)));

        Assert.Equal(typed, platform.Surface.Text);
    }

    [Fact]
    public void TwoTextsTooCloseToEachOther_LeaveTheToken_ForItsOwnReason()
    {
        FakePlatform platform = OnUs(",fps ");

        Run(platform, Words());

        Assert.Equal(",fps ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Veto));
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.Ambiguous));
    }

    [Theory]
    [InlineData(3, "был ")]
    [InlineData(4, ",sk ")] // An unseen twin (ADR-0038): `біл` is no word here.
    public void AStrongHistoryOfAnUnseenTwin_KeepsTheToken(int ukrainianWords, string expected)
    {
        string before = string.Concat(Enumerable.Repeat("привіт ", ukrainianWords));
        FakePlatform platform = On(
            Layouts.Ukrainian, new KeystrokeScript().Type(before, Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type(",sk ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    [Fact]
    public void ThePair_TakesTheShortWordBeforeIt()
    {
        FakePlatform platform = OnUs("z ,sk ");

        Run(platform, Words());

        Assert.Equal("я был ", platform.Surface.Text);
    }

    [Fact]
    public void WithThePairOff_ItConvertsAlone()
    {
        FakePlatform platform = OnUs("z ,sk ");

        Run(platform, Words(), pairOn: false);

        Assert.Equal("z был ", platform.Surface.Text);
    }

    // A preferred word (ADR-0069): `був` leads `ed` by 8, under the act.

    [Theory]
    [InlineData("", ",ed ", "був ")]
    [InlineData("", "<ed ", "Був ")] // No blocked word's act either.
    [InlineData("слово ", ",ed ", "слово був ")] // No sentence start is needed.
    [InlineData("", "z ,ed ", "я був ")] // With the pair.
    [InlineData("", "hello ,ed ", "hello ,ed ")] // 2 after English.
    [InlineData("", "hello <ed ", "hello <ed ")]
    public void APreferredWord_WinsOverTheTextAfterTheKeyByTheMargin(string surface, string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type(typed, Layouts.Us), surface: surface);

        Run(platform, Words(("uk", "Був", 22), ("uk", "я", 25)).WithPreferredTwin("uk", "був", "en"));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(16, "був ")] // 6.
    [InlineData(17, ",ed ")] // 5 is under 5.5.
    public void APreferredWord_NeedsTheMarginOverTheText(byte englishClass, string expected)
    {
        FakePlatform platform = OnUs(",ed ");

        Run(platform, Words(("en", "ed", englishClass)).WithPreferredTwin("uk", "був", "en"));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(3, "був ")]
    [InlineData(4, ",ed ")] // An unseen twin (ADR-0038): `був` is no Russian word.
    public void AStrongRussianHistory_KeepsAPreferredWordFromConverting(int russianWords, string expected)
    {
        string before = string.Concat(Enumerable.Repeat("привет ", russianWords));
        FakePlatform platform = On(
            Layouts.Russian, new KeystrokeScript().Type(before, Layouts.Russian).SwitchLayout(Layouts.Us.Id).Type(",ed ", Layouts.Us));

        Run(platform, Words().WithPreferredTwin("uk", "був", "en"));

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    // The conditions of ADR-0066.

    [Fact]
    public void WhereTheTextCannotBeRead_TheTokenStays()
    {
        FakePlatform platform = OnUs("hello\n,sk ", FocusSnapshots.UnreadableTextField);

        Run(platform, Words());

        Assert.Equal("hello\n,sk ", platform.Surface.Text);
    }

    [Fact]
    public void WithTheStrictProfile_TheTokenStays()
    {
        FakePlatform platform = OnUs(",sk ");
        AppProfiles strict = AppProfiles.Parse($$"""{ "format": 1, "profiles": [{ "processes": ["{{FocusSnapshots.TextField.ProcessName}}"], "mode": "strict" }] }""");

        Run(platform, Words(), strict);

        Assert.Equal(",sk ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("uk")]
    public void AWordOfTheUsersDictionary_AfterTheComma_KeepsTheToken(string language)
    {
        _ = _userData.WithWord(language, "elm");
        FakePlatform platform = OnUs(",elm ");

        Run(platform, Words(("uk", "будь", 60)));

        Assert.Equal(",elm ", platform.Surface.Text);
    }

    [Fact]
    public void ATargetInTheUsersDictionary_NeedsTheEvidenceWithoutItsBoost()
    {
        _ = _userData.WithWord("ru", "беру");
        FakePlatform platform = OnUs(",the ");

        Run(platform, Words());

        Assert.Equal(",the ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(",elm", "uk")]
    [InlineData(",sk", "ru")]
    public void AnUndo_RestoresTheToken_AndRecordsItsException(string typed, string language)
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript()
            .Type(typed + " ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type($"\n{typed} ", Layouts.Us));

        Run(platform, Words());

        Assert.Equal($"{typed}\n{typed} ", platform.Surface.Text);
        Assert.Equal([("en", language)], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    [Fact]
    public void TheSet_IsNormalVerified_AndNeedsTheVerifiersAnswer()
    {
        Assert.Equal(TestThresholds.Committed.NormalVerified, TestThresholds.Committed[ThresholdSetId.LeadingLetterKey]);
        Assert.True(new Decision.Convert("ru", new ReplacementPlan(3, "был", BoundaryKind.Space, null, ",sk"), ThresholdSetId.LeadingLetterKey).NeedsVerification);
    }

    [Theory]
    [InlineData(20, false)] // 10 is under the act, though over the margin.
    [InlineData(21, true)]
    public void AScoredToken_NeedsTheAct_AndStaysForItsOwnReason(byte frequencyClass, bool converts)
    {
        // EvalHarness's replay decides with it.
        var scored = new ScoredToken(
            "en",
            [new ScoreTerms(10, -2, false)],
            [[new ScoredLayout(Layouts.Russian.Id, "ru", "Cyrillic", new ScoreTerms(frequencyClass, -2, false))]],
            ThresholdSetId.LeadingLetterKey)
        { Vetoed = NoActionReason.ShortWord };

        ScoreChoice choice = scored.Choose(TestThresholds.Committed.Weights, TestThresholds.Committed[ThresholdSetId.LeadingLetterKey], [], new Dictionary<string, ManualLayout>());

        Assert.Equal(converts, choice is ScoreChoice.Convert);
        Assert.True(converts || choice is ScoreChoice.NoAction { Reason: NoActionReason.ShortWord });
    }

    [Theory]
    [InlineData(15, 0, false)] // 5.
    [InlineData(16, 0, true)] // 6: the margin is enough for a preferred word.
    [InlineData(16, -1, false)]
    public void AScoredPreferredWord_NeedsTheMarginOnly(byte frequencyClass, int preferred, bool converts)
    {
        var scored = new ScoredToken(
            "en",
            [new ScoreTerms(10, -2, false)],
            [[new ScoredLayout(Layouts.Ukrainian.Id, "uk", "Cyrillic", new ScoreTerms(frequencyClass, -2, false))]],
            ThresholdSetId.LeadingLetterKey)
        { Vetoed = NoActionReason.ShortWord, Preferred = preferred };

        ScoreChoice choice = scored.Choose(TestThresholds.Committed.Weights, TestThresholds.Committed[ThresholdSetId.LeadingLetterKey], [], new Dictionary<string, ManualLayout>());

        Assert.Equal(converts, choice is ScoreChoice.Convert);
    }

    private static FakePlatform OnUs(string typed, FocusSnapshot? focus = null) => On(Layouts.Us, new KeystrokeScript().Type(typed, Layouts.Us), focus);

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, FocusSnapshot? focus = null, string surface = "")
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
