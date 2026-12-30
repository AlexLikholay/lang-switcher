using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Manual conversion of ticket 028 on the fake platform (ARCHITECTURE §5.6, ADR-0014, ADR-0025, ADR-0027; decisions of
/// 2026-12-04): double Right Ctrl converts the current token, or the previous one when its boundary was Space, cycling
/// through the other layouts' texts, best score first, and back to the original, switching the layout each time. Every
/// automatic rule is bypassed; a password field converts nothing. The text a cycle ends on is learned after two kept
/// conversions, journalled and labelled. "Add last word to dictionary" adds the last finished word to the user lexicon.
/// The engine decides with the golden lexicon {ru: привет, как, en: hello} and the lowest thresholds unless a test says
/// otherwise, on the fake platform's clock, with user data the test can read.
/// </summary>
public sealed class ManualConversionTests
{
    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    /// <summary>A lexicon without привет: ghbdtn is not converted automatically.</summary>
    private static TestLexicons WithoutPrivet => new(("ru", ["как"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    [Fact]
    public void Ghbdtn_DoubleRightCtrl_BecomesПривет_InRussian()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal([new ReplacementPlan(6, "привет", BoundaryKind.None, Layouts.Russian.Id, "ghbdtn")], injector.Plans);
        Assert.Equal([null], injector.Gates);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    [Fact]
    public void Ghbdtn_DoubleRightCtrlAgain_IsTheOriginalAgain_InThePreviousLayout_TheIdenticalUkrainianTextSkipped()
    {
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us))), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(
            [
                new ReplacementPlan(6, "привет", BoundaryKind.None, Layouts.Russian.Id, "ghbdtn"),
                new ReplacementPlan(6, "ghbdtn", BoundaryKind.None, Layouts.Us.Id, "привет"),
            ],
            injector.Plans);
    }

    [Fact]
    public void TheTexts_AreOrderedByScore_ThenTheOriginal_AndCycleAround()
    {
        // ghbdsn types привіт in Ukrainian, a word of class 3, and привыт in Russian, no word.
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdsn", Layouts.Us))))),
            Layouts.Us,
            Layouts.Us,
            Layouts.Russian,
            Layouts.Ukrainian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, Privit, injector: injector);

        Assert.Equal(["привіт", "привыт", "ghbdsn", "привіт"], injector.Plans.Select(plan => plan.Text));
        Assert.Equal([Layouts.Ukrainian.Id, Layouts.Russian.Id, Layouts.Us.Id, Layouts.Ukrainian.Id], injector.Plans.Select(plan => plan.TargetLayout));
        Assert.Equal("привіт", platform.Surface.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IdenticalTexts_AreOneText_InTheLayoutThatScoresBest(bool ukrainianFirst)
    {
        // vfif types маша in Russian and in Ukrainian; it is a Ukrainian word only.
        LayoutInfo[] installed = ukrainianFirst ? [Layouts.Us, Layouts.Ukrainian, Layouts.Russian] : [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("vfif", Layouts.Us)), Layouts.Us, installed);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, new TestLexicons(("ru", ["как"]), ("uk", ["маша"]), ("en", ["hello"])), injector: injector);

        Assert.Equal([new ReplacementPlan(4, "маша", BoundaryKind.None, Layouts.Ukrainian.Id, "vfif")], injector.Plans);
    }

    [Fact]
    public void ALayoutOfALanguageDisabledInTheSettings_IsNoText()
    {
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["привет"]), ("uk", ["як"]), ("en", ["hello"])), enabled: new HashSet<string>(["en", "uk"], StringComparer.Ordinal));

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("a letter")]
    [InlineData("a click")]
    [InlineData("another focus")]
    public void ACycle_EndsOnAKeyOrAResetTrigger_AndCountsThen(string end)
    {
        KeystrokeScript script = DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us));
        _ = end switch
        {
            "a letter" => script.Type("х", Layouts.Russian),
            "a click" => script.Click(),
            _ => script.Focus(FocusSnapshots.OtherTextField),
        };
        FakePlatform platform = OnTextField(script, Layouts.Us);

        Engine engine = Run(platform);

        Assert.True(Assert.Single(engine.Journal.Entries).IsManual);
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void AnOovText_IsConverted()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("vfif", Layouts.Us)), Layouts.Us);

        Run(platform);

        Assert.Equal("маша", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void EveryAutomaticRule_IsBypassed_AShortWord_AWordOfTheCurrentLanguage_AnException()
    {
        // ns types ты; hello is an English word; ghbdtn has an exception en→ru.
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(
                DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ns", Layouts.Us)).Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("hello", Layouts.Us))
                    .Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("ghbdtn", Layouts.Us)),
            Layouts.Us);
        _userData.WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");

        Run(platform);

        Assert.Equal("ты руддщ привет", platform.Surface.Text);
    }

    [Fact]
    public void TheJustFinishedToken_IsConverted_AfterASpace_WithItsSpace()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us)), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, WithoutPrivet, injector: injector);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal([new ReplacementPlan(7, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn ")], injector.Plans);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\t")]
    public void AfterAnEnterOrTabBoundary_DoubleRightCtrl_DoesNothingToThePreviousToken(string boundary)
    {
        // A field that cannot read its text, so that no verification stands in for the rule.
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn" + boundary, Layouts.Us)), Layouts.Us, FocusSnapshots.UnreadableTextField);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, WithoutPrivet, injector: injector);

        Assert.Equal("ghbdtn" + boundary, platform.Surface.Text);
        Assert.Empty(injector.Plans);
    }

    [Fact]
    public void AfterTheCurrentTokenWasStarted_TheJustFinishedTokenIsNotReached()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn rfr", Layouts.Us)), Layouts.Us);

        Run(platform, WithoutPrivet);

        Assert.Equal("ghbdtn как", platform.Surface.Text);
    }

    [Fact]
    public void AnIncompleteToken_IsNotConverted()
    {
        // The Backspace deleted the Space the buffer saw no key of the token for: ghbdtn joins text the buffer never saw.
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ab ", Layouts.Us).Press(KeyKind.Backspace).Type("ghbdtn", Layouts.Us)), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, WithoutPrivet, injector: injector);

        Assert.Equal("abghbdtn", platform.Surface.Text);
        Assert.Empty(injector.Plans);
    }

    [Fact]
    public void InAPasswordField_NothingHappens()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us, FocusSnapshots.PasswordField);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(injector.Plans);
    }

    [Fact]
    public void InAFieldOfUnknownPasswordStatus_TheTokenIsConverted()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us, FocusSnapshots.UnknownField);

        Run(platform);

        Assert.Equal("привет", platform.Surface.Text);
    }

    [Fact]
    public void RightCtrl_ALetter_RightCtrl_IsNoHotkey()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn", Layouts.Us).Press(KeyKind.RightCtrl).Type("f", Layouts.Us).Press(KeyKind.RightCtrl), Layouts.Us);

        Run(platform, WithoutPrivet);

        Assert.Equal("ghbdtnf", platform.Surface.Text);
    }

    [Theory]
    [InlineData(300, "привет")]
    [InlineData(400, "ghbdtn")]
    public void RightCtrlTwice_IsAHotkeyOnlyWithin300Ms(int pause, string surface)
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn", Layouts.Us).Press(KeyKind.RightCtrl).Wait(pause).Press(KeyKind.RightCtrl), Layouts.Us);

        Run(platform, WithoutPrivet);

        Assert.Equal(surface, platform.Surface.Text);
    }

    [Fact]
    public void AManualConversion_ClosesTheUndoWindow_SoTheBackspacesAfterItAreOrdinary()
    {
        // ghbdtn␣ is corrected to привет␣ and switched to Russian; double Right Ctrl takes the just-finished token back to
        // US; the two Backspaces then delete the Space and a letter. A field that cannot read its text, so that no verification of an undo
        // stands in for the closed window.
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(new KeystrokeScript().Type(" ghbdtn ", Layouts.Us)).Undo(), Layouts.Us, FocusSnapshots.UnreadableTextField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, keyboard: keyboard, injector: injector);

        Assert.Equal(" ghbdt", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(new ReplacementPlan(7, "ghbdtn", BoundaryKind.Space, Layouts.Us.Id, "привет "), injector.Plans[1]);
        Assert.Empty(_userData.Exceptions);
        Assert.Equal([new GateArming(true, false), default], keyboard.Armings);
    }

    [Fact]
    public void AfterAnUndo_TheAsTypedToken_IsConvertedManually_ItsExceptionBypassed()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo()), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Single(_userData.Exceptions);
        Assert.Equal(new ReplacementPlan(6, "привет", BoundaryKind.None, Layouts.Russian.Id, "ghbdtn"), injector.Plans[2]);
    }

    [Fact]
    public void AfterACorrectionThatKeptTheLayout_TheTextOnScreenIsConverted()
    {
        // так is a word of Russian and of Ukrainian: the correction kept US. On screen is так, not nfr.
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(new KeystrokeScript().Type("nfr ", Layouts.Us)), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])), injector: injector);

        Assert.Equal("nfr ", platform.Surface.Text);
        Assert.Equal(new ReplacementPlan(4, "nfr", BoundaryKind.Space, Layouts.Us.Id, "так "), injector.Plans[1]);
    }

    [Fact]
    public void ATokenConvertedManually_IsNotDecidedAutomaticallyAtItsBoundary()
    {
        // Back to the original ghbdtn: without the mark the Space would convert it to привет.
        FakePlatform platform = OnTextField(DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us))).Type(" ", Layouts.Us), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.ManuallyConverted));
        Assert.Empty(engine.Journal.Entries);
    }

    [Fact]
    public void WhenTheSwitchIsNotConfirmed_TheTextStaysConverted_AndTheTokenIsForgotten()
    {
        // A field that cannot read its text, so that no verification stands in for forgetting the token.
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us))).Type(" ", Layouts.Us), Layouts.Us, FocusSnapshots.UnreadableTextField);
        platform.Layouts.RefusesSwitches = true;
        var injector = new SpyInjector(platform.Injector);

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Single(injector.Plans);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.SwitchUnconfirmed));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.False(entry.LayoutSwitched);
    }

    [Fact]
    public void WhenTheApplicationChangedTheText_VerificationMismatches_AndNothingIsConverted()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us))), Layouts.Us);
        platform.Surface.AutoCorrect = text => text.EndsWith("ghbdtn", StringComparison.Ordinal) ? text[..^1] + "N" : text;
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("ghbdtN", platform.Surface.Text);
        Assert.Empty(injector.Plans);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    /// <summary>ADR-0071.</summary>
    [Fact]
    public void WhereTheApplicationCapitalisedTheText_TheTokenIsConverted()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us);
        platform.Surface.AutoCorrect = text => text == "ghbdtn" ? "Ghbdtn" : text;

        Run(platform);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Fact]
    public void WhereTheFocusCannotReadItsText_TheVerifierIsNotAsked_AndTheTokenIsConverted()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us, FocusSnapshots.UnreadableTextField);

        Run(platform);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void AManualConversionThePlatformRefuses_ChangesNothing()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us);
        platform.Injector.RefusesPlans = true;

        Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.NotInserted));
    }

    [Fact]
    public void TheTextACycleEndsOn_IsJournalled_AndLabelledInTheContextHistory()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)).Type(" ", Layouts.Us), Layouts.Us);

        Engine engine = Run(platform);

        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal(
            (Layouts.Us.Id, "en", "ru", (LayoutId?)Layouts.Russian.Id, true, "ghbdtn", "привет", BoundaryKind.None, false, true),
            (entry.SourceLayout, entry.SourceLanguage, entry.TargetLanguage, entry.TargetLayout, entry.LayoutSwitched, entry.AsTyped, entry.Text, entry.Boundary, entry.IsUndo, entry.IsManual));
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void ACycleNotEnded_CountsNothing()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Empty(engine.Journal.Entries);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void AManualConversionOfACorrectedToken_ReplacesTheCorrectionsLabel()
    {
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us)).Type("x", Layouts.Us), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Equal("ghbdtn x", platform.Surface.Text);
        Assert.Equal(["en"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void TwoManualConversionsToRussian_OfGhbdtnAndGhbdtnCapitalised_LearnAnEntry()
    {
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)).Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("Ghbdtn", Layouts.Us))
                .Type(" ", Layouts.Us),
            Layouts.Us);

        Run(platform, WithoutPrivet);

        Assert.Equal("привет Привет ", platform.Surface.Text);
        Assert.Equal([("ru", "Привет", UserLexiconSource.Learned)], _userData.AddedWords);
    }

    [Fact]
    public void ATextThatIsNoWord_IsNotLearned()
    {
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("vg3", Layouts.Us)).Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("vg3", Layouts.Us))
                .Type(" ", Layouts.Us),
            Layouts.Us);

        Run(platform);

        Assert.Equal("мп3 мп3 ", platform.Surface.Text);
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void OneManualConversion_ThenARestart_LearnsNothing()
    {
        foreach (int run in new[] { 1, 2 })
        {
            FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)).Type(" ", Layouts.Us), Layouts.Us);

            Run(platform, WithoutPrivet);

            Assert.Equal("привет ", platform.Surface.Text);
        }

        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void ALearnedEntry_MakesTheTextEligible()
    {
        FakePlatform platform = OnTextField(
            DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("vfif", Layouts.Us)).Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("vfif", Layouts.Us))
                .Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("vfif ", Layouts.Us),
            Layouts.Us);

        Run(platform);

        Assert.Equal("маша маша маша ", platform.Surface.Text);
    }

    [Fact]
    public void OnlyTheTextACycleEndsOn_IsLearned()
    {
        // Twice: привіт (uk), then привыт (ru), kept. Then twice through every text and back to the original.
        KeystrokeScript script = new();
        foreach (int _ in new[] { 1, 2 })
        {
            DoubleRightCtrl(DoubleRightCtrl(script.Type("ghbdsn", Layouts.Us))).Type(" ", Layouts.Us).SwitchLayout(Layouts.Us.Id);
        }

        foreach (int _ in new[] { 1, 2 })
        {
            DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(script.Type("ghbdsn", Layouts.Us)))).Type(" ", Layouts.Us);
        }

        FakePlatform platform = OnTextField(script, Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, Privit);

        Assert.Equal("привыт привыт ghbdsn ghbdsn ", platform.Surface.Text);
        Assert.Equal([("ru", "привыт", UserLexiconSource.Learned)], _userData.AddedWords);
    }

    [Fact]
    public void AddLastWord_AfterKekSpaceInUs_AddsKekToTheEnglishUserLexicon_WhichThenVetoesIt()
    {
        // kek types лул in Russian; with лул a Russian word, kek␣ would be converted.
        FakePlatform first = OnTextField(new KeystrokeScript().Type("kek ", Layouts.Us).Click(), Layouts.Us);
        Run(first, WithoutPrivet, addLastWordOnClick: true);

        Assert.Equal([("en", "kek", UserLexiconSource.Manual)], _userData.AddedWords);
        FakePlatform second = OnTextField(new KeystrokeScript().Type("kek ", Layouts.Us), Layouts.Us);
        Run(second, Lul);
        Assert.Equal("kek ", second.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void WithoutTheWord_KekSpaceIsConverted()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("kek ", Layouts.Us), Layouts.Us);

        Run(platform, Lul);

        Assert.Equal("лул ", platform.Surface.Text);
    }

    [Fact]
    public void AddLastWord_AddsTheCoreOfTheWord_WithoutItsPunctuation()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("kek? ", Layouts.Us).Click(), Layouts.Us);

        Run(platform, WithoutPrivet, addLastWordOnClick: true);

        Assert.Equal([("en", "kek", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Fact]
    public void AddLastWord_AfterACorrection_AddsTheCorrectedWordToItsLanguage()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Click(), Layouts.Us);

        Run(platform, addLastWordOnClick: true);

        Assert.Equal([("ru", "привет", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Fact]
    public void AddLastWord_AfterACorrectionToATextOfTwoLanguages_AddsNothing()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("nfr ", Layouts.Us).Click(), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])), addLastWordOnClick: true);

        Assert.Equal("так ", platform.Surface.Text);
        Assert.Empty(_userData.AddedWords);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("x", 0)]
    public void AddLastWord_AfterAnUndo_AddsTheUndoneWord_UntilMoreKeysJoinIt(string typedNext, int added)
    {
        // The undone word is no finished token again (ADR-0050), but it is the last word on screen.
        KeystrokeScript script = new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(typedNext, Layouts.Us).Click();
        FakePlatform platform = OnTextField(script, Layouts.Us);

        Run(platform, addLastWordOnClick: true);

        Assert.Equal("ghbdtn" + typedNext, platform.Surface.Text);
        Assert.Equal(added, _userData.AddedWords.Count);
        Assert.All(_userData.AddedWords, word => Assert.Equal(("en", "ghbdtn", UserLexiconSource.Manual), word));
    }

    [Fact]
    public void AddLastWord_AfterTheUndoneWordWasConvertedManually_AddsTheTextOnScreen()
    {
        KeystrokeScript script = DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo()).Click();
        FakePlatform platform = OnTextField(script, Layouts.Us);

        Run(platform, addLastWordOnClick: true);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal([("ru", "привет", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Fact]
    public void AddLastWord_AfterTheUndoneWordsConversionWasNotConfirmed_AddsNothing()
    {
        // The conversion, the third plan, types привет but the layout stays: the token is forgotten, as any other.
        FakePlatform platform = OnTextField(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo()).Click(), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { Before = plans => platform.Layouts.RefusesSwitches = plans == 3 };

        Run(platform, injector: injector, addLastWordOnClick: true);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(3, injector.Plans.Count);
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void AddLastWord_AfterTheUndoneWordWasDeleted_AddsNothing()
    {
        KeystrokeScript script = new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo();
        for (int i = 0; i < "ghbdtn".Length; i++)
        {
            _ = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = OnTextField(script.Click(), Layouts.Us);

        Run(platform, addLastWordOnClick: true);

        Assert.Empty(platform.Surface.Text);
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void AddLastWord_AfterTheWordWasDeleted_AddsNothing()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("kek ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Click(), Layouts.Us);

        Run(platform, WithoutPrivet, addLastWordOnClick: true);

        Assert.Equal("ke", platform.Surface.Text);
        Assert.Empty(_userData.AddedWords);
    }

    [Theory]
    [MemberData(nameof(FieldsWithoutPositiveEvidence))]
    public void AddLastWord_InAPasswordFieldOrOneOfUnknownStatus_AddsNothing(string field)
    {
        FocusSnapshot focus = field == "password" ? FocusSnapshots.PasswordField : FocusSnapshots.UnknownField;
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("kek ", Layouts.Us).Click(), Layouts.Us, focus);

        Run(platform, WithoutPrivet, addLastWordOnClick: true);

        Assert.Empty(_userData.AddedWords);
    }

    public static TheoryData<string> FieldsWithoutPositiveEvidence => ["password", "unknown"];

    /// <summary>ghbdsn types привіт in Ukrainian, a word of class 3, and привыт in Russian, no word.</summary>
    private static TestLexicons Privit => new TestLexicons(("ru", ["как"]), ("uk", ["привіт"]), ("en", ["hello"])).WithClass("uk", "привіт", 3);

    /// <summary>kek types лул in Russian.</summary>
    private static TestLexicons Lul => new(("ru", ["лул"]), ("en", ["hello"]));

    private static KeystrokeScript DoubleRightCtrl(KeystrokeScript script) => script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);

    /// <summary>
    /// The layouts given installed (US and Russian by default), the layout given current, and the focus given (a text
    /// field that is no password field by default) published; the gate is not armed by the test.
    /// </summary>
    private static FakePlatform OnTextField(KeystrokeScript script, LayoutInfo current, params LayoutInfo[] installed) =>
        OnTextField(script, current, FocusSnapshots.TextField, installed);

    private static FakePlatform OnTextField(KeystrokeScript script, LayoutInfo current, FocusSnapshot focus, params LayoutInfo[] installed)
    {
        var platform = new FakePlatform(installed.Length == 0 ? [Layouts.Us, Layouts.Russian] : installed, current.Id, script);
        platform.Focus.Publish(focus);
        return platform;
    }

    /// <summary>
    /// Runs the engine on the platform until the script has played, with the lexicons given (the golden ones by default),
    /// the test's user data, the languages given enabled (en, ru and uk by default), the lowest thresholds, and the keyboard and injector given (the
    /// platform's by default); it reports to the test's sink. With <paramref name="addLastWordOnClick"/>, each mouse click
    /// stands for the tray menu's "add last word to dictionary".
    /// </summary>
    private Engine Run(
        FakePlatform platform,
        TestLexicons? lexicons = null,
        IKeyboardSource? keyboard = null,
        ITextInjector? injector = null,
        bool addLastWordOnClick = false,
        IReadOnlySet<string>? enabled = null)
    {
        var commanding = new CommandOnClick(keyboard ?? platform.Keyboard);
        var engine = new Engine(
            addLastWordOnClick ? commanding : keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            injector ?? platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Golden,
            _userData,
            enabled ?? TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            new EngineSettings { UndosBeforeException = 1 });
        commanding.Engine = engine;
        EngineThread.RunUntilStopped(engine);
        return engine;
    }

    /// <summary>Passes every plan to the platform's injector, recording it with its closing.</summary>
    private sealed class SpyInjector(ITextInjector inner) : ITextInjector
    {
        internal List<ReplacementPlan> Plans { get; } = [];

        internal List<GateEpoch?> Gates { get; } = [];

        /// <summary>Runs before each plan, with how many came up to it.</summary>
        internal Action<int>? Before { get; init; }

        public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Plans.Add(plan);
            Before?.Invoke(Plans.Count);
            Gates.Add(heldGate);
            return inner.ApplyAsync(plan, heldGate);
        }
    }

    /// <summary>The keyboard source given; after each mouse click it reports, the tray menu's command reaches the engine.</summary>
    private sealed class CommandOnClick(IKeyboardSource inner) : IKeyboardSource
    {
        internal Engine? Engine { get; set; }

        public IAsyncEnumerable<InputEvent> Events => Play();

        public void SetArming(GateArming arming) => inner.SetArming(arming);

        public void OpenGate(GateRelease release) => inner.OpenGate(release);

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);

        private async IAsyncEnumerable<InputEvent> Play()
        {
            await foreach (InputEvent inputEvent in inner.Events)
            {
                yield return inputEvent;
                if (inputEvent is MouseDown)
                {
                    Engine!.AddLastWordToDictionary();
                }
            }
        }
    }
}
