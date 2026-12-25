using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A word with a typo and its neighbours typed in the wrong layout (ADR-0072, ticket 116). A: a combined correction takes the short
/// words before it, and so does its hint. B: a word that converts exactly takes the mistyped word right before it, in the mode
/// <c>auto</c> where that meets <c>combined.next</c>; otherwise its hint comes back for both. Replayed keystroke streams on the fake
/// platform; US and Russian installed, US current, a text field whose text can be read, unless a test says otherwise. <c>gbhdtn</c> is
/// <c>пирвет</c> in Russian, <c>привет</c> with two letters swapped.
/// </summary>
public sealed class TypoNeighboursTests
{
    private static readonly EngineSettings _auto = new() { TypoMode = TypoMode.Auto };

    private static readonly EngineSettings _hint = new() { TypoMode = TypoMode.Hint };

    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    /// <summary>
    /// The lowest thresholds but for a correction by itself, which no score reaches: a typo text of Evidence 5 and Margin 2 is
    /// corrected with the word after it only, and one below that is hinted at.
    /// </summary>
    private static Thresholds NextOnly
    {
        get
        {
            var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
            var never = new ThresholdSet(1_000, 1_000);
            var typo = new TypoThresholdSets(lowest, never, never);
            return new Thresholds(new ScoringWeights(1, 1, 1, 1, 1), lowest, lowest, lowest, lowest, lowest, typo, typo, shortVerified: never, combinedNext: new ThresholdSet(5, 2));
        }
    }

    private static TestLexicons Words => new TestLexicons(("ru", ["привет", "мир", "я", "в", "дела"]), ("en", ["hello", "config", "I"]))
        .WithClass("ru", "привет", 20).WithClass("ru", "мир", 10).WithClass("ru", "я", 10).WithClass("ru", "в", 10);

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();
    private readonly List<TypoHint?> _hints = [];

    // A: a combined correction takes the short words before it.

    [Theory]
    [InlineData("z gbhdtn ", "я привет ")]
    [InlineData("z d gbhdtn ", "я в привет ")]
    [InlineData("hello z gbhdtn\n", "hello я привет\n")]
    [InlineData("I gbhdtn ", "I привет ")]
    [InlineData("hello gbhdtn ", "hello привет ")]
    public void ACombinedCorrection_TakesTheShortWordsBeforeIt(string typed, string expected)
    {
        FakePlatform platform = On(typed);

        Run(platform, _auto, TestThresholds.Lowest);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ACombinedCorrection_WithItsShortWords_IsOneEntryOfKindTypo()
    {
        Engine engine = Run(On("z gbhdtn "), _auto, TestThresholds.Lowest);

        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal((CorrectionKind.Typo, "z gbhdtn", "я привет", "ru"), (entry.Kind, entry.AsTyped, entry.Text, entry.TargetLanguage));
        Assert.Equal(new TypoWord("en", "gbhdtn"), entry.TypoException);
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void WithThePairOff_ACombinedCorrection_TakesNoShortWord()
    {
        FakePlatform platform = On("z gbhdtn ");

        Run(platform, _auto with { RetroactivePairCorrection = false }, TestThresholds.Lowest);

        Assert.Equal("z привет ", platform.Surface.Text);
    }

    [Fact]
    public void ATypoCorrectionOfTheCurrentLayout_TakesNoShortWord()
    {
        // `ш` is `i` on US: the word after it was meant in Russian, the layout it was typed in.
        FakePlatform platform = On(new KeystrokeScript().Type("ш пирвет ", Layouts.Russian), current: Layouts.Russian);

        Run(platform, _auto, TestThresholds.Lowest);

        Assert.Equal("ш привет ", platform.Surface.Text);
    }

    [Fact]
    public void ACombinedHint_CoversTheShortWords_AndAcceptingItTypesThemAll()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("z gbhdtn ", Layouts.Us).PressHotkey(Hotkey.AcceptTypoFix));

        Engine engine = Run(platform, _hint, TestThresholds.Lowest);

        Assert.Equal([new TypoHint("z gbhdtn", "я привет", "ru"), null], _hints);
        Assert.Equal("я привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal((true, "z gbhdtn", "я привет"), (entry.IsManual, entry.AsTyped, entry.Text));
    }

    [Theory]
    [InlineData(TypoMode.Auto, "мы привет ")]
    [InlineData(TypoMode.Hint, "vs gbhdtn ")]
    public void AnEnglishShortWordFirstInAField_JoinsTheCorrection_AndNotTheHint(TypoMode mode, string expected)
    {
        // Only reading the text tells that `vs` is first (ADR-0056), and a hint reads nothing.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет", "мы"]), ("en", ["hello", "vs"])).WithClass("ru", "привет", 20).WithClass("ru", "мы", 9);
        FakePlatform platform = On("vs gbhdtn ");

        Run(platform, new EngineSettings { TypoMode = mode }, TestThresholds.Lowest, lexicons);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(mode == TypoMode.Hint ? [new TypoHint("gbhdtn", "привет", "ru")] : [], _hints.Take(1));
    }

    [Fact]
    public void WithThePairOff_ACombinedHint_IsOfTheWordAlone()
    {
        Run(On("z gbhdtn "), _hint with { RetroactivePairCorrection = false }, TestThresholds.Lowest);

        Assert.Equal([new TypoHint("gbhdtn", "привет", "ru")], _hints.Take(1));
    }

    [Theory]
    [InlineData(1, "я привет ")]
    [InlineData(2, "z привет ")]
    [InlineData(3, "z пирвет ")]
    [InlineData(4, "z gbhdtn ")]
    [InlineData(5, "я привет ")]
    public void TheConversionCycle_TypesThePhraseOfTheHintFirst_ThenTheWordsOwnTexts(int presses, string expected)
    {
        KeystrokeScript script = new KeystrokeScript().Type("z gbhdtn ", Layouts.Us);
        FakePlatform platform = On(Enumerable.Range(0, presses).Aggregate(script, (playing, _) => playing.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl)));

        Run(platform, _hint, TestThresholds.Lowest);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterAPhraseTypedByHotkey_DeletingItsLastWord_LeavesTheNextOneDecidedByItself(bool byTheCycle)
    {
        // The buffer counts the Backspaces of the token's own text, not the phrase's: `руддщ` stands where `привет` began.
        KeystrokeScript script = new KeystrokeScript().Type("z gbhdtn ", Layouts.Us);
        script = byTheCycle ? script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl) : script.PressHotkey(Hotkey.AcceptTypoFix);
        FakePlatform platform = On(Enumerable.Range(0, "привет ".Length).Aggregate(script, (playing, _) => playing.Press(KeyKind.Backspace)).Type("руддщ ", Layouts.Russian));
        platform.Verifier.CanReadText = false;

        Run(platform, _hint, new Thresholds(
            TestThresholds.Lowest.Weights, new(1, 1), new(1, 1), new(1, 1), new(1, 1), new(double.Epsilon, double.Epsilon), TestThresholds.Lowest.Typo, TestThresholds.Lowest.Combined), Words.WithClass("en", "hello", 20));

        Assert.Equal("я руддщ ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    // B: the mistyped word before a converted one.

    [Theory]
    [InlineData("gbhdtn vbh ", "привет мир ")]
    [InlineData("gbhdtn vbh\n", "привет мир\n")]
    [InlineData("z gbhdtn vbh ", "я привет мир ")]
    [InlineData("hello gbhdtn vbh ", "hello привет мир ")]
    [InlineData("I gbhdtn vbh ", "I привет мир ")]
    public void AConvertedWord_TakesTheMistypedWordBeforeIt(string typed, string expected)
    {
        FakePlatform platform = On(typed);

        Run(platform, _auto, NextOnly);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void TheMistypedWordWithTheNext_IsOneEntryOfKindTypo()
    {
        Engine engine = Run(On("z gbhdtn vbh "), _auto, NextOnly);

        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal((CorrectionKind.Typo, false, "z gbhdtn vbh", "я привет мир"), (entry.Kind, entry.IsManual, entry.AsTyped, entry.Text));
        Assert.Equal(new TypoWord("en", "gbhdtn"), entry.TypoException);
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void WithThePairOff_TheMistypedWordIsTaken_AndTheShortOneIsNot()
    {
        FakePlatform platform = On("z gbhdtn vbh ");

        Run(platform, _auto with { RetroactivePairCorrection = false }, NextOnly);

        Assert.Equal("z привет мир ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheConvertedWordNamesNoLanguage_TheMistypedWordTellsIt()
    {
        // мир is a word of both; привет of Russian alone.
        FakePlatform platform = On("gbhdtn vbh ", _three);

        Engine engine = Run(platform, _auto, NextOnly, new TestLexicons(("ru", ["привет", "мир"]), ("uk", ["мир"]), ("en", ["hello"])).WithClass("ru", "привет", 20));

        Assert.Equal("привет мир ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal("ru", Assert.Single(engine.Journal.Entries).TargetLanguage);
    }

    [Fact]
    public void WhereBothWordsAreOfBothLanguages_TheLanguageStaysOpen()
    {
        FakePlatform platform = On("gbhdtn vbh ", _three);

        Engine engine = Run(platform, _auto, NextOnly, new TestLexicons(("ru", ["привет", "мир"]), ("uk", ["привет", "мир"]), ("en", ["hello"])).WithClass("ru", "привет", 20).WithClass("uk", "привет", 20));

        Assert.Equal("привет мир ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Null(Assert.Single(engine.Journal.Entries).TargetLanguage);
    }

    [Fact]
    public void AFixOfAnotherLanguageThanTheConvertedWords_IsNotTaken()
    {
        // `gbhdsn` is `пирвіт` on the Ukrainian layout, one edit from привіт; дела is Russian alone.
        FakePlatform platform = On("gbhdsn ltkf ", _three);

        Run(platform, _auto, NextOnly, new TestLexicons(("ru", ["дела"]), ("uk", ["привіт"]), ("en", ["hello"])).WithClass("uk", "привіт", 20));

        Assert.Equal("gbhdsn дела ", platform.Surface.Text);
        Assert.Equal([new TypoHint("gbhdsn", "привіт", "uk"), null], _hints);
    }

    [Fact]
    public void BetweenTwoFixesAlike_TheWordStays_AndNoHintComesBack()
    {
        // страа: страна or страда.
        FakePlatform platform = On("cnhff vbh ");

        Run(platform, _auto, NextOnly, Between(classOfSecond: 20));

        Assert.Equal("cnhff мир ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    [Fact]
    public void BelowTheSetForTheNextWord_TheHintComesBackForBoth_InAutoToo()
    {
        // Margin 1: under combined.next's 2, over combined.hint's.
        FakePlatform platform = On("cnhff vbh ");

        Run(platform, _auto, NextOnly, Between(classOfSecond: 19));

        Assert.Equal("cnhff мир ", platform.Surface.Text);
        Assert.Equal([new TypoHint("cnhff", "страна", "ru"), null, new TypoHint("cnhff мир", "страна мир", "ru"), null], _hints);
    }

    [Theory]
    [InlineData("config vbh ", "config мир ")]
    [InlineData("kubectl vbh ", "kubectl мир ")]
    [InlineData("GBHDTN vbh ", "GBHDTN мир ")]
    [InlineData("gbhdtn\nvbh ", "gbhdtn\nмир ")]
    [InlineData("gbhdtn  vbh ", "gbhdtn  мир ")]
    [InlineData("gbhdtn hello vbh ", "gbhdtn hello мир ")]
    public void AWordThatIsNoTypo_OrNotRightBefore_Stays(string typed, string expected)
    {
        FakePlatform platform = On(typed);

        Run(platform, _auto, NextOnly);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData("click")]
    [InlineData("focus")]
    [InlineData("backspace")]
    public void SomethingBetweenTheTwoWords_KeepsTheFirst(string between)
    {
        KeystrokeScript script = new KeystrokeScript().Type("gbhdtn ", Layouts.Us);
        script = between switch
        {
            "click" => script.Click(),
            "focus" => script.Focus(FocusSnapshots.OtherTextField),
            _ => script.Press(KeyKind.Backspace).Type(" ", Layouts.Us),
        };
        FakePlatform platform = On(script.Type("vbh ", Layouts.Us));

        Run(platform, _auto, NextOnly);

        Assert.Equal("gbhdtn мир ", platform.Surface.Text);
    }

    [Fact]
    public void AWordWithATypoException_Stays()
    {
        _userData.AddTypoException("en", "gbhdtn", TypoExceptionSource.Manual);
        FakePlatform platform = On("gbhdtn vbh ");

        Run(platform, _auto, NextOnly);

        Assert.Equal("gbhdtn мир ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    [Fact]
    public void AWordThatALayoutTypesExactly_Stays()
    {
        // пирвет is a word here, too rare to convert: an exact conversion is never replaced by a typo's (ADR-0035).
        var normal = new ThresholdSet(5, double.Epsilon);
        TypoThresholdSets typo = NextOnly.Typo;
        FakePlatform platform = On("gbhdtn vbh ");

        Run(
            platform,
            _auto,
            new Thresholds(NextOnly.Weights, normal, normal, normal, normal, normal, typo, typo, combinedNext: normal),
            new TestLexicons(("ru", ["привет", "пирвет", "мир"]), ("en", ["hello"])).WithClass("ru", "привет", 20).WithClass("ru", "мир", 10));

        Assert.Equal("gbhdtn мир ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    [Theory]
    [InlineData("gbhdtn vbh ", "teamgbhdtn мир ")]
    [InlineData("z gbhdtn vbh ", "teamz gbhdtn мир ")]
    public void APhraseThatJoinsOtherText_Stays_AndTheNextWordStillConverts(string typed, string expected)
    {
        FakePlatform platform = On(typed, surface: "team");

        Run(platform, _auto, NextOnly);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(TypoMode.Auto)]
    [InlineData(TypoMode.Hint)]
    public void WhereTheTextCannotBeRead_TheMistypedWordStays_AndNoHintComesBack(TypoMode mode)
    {
        FakePlatform platform = On("hello gbhdtn vbh ", focus: FocusSnapshots.TextField with { CanReadText = false });

        Run(platform, new EngineSettings { TypoMode = mode }, NextOnly);

        Assert.Equal("hello gbhdtn мир ", platform.Surface.Text);
        Assert.Equal([new TypoHint("gbhdtn", "привет", "ru"), null], _hints);
    }

    [Fact]
    public void AMistypedWordEndedByEnter_GetsNoHintWithTheNext()
    {
        Run(On("gbhdtn\nvbh "), _hint, NextOnly);

        Assert.Empty(_hints);
    }

    [Fact]
    public void AWordWhoseCorrectionWasUndone_Stays()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("gbhdtn ", Layouts.Us).Undo().Type(" vbh ", Layouts.Us));

        Run(platform, _auto, TestThresholds.Lowest);

        Assert.Equal("gbhdtn мир ", platform.Surface.Text);
    }

    [Fact]
    public void AWordTheUserCycledBackToAsTyped_Stays()
    {
        // The cycle: привет, пирвет, then gbhdtn again.
        KeystrokeScript script = new KeystrokeScript().Type("gbhdtn ", Layouts.Us);
        FakePlatform platform = On(Enumerable.Range(0, 3).Aggregate(script, (playing, _) => playing.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl)).Type("vbh ", Layouts.Us));

        Run(platform, _auto, NextOnly);

        Assert.Equal("gbhdtn мир ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(TypoMode.Off)]
    [InlineData(TypoMode.Hotkey)]
    public void WithoutTypoCorrection_TheMistypedWordStays_AndNothingIsHinted(TypoMode mode)
    {
        FakePlatform platform = On("gbhdtn vbh ");

        Run(platform, new EngineSettings { TypoMode = mode }, NextOnly);

        Assert.Equal("gbhdtn мир ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    // Undo.

    [Theory]
    [InlineData("z gbhdtn ", "z gbhdtn", new[] { 1, 6 })]
    [InlineData("z gbhdtn vbh ", "z gbhdtn vbh", new[] { 1, 3, 6 })]
    public void AnUndo_RestoresThePhraseAndTheLayout_AndUnderItsRuleRecordsEveryWord(string typed, string restored, int[] exceptions)
    {
        FakePlatform platform = On(new KeystrokeScript().Type(typed, Layouts.Us).Undo());

        Engine engine = Run(platform, _auto with { UndosBeforeException = 1 }, exceptions.Length == 2 ? TestThresholds.Lowest : NextOnly);

        Assert.Equal(restored, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
        Assert.Equal(exceptions, _userData.Exceptions.Select(exception => exception.Keys.Length).Order());
        Assert.All(_userData.Exceptions, exception => Assert.Equal(("en", "ru"), (exception.From, exception.To)));
        Assert.Empty(_userData.TypoExceptions);
    }

    [Theory]
    [InlineData("z gbhdtn ")]
    [InlineData("z gbhdtn vbh ")]
    public void AThirdBackspace_DeletesTheWholePhrase(string typed)
    {
        FakePlatform platform = On(new KeystrokeScript().Type(typed, Layouts.Us).Undo().Press(KeyKind.Backspace));

        Run(platform, _auto with { DeletesUndoneText = true }, typed.Contains('v', StringComparison.Ordinal) ? NextOnly : TestThresholds.Lowest);

        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    // B in the mode hint: the hint comes back for both words.

    [Fact]
    public void InHint_TheWordStays_AndItsHintComesBackWithTheNext_ForOnePress()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("z gbhdtn vbh ", Layouts.Us).PressHotkey(Hotkey.AcceptTypoFix));

        Engine engine = Run(platform, _hint, NextOnly);

        Assert.Equal([new TypoHint("z gbhdtn", "я привет", "ru"), null, new TypoHint("z gbhdtn мир", "я привет мир", "ru"), null], _hints);
        Assert.Equal("я привет мир ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
        Assert.Equal([("vbh", "мир", false), ("z gbhdtn мир", "я привет мир", true)], engine.Journal.Entries.Select(entry => (entry.AsTyped, entry.Text, entry.IsManual)));

        // `мир` switched the layout already.
        Assert.Null(engine.Journal.Entries[^1].TargetLayout);
    }

    [Theory]
    [InlineData(1, "привет мир ")]
    [InlineData(2, "gbhdtn vbh ")]
    [InlineData(3, "gbhdtn мир ")]
    public void InHint_TheConversionCycle_TypesThePhraseFirst(int presses, string expected)
    {
        KeystrokeScript script = new KeystrokeScript().Type("gbhdtn vbh ", Layouts.Us);
        FakePlatform platform = On(Enumerable.Range(0, presses).Aggregate(script, (playing, _) => playing.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl)));

        Run(platform, _hint, NextOnly);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AnAcceptedPhrase_EndsTheUndoWindowOfTheConversionItCameWith()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("gbhdtn vbh ", Layouts.Us).PressHotkey(Hotkey.AcceptTypoFix).Undo());

        Run(platform, _hint, NextOnly);

        // Both Backspaces delete, the Space and a letter.
        Assert.Equal("привет ми", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Fact]
    public void AfterEnter_NoHintComesBack()
    {
        FakePlatform platform = On("gbhdtn vbh\n");

        Run(platform, _hint, NextOnly);

        Assert.Equal("gbhdtn мир\n", platform.Surface.Text);
        Assert.Equal([new TypoHint("gbhdtn", "привет", "ru"), null], _hints);
    }

    // Ignored hints.

    [Fact]
    public void AWordCorrectedWithTheNext_IsNoIgnoredHint()
    {
        FakePlatform platform = On("gbhdtn vbh gbhdtn vbh gbhdtn vbh gbhdtn vbh ", refusesSwitches: true);

        Run(platform, _auto, NextOnly);

        Assert.Equal("привет мир привет мир привет мир привет мир ", platform.Surface.Text);
        Assert.Empty(_userData.TypoExceptions);
    }

    [Fact]
    public void AHintThatCameBack_IsIgnoredOnceForBoth()
    {
        FakePlatform platform = On("gbhdtn vbh gbhdtn vbh hello gbhdtn vbh ", refusesSwitches: true);

        Run(platform, _hint, NextOnly);

        // Two ignored, the third still shown: with each word's first hint counted too there would be an exception.
        Assert.Empty(_userData.TypoExceptions);
        Assert.Equal(new TypoHint("gbhdtn мир", "привет мир", "ru"), _hints[^2]);
    }

    [Theory]
    [InlineData("gbhdtn hello gbhdtn hello gbhdtn hello ")]
    [InlineData("gbhdtn z\ngbhdtn z\ngbhdtn z\n")]
    public void AHintTheNextWordLeaves_IsIgnored(string typed)
    {
        Run(On(typed), _hint, NextOnly);

        Assert.Equal(("en", "gbhdtn", TypoExceptionSource.Ignored), Assert.Single(_userData.TypoExceptions));
    }

    [Fact]
    public void AHintIgnoredBeforeAClick_IsCounted()
    {
        KeystrokeScript script = new();
        for (int i = 0; i < 3; i++)
        {
            script = script.Type("gbhdtn v", Layouts.Us).Click();
        }

        Run(On(script), _hint, NextOnly);

        Assert.Equal(("en", "gbhdtn", TypoExceptionSource.Ignored), Assert.Single(_userData.TypoExceptions));
    }

    /// <summary>страна of class 20 and страда of the class given, each one edit from `cnhff`; and мир.</summary>
    private static TestLexicons Between(byte classOfSecond) =>
        new TestLexicons(("ru", ["страна", "страда", "мир"]), ("en", ["hello"])).WithClass("ru", "страна", 20).WithClass("ru", "страда", classOfSecond);

    private static FakePlatform On(string typed, LayoutInfo[]? installed = null, FocusSnapshot? focus = null, string surface = "", bool refusesSwitches = false) =>
        On(new KeystrokeScript().Type(typed, Layouts.Us), installed, focus, surface, refusesSwitches);

    private static FakePlatform On(
        KeystrokeScript script, LayoutInfo[]? installed = null, FocusSnapshot? focus = null, string surface = "", bool refusesSwitches = false, LayoutInfo? current = null)
    {
        var platform = new FakePlatform(installed ?? [Layouts.Us, Layouts.Russian], (current ?? Layouts.Us).Id, script, surface);
        platform.Layouts.RefusesSwitches = refusesSwitches;
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.AcceptTypoFix, new KeyChord(ModifierState.Ctrl, new ScanCode(0x23, IsExtended: false)))]);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    /// <summary>Runs the engine until the script has played, en, ru and uk enabled, keeping the hints it publishes.</summary>
    private Engine Run(FakePlatform platform, EngineSettings settings, Thresholds thresholds, TestLexicons? lexicons = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Words,
            _userData,
            TestLanguages.Enabled,
            thresholds,
            _diagnostics,
            platform.Time,
            settings);
        engine.TypoHintChanged += (_, hint) => _hints.Add(hint);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
