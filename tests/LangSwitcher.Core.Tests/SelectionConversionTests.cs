using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Selection conversion of ticket 029 on the fake platform (ARCHITECTURE §5.6, ADR-0014, ADR-0025; decisions of
/// 2026-12-04): double Right Ctrl with a non-empty selection, or the "convert selection" command through the clipboard,
/// types the whole selection converted to the next target language, cycling back to the original. Per word the source
/// layout is told by the script and the letters; words already in the target's script stay, as do non-letters at a word's
/// edges and between words. Nothing is learned, journalled or labelled. The engine decides with the lexicon
/// {ru: привет, как, uk: як, en: hello} and the lowest thresholds, on the fake platform's clock; US, Russian and Ukrainian are
/// installed and US is current unless a test says otherwise.
/// </summary>
public sealed class SelectionConversionTests
{
    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("uk", ["як"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    [Fact]
    public void GhbdtnVbh_Selected_DoubleRightCtrl_BecomesПриветМир_InRussian_TypedOverTheSelection()
    {
        FakePlatform platform = OnTextField("ghbdtn vbh", DoubleRightCtrl(SelectAll("ghbdtn vbh")), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("привет мир", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal([new ReplacementPlan(0, "привет мир", BoundaryKind.None, Layouts.Russian.Id, string.Empty)], injector.Plans);
        Assert.Equal([null], injector.Gates);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    [Fact]
    public void РуддщЦщкдв_Selected_BecomesHelloWorld_InUs()
    {
        FakePlatform platform = OnTextField("руддщ цщкдв", DoubleRightCtrl(SelectAll("руддщ цщкдв")), Layouts.Russian);

        Run(platform);

        Assert.Equal("hello world", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ACyrillicWordOfLettersCommonToRussianAndUkrainian_IsConverted_WithNeitherCurrentNorSwitchedTo_AsBothTypeItWithTheSameKeys()
    {
        FakePlatform platform = OnTextField("руддщ", DoubleRightCtrl(SelectAll("руддщ")), Layouts.Us);

        Run(platform);

        Assert.Equal("hello", platform.Surface.Text);
    }

    [Fact]
    public void Привіт_WithALetterOfUkrainianOnly_BecomesGhbdsn_InEnglish_ThoughRussianIsTheCurrentAndLastManualLayout()
    {
        KeystrokeScript script = new KeystrokeScript().SwitchLayout(Layouts.Russian.Id);
        FakePlatform platform = OnTextField("привіт", DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(SelectAll("привіт", script)))), Layouts.Ukrainian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        // One text to cycle through: Russian keeps a Cyrillic word as it is.
        Assert.Equal(["ghbdsn", "привіт", "ghbdsn"], injector.Plans.Select(plan => plan.Text));
        Assert.Equal([Layouts.Us.Id, Layouts.Russian.Id, Layouts.Us.Id], injector.Plans.Select(plan => plan.TargetLayout));
        Assert.Equal("ghbdsn", platform.Surface.Text);
    }

    [Fact]
    public void HelloМир_ToRussian_IsРуддщМир_TheCyrillicWordUnchanged_AndToEnglish_HelloVbh()
    {
        FakePlatform platform = OnTextField("hello мир", DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(SelectAll("hello мир")))), Layouts.Us, Layouts.Us, Layouts.Russian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        // Both texts score alike: the installed order decides.
        Assert.Equal(["hello vbh", "руддщ мир", "hello мир"], injector.Plans.Select(plan => plan.Text));
        Assert.Equal([Layouts.Us.Id, Layouts.Russian.Id, Layouts.Us.Id], injector.Plans.Select(plan => plan.TargetLayout));
    }

    [Fact]
    public void TheTexts_AreOrderedByScore_IdenticalTextsAreOne_InTheLayoutThatScoresBest()
    {
        // ghbdtn types привет in Russian and in Ukrainian; it is a Russian word only. мир converts to vbh in English.
        FakePlatform platform = OnTextField(
            "ghbdtn мир", DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(SelectAll("ghbdtn мир")))), Layouts.Us, Layouts.Us, Layouts.Ukrainian, Layouts.Russian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal(["привет мир", "ghbdtn vbh", "ghbdtn мир"], injector.Plans.Select(plan => plan.Text));
        Assert.Equal([Layouts.Russian.Id, Layouts.Us.Id, Layouts.Us.Id], injector.Plans.Select(plan => plan.TargetLayout));
    }

    [Fact]
    public void PunctuationDigitsAndLineBreaks_ArePreserved()
    {
        // The / between the letters of vbh/vbh types a dot in Russian, no letter: it stays.
        const string selection = "(ghbdtn), vbh 42!\r\nghbdtn.\n\tvbh? vbh/vbh";
        FakePlatform platform = OnTextField(selection, DoubleRightCtrl(SelectAll(selection)), Layouts.Us, Layouts.Us, Layouts.Russian);

        Run(platform);

        Assert.Equal("(привет), мир 42!\r\nпривет.\n\tмир? мир/мир", platform.Surface.Text);
    }

    [Fact]
    public void KeysBetweenLetters_TypeTheirLettersInTheTarget_KeysAtTheEdgesStay()
    {
        // ж, ю, б and э are typed on punctuation keys in US.
        const string selection = "k.,jdm gj'nf ;tyf ,eltn ghbdtn, vbh.";
        FakePlatform platform = OnTextField(selection, DoubleRightCtrl(SelectAll(selection)), Layouts.Us, Layouts.Us, Layouts.Russian);

        Run(platform);

        Assert.Equal("любовь поэта ;ена ,удет привет, мир.", platform.Surface.Text);
    }

    [Fact]
    public void ALetterThatTheTargetTypesAsPunctuation_IsConverted()
    {
        FakePlatform platform = OnTextField("жена, любовь", DoubleRightCtrl(SelectAll("жена, любовь")), Layouts.Russian, Layouts.Us, Layouts.Russian);

        Run(platform);

        Assert.Equal(";tyf, k.,jdm", platform.Surface.Text);
    }

    [Fact]
    public void CapitalLetters_StayCapital()
    {
        FakePlatform platform = OnTextField("Ghbdtn VBH", DoubleRightCtrl(SelectAll("Ghbdtn VBH")), Layouts.Us, Layouts.Us, Layouts.Russian);

        Run(platform);

        Assert.Equal("Привет МИР", platform.Surface.Text);
    }

    [Fact]
    public void Cycling_ReturnsExactlyTheOriginal_InTheLayoutActiveBeforeTheFirstPress_DeletingEachTextBeforeTheNext()
    {
        const string selection = "ghbdtn, vbh\r\nhello мир";
        FakePlatform platform = OnTextField(
            "> " + selection + " <",
            DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Select(2, selection.Length)))),
            Layouts.Us,
            Layouts.Us,
            Layouts.Russian);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Equal("> " + selection + " <", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(
            [
                new ReplacementPlan(0, "привет, мир\r\nруддщ мир", BoundaryKind.None, Layouts.Russian.Id, string.Empty),

                // A line break of \r\n goes with one Backspace.
                new ReplacementPlan(21, "ghbdtn, vbh\r\nhello vbh", BoundaryKind.None, Layouts.Us.Id, "привет, мир\r\nруддщ мир"),
                new ReplacementPlan(21, selection, BoundaryKind.None, Layouts.Us.Id, "ghbdtn, vbh\r\nhello vbh"),
            ],
            injector.Plans);
    }

    [Fact]
    public void ASelectionOfTheMaximumLength_IsConverted_ALongerOne_IsNot_AndNothingElseHappens()
    {
        string longest = string.Concat(Enumerable.Repeat("ghbdtn ", 36)) + "vbh1"; // 256 UTF-16 units
        Assert.Equal(SelectionConversion.MaxLength, longest.Length);
        FakePlatform converted = OnTextField(longest, DoubleRightCtrl(SelectAll(longest)), Layouts.Us, Layouts.Us, Layouts.Russian);
        FakePlatform ignored = OnTextField(longest + "1", DoubleRightCtrl(SelectAll(longest + "1")), Layouts.Us, Layouts.Us, Layouts.Russian);
        var injector = new SpyInjector(ignored.Injector);

        Run(converted);
        Run(ignored, injector: injector);

        Assert.StartsWith("привет привет", converted.Surface.Text, StringComparison.Ordinal);
        Assert.Empty(injector.Plans);
        Assert.Equal(longest + "1", ignored.Surface.Text);
        Assert.Equal(Layouts.Us.Id, ignored.Layouts.Current);
    }

    [Fact]
    public void ASelectionWithACharacterOutsideTheBasicPlane_IsNotConverted()
    {
        FakePlatform platform = OnTextField("ghbdtn \U0001F600", DoubleRightCtrl(SelectAll("ghbdtn \U0001F600")), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Empty(injector.Plans);
    }

    [Fact]
    public void ASelectionWithNothingToConvert_ChangesNothing()
    {
        FakePlatform platform = OnTextField("42, 7!", DoubleRightCtrl(SelectAll("42, 7!")), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Empty(injector.Plans);
        Assert.Equal("42, 7!", platform.Surface.Text);
    }

    [Theory]
    [InlineData("ыі vbh", "ыі мир")]
    [InlineData("vbh,мир ghbdtn", "vbh,мир привет")]
    [InlineData("café ghbdtn", "café привет")]
    public void AWordOfLettersOfNoOneLanguage_OrOfTwoScripts_OrOfALetterNoPackKnows_Stays(string selection, string expected)
    {
        FakePlatform platform = OnTextField(selection, DoubleRightCtrl(SelectAll(selection)), Layouts.Us);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void ALayoutThatTypesALetterOutsideItsLanguagesAlphabet_IsNoSourceOfIt()
    {
        // Russian with Latin letters types v, e and t under ru, whose alphabet has none of them: vet is US's alone.
        FakePlatform platform = OnTextField("vet", DoubleRightCtrl(SelectAll("vet")), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.RussianWithLatinLetters);

        Run(platform);

        Assert.Equal("муе", platform.Surface.Text);
    }

    [Fact]
    public void AWordWithALetterWhoseKeyTheTargetLayoutDoesNotRender_StaysWhole()
    {
        // A US layout without the key of v, which types м in Russian.
        ScanCode v = Layouts.Us.Map.Entries.Single(entry => entry is { Text: "v", Modifiers: ModifierState.None }).Code;
        var usWithoutV = new LayoutInfo(new LayoutId("test:en-no-v"), "en", new LayoutMap(Layouts.Us.Map.Entries.Where(entry => entry.Code != v)));
        FakePlatform platform = OnTextField("мир руддщ", DoubleRightCtrl(SelectAll("мир руддщ")), Layouts.Russian, usWithoutV, Layouts.Russian);

        Run(platform);

        Assert.Equal("мир hello", platform.Surface.Text);
    }

    [Theory]
    [InlineData("current")]
    [InlineData("last manual")]
    public void TheLayoutSwitchedTo_IsTheCurrentLayoutOfTheTargetLanguage_ElseItsLastManualLayout_ElseItsFirstInstalled(string which)
    {
        // Russian (Typewriter) types Russian letters as Russian does; Russian is installed first.
        KeystrokeScript script = which == "current"
            ? new KeystrokeScript()
            : new KeystrokeScript().SwitchLayout(Layouts.RussianTypewriter.Id).SwitchLayout(Layouts.Us.Id);
        LayoutInfo current = which == "current" ? Layouts.RussianTypewriter : Layouts.Us;
        FakePlatform platform = OnTextField("ghbdtn", DoubleRightCtrl(SelectAll("ghbdtn", script)), current, Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter);
        FakePlatform first = OnTextField("ghbdtn", DoubleRightCtrl(SelectAll("ghbdtn")), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter);

        Run(platform);
        Run(first);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.RussianTypewriter.Id, platform.Layouts.Current);
        Assert.Equal(Layouts.Russian.Id, first.Layouts.Current);
    }

    [Fact]
    public void ALanguageDisabledInTheSettings_IsNoTarget()
    {
        FakePlatform platform = OnTextField("ghbdtn", DoubleRightCtrl(SelectAll("ghbdtn")), Layouts.Us);

        Run(platform, enabled: new HashSet<string>(["en", "uk"], StringComparer.Ordinal));

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AWordTwoLayoutsOfItsScriptTypeWithDifferentKeys_Stays_WhenNeitherIsCurrentNorTheLastManualOne()
    {
        // ё is on the ` key in Russian and on the / key in Russian (Typewriter).
        FakePlatform platform = OnTextField(
            "ёлка vbh", DoubleRightCtrl(DoubleRightCtrl(SelectAll("ёлка vbh"))), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        // No English text: ёлка would stay, and vbh is Latin already.
        Assert.Equal(["ёлка мир", "ёлка vbh"], injector.Plans.Select(plan => plan.Text));
    }

    [Theory]
    [InlineData("current")]
    [InlineData("last manual")]
    public void AWordTwoLayoutsOfItsScriptTypeWithDifferentKeys_IsTypedWithTheKeysOfTheCurrentOrTheLastManualOne(string which)
    {
        KeystrokeScript script = which == "current"
            ? new KeystrokeScript()
            : new KeystrokeScript().SwitchLayout(Layouts.RussianTypewriter.Id).SwitchLayout(Layouts.Us.Id);
        LayoutInfo current = which == "current" ? Layouts.RussianTypewriter : Layouts.Us;
        FakePlatform platform = OnTextField("ёлка", DoubleRightCtrl(SelectAll("ёлка", script)), current, Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter);

        Run(platform);

        Assert.Equal("/krf", platform.Surface.Text);
    }

    [Fact]
    public void ALaterPress_VerifiesTheTextBeforeTheCaret_AndAMismatchEndsTheCycle()
    {
        FakePlatform platform = OnTextField("ghbdtn vbh", DoubleRightCtrl(DoubleRightCtrl(SelectAll("ghbdtn vbh"))), Layouts.Us, Layouts.Us, Layouts.Russian);

        // The application capitalises the second word of what is typed.
        platform.Surface.AutoCorrect = text => text == "привет мир" ? "привет Мир" : text;
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Single(injector.Plans);
        Assert.Equal("привет Мир", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    /// <summary>ADR-0071.</summary>
    [Fact]
    public void ALaterPress_GoesOn_WhereTheApplicationCapitalisedTheFirstLetter()
    {
        FakePlatform platform = OnTextField("ghbdtn vbh", DoubleRightCtrl(DoubleRightCtrl(SelectAll("ghbdtn vbh"))), Layouts.Us, Layouts.Us, Layouts.Russian);
        platform.Surface.AutoCorrect = text => text == "привет мир" ? "Привет мир" : text;

        Run(platform);

        Assert.Equal("ghbdtn vbh", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Fact]
    public void OnAFocusThatCannotReadItsText_ALaterPressIsNotVerified()
    {
        FakePlatform platform = OnTextField(
            "ghbdtn vbh",
            DoubleRightCtrl(DoubleRightCtrl(SelectAll("ghbdtn vbh"))),
            Layouts.Us,
            FocusSnapshots.UnreadableTextField,
            Layouts.Us,
            Layouts.Russian);
        var verifier = new CountingVerifier(platform.Verifier);

        Run(platform, verifier: verifier);

        Assert.Equal("ghbdtn vbh", platform.Surface.Text);
        Assert.Equal(0, verifier.Calls);
    }

    [Fact]
    public void InAPasswordField_NothingHappens_AndTheSelectionIsNotRead()
    {
        FakePlatform platform = OnTextField("ghbdtn", DoubleRightCtrl(SelectAll("ghbdtn")), Layouts.Us, FocusSnapshots.PasswordField);
        var selection = new CountingSelectionReader(platform.Selection);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector, selection: selection);

        Assert.Empty(injector.Plans);
        Assert.Equal(0, selection.Calls);
    }

    [Fact]
    public void InAFieldOfUnknownPasswordStatus_TheSelectionIsConverted()
    {
        FakePlatform platform = OnTextField("ghbdtn", DoubleRightCtrl(SelectAll("ghbdtn")), Layouts.Us, FocusSnapshots.UnknownField);

        Run(platform);

        Assert.Equal("привет", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheFocusCannotReadItsSelection_ItIsNotAsked_AndTheCurrentTokenIsConverted()
    {
        FocusSnapshot focus = FocusSnapshots.TextField with { CanReadSelection = false };
        FakePlatform platform = OnTextField(string.Empty, DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us, focus);
        var selection = new CountingSelectionReader(platform.Selection);

        Run(platform, selection: selection);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(0, selection.Calls);
    }

    [Fact]
    public void WithNothingSelected_TheCurrentTokenIsConverted()
    {
        FakePlatform platform = OnTextField(string.Empty, DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us);
        var selection = new CountingSelectionReader(platform.Selection);

        Run(platform, selection: selection);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(1, selection.Calls);
    }

    [Theory]
    [InlineData(30, "привет")]
    [InlineData(31, "ghbdtn")]
    public void ASelectionIsReadWithin30Ms_OrNotAtAll(int delayMs, string expected)
    {
        FakePlatform platform = OnTextField("ghbdtn", DoubleRightCtrl(SelectAll("ghbdtn")), Layouts.Us);
        platform.Selection.Delay = TimeSpan.FromMilliseconds(delayMs);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void TheConvertSelectionCommand_ConvertsTheSelectionThroughTheClipboard_AndCycles_DoubleRightCtrlToo()
    {
        FakePlatform platform = OnTextField("ghbdtn vbh", DoubleRightCtrl(Command(Command(SelectAll("ghbdtn vbh")))), Layouts.Us, Layouts.Us, Layouts.Russian);
        platform.Selection.CanReadSelection = false;
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector, commandOnF12: true);

        Assert.Equal(["привет мир", "ghbdtn vbh", "привет мир"], injector.Plans.Select(plan => plan.Text));
        Assert.Equal("привет мир", platform.Surface.Text);
    }

    [Fact]
    public void TheConvertSelectionCommand_DoesNothing_WithoutTheClipboard_OrInAPasswordField()
    {
        FakePlatform unavailable = OnTextField("ghbdtn", Command(SelectAll("ghbdtn")), Layouts.Us);
        unavailable.Clipboard.IsAvailable = false;
        FakePlatform password = OnTextField("ghbdtn", Command(SelectAll("ghbdtn")), Layouts.Us, FocusSnapshots.PasswordField);
        var unavailableInjector = new SpyInjector(unavailable.Injector);
        var passwordInjector = new SpyInjector(password.Injector);

        Run(unavailable, injector: unavailableInjector, commandOnF12: true);
        Run(password, injector: passwordInjector, commandOnF12: true);

        Assert.Empty(unavailableInjector.Plans);
        Assert.Empty(passwordInjector.Plans);
    }

    [Fact]
    public void TheConvertSelectionCommand_DoesNotConvertTheCurrentToken()
    {
        FakePlatform platform = OnTextField(string.Empty, Command(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector, commandOnF12: true);

        Assert.Empty(injector.Plans);
    }

    [Fact]
    public void NothingIsLearnedJournalledOrLabelled_WhenACycleEndsOnAConvertedSelection()
    {
        // Two conversions of ghbdtn to Russian, each cycle ended by a click: a token's would be learned (ticket 028).
        KeystrokeScript script = DoubleRightCtrl(new KeystrokeScript().Select(0, 6)).Click();
        script = DoubleRightCtrl(script.Select(7, 6)).Click();
        FakePlatform platform = OnTextField("ghbdtn ghbdtn", script, Layouts.Us, Layouts.Us, Layouts.Russian);

        Engine engine = Run(platform);

        Assert.Equal("привет привет", platform.Surface.Text);
        Assert.Empty(_userData.AddedWords);
        Assert.Empty(engine.Journal.Entries);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void AfterASelectionConversion_TheTokenTypedNextToIt_IsIncomplete_AndTheOneAfterIsComplete()
    {
        // The engine arms the gate on the text field; руддщ typed in Russian is hello in US.
        KeystrokeScript script = DoubleRightCtrl(SelectAll("vbh")).Type("руддщ руддщ ", Layouts.Russian);
        FakePlatform platform = OnTextField("vbh", script, Layouts.Us, Layouts.Us, Layouts.Russian);

        Run(platform);

        Assert.Equal("мирруддщ hello ", platform.Surface.Text);
    }

    [Fact]
    public void ASelectionConversion_ClosesTheUndoWindow()
    {
        // ghbdtn␣ is corrected with an undo window open; the application then selects привет, which converts back to
        // ghbdtn. The conversion closes the window, so the two Backspaces delete two letters. Where the focus cannot read its text,
        // an undo would not be stopped by verification.
        KeystrokeScript script = new KeystrokeScript()
            .Type(" ghbdtn ", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Undo();
        FakePlatform platform = OnTextField(string.Empty, script, Layouts.Us, FocusSnapshots.UnreadableTextField, Layouts.Us, Layouts.Russian);
        var selecting = new SelectOnFirstRightCtrl(platform.Keyboard, platform.Surface, LastWord);

        Run(platform, keyboard: selecting);

        // The caret is at the end of the selection, before the space.
        Assert.Equal(" ghbd ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void ANonEmptySelectionWithNothingToConvert_DoesNotLetTheCurrentTokenConvert_WhoseBackspacesWouldDeleteIt()
    {
        // The application selects 42 while ghbdtn is the current token, as an autocompletion may; the focus cannot read its
        // text, so no verification would stop the token's conversion.
        KeystrokeScript script = DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us));
        FakePlatform platform = OnTextField("42 ", script, Layouts.Us, FocusSnapshots.UnreadableTextField);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, keyboard: new SelectOnFirstRightCtrl(platform.Keyboard, platform.Surface, _ => (0, 2)), injector: injector);

        Assert.Empty(injector.Plans);
        Assert.Equal("42 ghbdtn", platform.Surface.Text);
    }

    [Fact]
    public void ASwitchThatIsNotConfirmed_EndsTheCycle()
    {
        FakePlatform platform = OnTextField("ghbdtn", DoubleRightCtrl(DoubleRightCtrl(SelectAll("ghbdtn"))), Layouts.Us, Layouts.Us, Layouts.Russian);
        platform.Layouts.SwitchLatency = TimeSpan.FromMilliseconds(51);
        var injector = new SpyInjector(platform.Injector);

        Run(platform, injector: injector);

        Assert.Single(injector.Plans);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.SwitchUnconfirmed));
    }

    [Fact]
    public void TheConstructor_RejectsANullSelectionReaderOrClipboardBridge()
    {
        var platform = new FakePlatform([Layouts.Us], Layouts.Us.Id, new KeystrokeScript());

        Assert.Throws<ArgumentNullException>(() => Create(platform, selection: null!, platform.Clipboard));
        Assert.Throws<ArgumentNullException>(() => Create(platform, platform.Selection, clipboard: null!));
    }

    /// <summary>Selects the whole text the surface holds at first (its length given), after the script given.</summary>
    private static KeystrokeScript SelectAll(string text, KeystrokeScript? script = null) => (script ?? new KeystrokeScript()).Select(0, text.Length);

    private static KeystrokeScript DoubleRightCtrl(KeystrokeScript script) => script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);

    /// <summary>The "convert selection" command, standing in as F12, which the platform swallows (ticket 074).</summary>
    private static KeystrokeScript Command(KeystrokeScript script) => script.Press(KeyKind.Function);

    private static FakePlatform OnTextField(string text, KeystrokeScript script, LayoutInfo current, params LayoutInfo[] installed) =>
        OnTextField(text, script, current, FocusSnapshots.TextField, installed);

    /// <summary>
    /// The text given on the surface, the layouts given installed (US, Russian and Ukrainian by default), the layout given
    /// current, and the focus given published.
    /// </summary>
    private static FakePlatform OnTextField(string text, KeystrokeScript script, LayoutInfo current, FocusSnapshot focus, params LayoutInfo[] installed)
    {
        var platform = new FakePlatform(installed.Length == 0 ? [Layouts.Us, Layouts.Russian, Layouts.Ukrainian] : installed, current.Id, script, text);
        platform.Focus.Publish(focus);
        return platform;
    }

    private Engine Create(FakePlatform platform, ISelectionReader selection, IClipboardBridge clipboard) => new(
        platform.Keyboard,
        platform.Layouts,
        platform.Focus,
        platform.Injector,
        platform.Verifier,
        selection,
        clipboard,
        Golden,
        _userData,
        TestLanguages.Enabled,
        TestThresholds.Lowest,
        _diagnostics,
        platform.Time);

    /// <summary>
    /// Runs the engine on the platform until the script has played, with the class's lexicons, the test's user data, the
    /// languages given enabled (en, ru and uk by default), the lowest thresholds, and the ports given (the platform's by default). With
    /// <paramref name="commandOnF12"/>, each F12 is swallowed and stands for the "convert selection" command.
    /// </summary>
    private Engine Run(
        FakePlatform platform,
        IKeyboardSource? keyboard = null,
        ITextInjector? injector = null,
        ITextVerifier? verifier = null,
        ISelectionReader? selection = null,
        bool commandOnF12 = false,
        IReadOnlySet<string>? enabled = null)
    {
        var commanding = new CommandOnF12(keyboard ?? platform.Keyboard);
        var engine = new Engine(
            commandOnF12 ? commanding : keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            injector ?? platform.Injector,
            verifier ?? platform.Verifier,
            selection ?? platform.Selection,
            platform.Clipboard,
            Golden,
            _userData,
            enabled ?? TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time);
        commanding.Engine = engine;
        EngineThread.RunUntilStopped(engine);
        return engine;
    }

    /// <summary>Passes every plan to the platform's injector, recording it with its closing.</summary>
    private sealed class SpyInjector(ITextInjector inner) : ITextInjector
    {
        internal List<ReplacementPlan> Plans { get; } = [];

        internal List<GateEpoch?> Gates { get; } = [];

        public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Plans.Add(plan);
            Gates.Add(heldGate);
            return inner.ApplyAsync(plan, heldGate);
        }
    }

    /// <summary>Counts the reads of the selection.</summary>
    private sealed class CountingSelectionReader(ISelectionReader inner) : ISelectionReader
    {
        internal int Calls { get; private set; }

        public Task<string?> GetSelectionAsync(TimeSpan timeout)
        {
            Calls++;
            return inner.GetSelectionAsync(timeout);
        }
    }

    /// <summary>Counts the verifications.</summary>
    private sealed class CountingVerifier(ITextVerifier inner) : ITextVerifier
    {
        internal int Calls { get; private set; }

        public Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout)
        {
            Calls++;
            return inner.TextBeforeCaretEndsWithAsync(expected, timeout);
        }

        public Task<VerifyResult> WordBeforeCaretIsAsync(string expected, TimeSpan timeout)
        {
            Calls++;
            return inner.WordBeforeCaretIsAsync(expected, timeout);
        }

        public Task<TextPlace> PlaceBeforeCaretAsync(string expected, TimeSpan timeout)
        {
            Calls++;
            return inner.PlaceBeforeCaretAsync(expected, timeout);
        }
    }

    /// <summary>Swallows F12 and gives the engine the "convert selection" command in its place, as the platform will (ticket 074).</summary>
    private sealed class CommandOnF12(IKeyboardSource inner) : IKeyboardSource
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
                if (inputEvent is KeystrokeEvent { Keystroke.Kind: KeyKind.Function } command)
                {
                    if (command.Keystroke.Direction == KeyDirection.Down)
                    {
                        Engine!.ConvertSelection();
                    }

                    continue;
                }

                yield return inputEvent;
            }
        }
    }

    /// <summary>The range of the surface's last word, without the spaces after it.</summary>
    private static (int Start, int Length) LastWord(string text)
    {
        string trimmed = text.TrimEnd(' ');
        int start = trimmed.LastIndexOf(' ') + 1;
        return (start, trimmed.Length - start);
    }

    /// <summary>
    /// Selects a range of the surface's text, given by its text, as the first Right Ctrl goes down: a selection the
    /// application makes, with no key or click the engine sees as a reset trigger.
    /// </summary>
    private sealed class SelectOnFirstRightCtrl(IKeyboardSource inner, FakeTextSurface surface, Func<string, (int Start, int Length)> range) : IKeyboardSource
    {
        public IAsyncEnumerable<InputEvent> Events => Play();

        public void SetArming(GateArming arming) => inner.SetArming(arming);

        public void OpenGate(GateRelease release) => inner.OpenGate(release);

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);

        private async IAsyncEnumerable<InputEvent> Play()
        {
            bool selected = false;
            await foreach (InputEvent inputEvent in inner.Events)
            {
                if (!selected && inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.RightCtrl, Direction: KeyDirection.Down } })
                {
                    selected = true;
                    (int start, int length) = range(surface.Text);
                    surface.Select(start, length);
                }

                yield return inputEvent;
            }
        }
    }
}
