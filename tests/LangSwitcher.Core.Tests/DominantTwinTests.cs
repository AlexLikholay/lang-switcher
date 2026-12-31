using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A common word over its rare twin (ADR-0078, ticket 137): a dominant twin (<c>было</c> over Ukrainian <c>біло</c>) anywhere in a message without a label of the layout's
/// language, and a short word that is a word of the layout's language (<c>мі</c>, <c>ті</c>) where the message, or the word after it, tells the other language. Streams on the
/// fake platform with the committed thresholds (act 10.75, margin 5.5); every word has the same log-probability per symbol, so that a lead is a difference of classes, and
/// a history of one language adds 6 to its words. <c>там</c> is a word of both languages and labels nothing; <c>выбрал</c> converts from no word.
/// </summary>
public sealed class DominantTwinTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(params (string Language, string Word, byte Class)[] changed)
    {
        Dictionary<(string Language, string Word), byte> words = new()
        {
            [("en", "hello")] = 17,
            [("ru", "привет")] = 18, [("ru", "там")] = 20, [("ru", "было")] = 22, [("ru", "были")] = 21, [("ru", "выбрал")] = 17, [("ru", "мы")] = 22, [("ru", "ты")] = 22, [("ru", "мены")] = 4,
            [("uk", "привіт")] = 18, [("uk", "там")] = 20, [("uk", "біло")] = 8, [("uk", "біли")] = 4, [("uk", "мі")] = 10, [("uk", "ті")] = 18, [("uk", "мені")] = 22,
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

        return lexicons.WithDominantTwin("ru", "было", "uk").WithDominantTwin("uk", "мені", "ru");
    }

    // A dominant twin.

    [Theory]
    [InlineData("біло ", "было ")]
    [InlineData("Біло ", "Было ")]
    [InlineData("(біло), ", "(было), ")]
    [InlineData("там біло ", "там было ")] // In the middle of a sentence too.
    [InlineData("там. біло ", "там. было ")]
    [InlineData("привіт\nбіло ", "привіт\nбыло ")] // Enter ends the message, its history too.
    [InlineData("привіт біло ", "привіт біло ")] // One word of Ukrainian alone keeps it.
    [InlineData("привіт. біло ", "привіт. біло ")]
    [InlineData("біли ", "біли ")] // Not listed, though its twin leads by more.
    [InlineData("БІЛО ", "БІЛО ")]
    public void OnTheUkrainianLayout_AWordGivesWayToItsDominantTwin_UnlessTheMessageHasUkrainian(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(expected.Contains('ы', StringComparison.Ordinal) ? Layouts.Russian.Id : Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("там мены ", "там мені ")]
    [InlineData("привет мены ", "привет мены ")]
    public void OnTheRussianLayout_ItIsTheSame(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(typed, Layouts.Russian));

        Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(16, "было ")]
    [InlineData(17, "біло ")] // It leads by 5; the Margin is 5.5.
    public void ADominantTwin_NeedsTheMargin(byte typedClass, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біло ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "біло", typedClass)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(0, "было ")]
    [InlineData(1, "біло ")]
    public void ALabelOfTheLayoutsLanguage_KeepsTheWord_HoweverFarItsTwinLeads(int ukrainianWords, string expected)
    {
        // Two Russian labels are no strong history (ADR-0070).
        string before = string.Concat(Enumerable.Repeat("привіт ", ukrainianWords));
        KeystrokeScript script = new KeystrokeScript().Type(before, Layouts.Ukrainian).SwitchLayout(Layouts.Russian.Id).Type("привет привет ", Layouts.Russian)
            .SwitchLayout(Layouts.Ukrainian.Id).Type("біло ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Words(("ru", "было", 40)));

        Assert.Equal(before + "привет привет " + expected, platform.Surface.Text);
    }

    [Fact]
    public void AWordThatStays_IsVetoedAndLabelsTheHistoryAsBefore()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біли біло ", Layouts.Ukrainian));

        Run(platform, Words());

        Assert.Equal("біли біло ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void AWordListedFromAnotherLayoutOnly_Stays()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біли ", Layouts.Ukrainian));

        Run(platform, Words().WithDominantTwin("ru", "были", "en"));

        Assert.Equal("біли ", platform.Surface.Text);
    }

    [Fact]
    public void AListedTextOfAnotherScript_IsNoTwin()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("руддщ ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "руддщ", 5)).WithDominantTwin("en", "hello", "uk"));

        Assert.Equal("руддщ ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_TheWordStays()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("там біло ", Layouts.Ukrainian), FocusSnapshots.UnreadableTextField);

        Run(platform, Words());

        Assert.Equal("там біло ", platform.Surface.Text);
    }

    [Fact]
    public void AWordOfTheUsersDictionary_Stays()
    {
        _ = _userData.WithWord("uk", "біло");
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біло ", Layouts.Ukrainian));

        Run(platform, Words(("ru", "было", 40)));

        Assert.Equal("біло ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("uk", "мі", 10)] // The word itself.
    [InlineData("ru", "мы", 23)] // Its twin, which gets no boost: it leads by −1, and by 5 with the word after it.
    public void InTheUsersDictionary_NeitherAShortWordNorItsTwin_LetsItGiveWay(string language, string word, byte typedClass)
    {
        _ = _userData.WithWord(language, word);
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("там мі вібрал ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "мі", typedClass)));

        Assert.Equal("там мі выбрал ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndo_RestoresTheWord_AndRecordsItsException()
    {
        KeystrokeScript script = new KeystrokeScript()
            .Type("там біло ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type(" там біло ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Words());

        Assert.Equal("там біло там біло ", platform.Surface.Text);
        Assert.Equal([("uk", "ru")], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    // Two letters that are a word of the layout's language: the word after them.

    [Theory]
    [InlineData("там мі вібрал ", "там мы выбрал ")]
    [InlineData("там ті вібрал ", "там ты выбрал ")]
    [InlineData("Ті вібрал ", "Ты выбрал ")] // At a sentence start too.
    [InlineData("там ті біло ", "там ты было ")] // Before a dominant twin.
    [InlineData("привіт ті вібрал ", "привіт ті выбрал ")] // The message has Ukrainian.
    [InlineData("там ті там ", "там ті там ")]
    [InlineData("там ма вібрал ", "там ма выбрал ")] // Typed alike in both.
    [InlineData("там зі вібрал ", "там зі выбрал ")] // A word of both languages, though its text is one too.
    public void AShortTwin_GoesWithTheConvertedWordAfterIt(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        Run(platform, Words(("uk", "ма", 1), ("uk", "зі", 1), ("ru", "зі", 1), ("ru", "зы", 40)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(22, "там ты выбрал ")] // 0, and 6 of the word after it.
    [InlineData(23, "там ті выбрал ")]
    public void AShortTwin_NeedsTheMargin_TheWordAfterItCountedAsALabel(byte typedClass, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("там ті вібрал ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "ті", typedClass)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void ALabelOfTheLayoutsLanguage_KeepsAShortTwin_HoweverFarItsTwinLeads()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("привіт ті вібрал ", Layouts.Ukrainian));

        Run(platform, Words(("ru", "ты", 40)));

        Assert.Equal("привіт ті выбрал ", platform.Surface.Text);
    }

    [Fact]
    public void AShortTwin_AfterTextTheBufferNeverSaw_GoesToo()
    {
        // What it needs is the word after it, not the start of a line.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("ті вібрал ", Layouts.Ukrainian), surface: "там ");

        Run(platform, Words());

        Assert.Equal("там ты выбрал ", platform.Surface.Text);
    }

    [Fact]
    public void AShortTwinInAnotherLayoutOfItsOwnLanguage_Stays()
    {
        // A second Ukrainian layout that types ы where the first types і.
        var second = new LayoutInfo(new LayoutId("test:uk-second"), "uk", Layouts.Russian.Map);
        var platform = new FakePlatform([Layouts.Us, Layouts.Ukrainian, second], Layouts.Ukrainian.Id, new KeystrokeScript().Type("там мі вібрал ", Layouts.Ukrainian));
        platform.Focus.Publish(FocusSnapshots.TextField);

        Run(platform, Words(("uk", "выбрал", 17), ("uk", "мы", 40)));

        Assert.Equal("там мі выбрал ", platform.Surface.Text);
    }

    [Fact]
    public void WithThePairOff_AShortTwinStays()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("там мі вібрал ", Layouts.Ukrainian));

        Run(platform, Words(), pairOn: false);

        Assert.Equal("там мі выбрал ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndoOfTheWordAfterAShortTwin_RestoresBoth()
    {
        KeystrokeScript script = new KeystrokeScript().Type("там ті вібрал ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Run(platform, Words());

        Assert.Equal("там ті вібрал", platform.Surface.Text);
        Assert.Equal(2, _userData.Exceptions.Count());
    }

    // And the message before them (ADR-0070).

    [Theory]
    [InlineData(4, "мі ", "мы ")]
    [InlineData(4, "Мі, ", "Мы, ")]
    [InlineData(3, "мі ", "мі ")] // Too few labels.
    [InlineData(4, "ті ", "ті ")] // 10 is under the act.
    [InlineData(4, "МІ ", "МІ ")]
    [InlineData(4, "мІ ", "мІ ")] // The token filter's shape rule.
    [InlineData(4, "зі ", "зі ")] // A word of both languages.
    [InlineData(4, "є, ", "є, ")] // One letter.
    public void InAMessageOfTheOtherLanguage_AShortTwinGivesWayAsALongerWord(int russianWords, string typed, string expected)
    {
        string before = string.Concat(Enumerable.Repeat("привет ", russianWords));
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(before, Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type(typed, Layouts.Ukrainian));

        Run(platform, Words(("ru", "э", 22), ("uk", "є", 1), ("uk", "зі", 1), ("ru", "зі", 1), ("ru", "зы", 40)));

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    [Fact]
    public void InAMessageOfTheOtherLanguage_AShortWordOfNoLanguage_StaysAsBefore()
    {
        string before = string.Concat(Enumerable.Repeat("привет ", 4));
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(before, Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type("єй ", Layouts.Ukrainian));

        Run(platform, Words(("ru", "эй", 22)));

        Assert.Equal(before + "єй ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.ShortWord));
    }

    [Fact]
    public void AShortTwinThatStays_IsAShortWord_AndLabelsNothing()
    {
        // `мі` first in a message has no history; a label of it would keep `біло`. It is too common here to go with that word past `там` (ADR-0080).
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("мі там біло ", Layouts.Ukrainian));

        Run(platform, Words(("uk", "мі", 23)));

        Assert.Equal("мі там было ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.ShortWord));
    }

    // `мы` as a sentence-start word from the Ukrainian layout.

    [Theory]
    [InlineData("мі ", "мы ")]
    [InlineData("там. Мі ", "там. Мы ")]
    [InlineData("там мі ", "там мі ")]
    [InlineData("привіт. мі ", "привіт. мі ")]
    public void ASentenceStartWord_GivesWayFromTheOtherCyrillicLayoutToo(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        Run(platform, Words().WithSentenceStartWord("ru", "мы", "en", "uk"));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(4, "мы ")]
    [InlineData(3, "мі ")]
    public void ASentenceStartWord_RightAfterTheUsersSwitch_StillGivesWayInAMessageOfTheOtherLanguage(int russianWords, string expected)
    {
        // Only reading tells that it starts no sentence there; the message is Russian all the same.
        string before = string.Concat(Enumerable.Repeat("привет ", russianWords));
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(before, Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type("мі ", Layouts.Ukrainian));

        Run(platform, Words().WithSentenceStartWord("ru", "мы", "en", "uk"));

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    [Fact]
    public void WhereASentenceStartWordMayGiveWayEitherWay_TheObserverSeesTheTokenOfTheSentenceStart()
    {
        // As where a preferred twin does (TwinWordTests).
        var observer = new RecordingObserver();
        KeystrokeScript script = new KeystrokeScript().Type("привет привет привет привет ", Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type("мі ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Russian, script);

        Run(platform, Words().WithSentenceStartWord("ru", "мы", "en", "uk"), observer: observer);

        Assert.Equal(ThresholdSetId.ShortAtSentenceStart, observer.Last!.Set);
    }

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, FocusSnapshot? focus = null, string surface = "")
    {
        var platform = new FakePlatform(_three, current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private void Run(FakePlatform platform, TestLexicons lexicons, bool pairOn = true, IDecisionObserver? observer = null)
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
            new EngineSettings { UndosBeforeException = 1, RetroactivePairCorrection = pairOn, Observer = observer });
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
