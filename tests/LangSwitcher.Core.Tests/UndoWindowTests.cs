using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The undo window of ticket 027 on the fake platform (ARCHITECTURE §5.6, ADR-0025): after an automatic correction whose
/// boundary was Space, the next two non-modifier keys within 3 s, both Backspace, delete its Space and then restore the
/// as-typed text and the previous layout (ADR-0050). Where the user turned the rule of undos on (ADR-0043), it records an exception (source <c>undo</c>)
/// for every language of the text's layouts (decision of 2026-12-04); these tests turn it on from the first undo, and
/// those of the default say so. The engine publishes undo pending itself; no test arms the gate. The engine decides with the golden
/// lexicon {ru: привет, как, en: hello} and the lowest thresholds unless a test says otherwise, on the fake platform's
/// clock, with user data the test can read.
/// </summary>
public sealed class UndoWindowTests
{
    private static readonly TimeSpan _watchdog = TimeSpan.FromMilliseconds(150);

    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    [Fact]
    public void GhbdtnSpaceCorrected_ThenTwoBackspacesWithin3s_RestoreGhbdtn_TheLayout_AndRecordAnException()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(1000).Undo(), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        (Keystroke[] keys, string from, string to, ExceptionSource source) = Assert.Single(_userData.Exceptions);
        Assert.Equal(KeysOf("ghbdtn"), WithoutTime(keys));
        Assert.Equal(("en", "ru", ExceptionSource.Undo), (from, to, source));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void TheUndo_IsVerified_AndInjectedUnderItsOwnClosing_InThePlaceOfTheBackspace()
    {
        var injector = new SpyInjector(platform: null);
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        injector.Inner = platform.Injector;

        Run(platform, injector: injector);

        Assert.Equal(
            [
                new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn"),
                new ReplacementPlan(6, "ghbdtn", BoundaryKind.None, Layouts.Us.Id, "привет"),
            ],
            injector.Plans);
        Assert.Equal([new GateEpoch(1), new GateEpoch(2)], injector.Gates);
        Assert.Equal(2, _diagnostics.DurationsOf(EngineMetric.Verification).Count());
        Assert.Equal(2, _diagnostics.DurationsOf(EngineMetric.LayoutSwitch).Count());
    }

    [Fact]
    public void AfterTheUndo_GhbdtnAndGhbdtnCapitalised_AreNotConverted_ButEnToUkIs()
    {
        // Without the exception ghbdtn would convert as it did the first time, and Ghbdtn to Привет. ghbdsn types привіт
        // under Ukrainian; under Russian it types привыт, which is no word.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(" ghbdtn Ghbdtn ghbdsn ", Layouts.Us),
            Layouts.Us,
            Layouts.Us,
            Layouts.Russian,
            Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["привет", "Привет"]), ("uk", ["привіт"]), ("en", ["hello"])).WithClass("uk", "привіт", 3));

        Assert.Equal("ghbdtn ghbdtn Ghbdtn привіт ", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
        Assert.Equal([("en", "ru")], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    [Fact]
    public void ATextOfTwoLanguages_IsForbiddenInBothDirections()
    {
        // так is a word of Russian and of Ukrainian: the text's layouts are of both, and the layout is not switched.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("nfr ", Layouts.Us).Undo(), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])));

        Assert.Equal("nfr", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(
            [("en", "ru", ExceptionSource.Undo), ("en", "uk", ExceptionSource.Undo)],
            _userData.Exceptions.Select(exception => (exception.From, exception.To, exception.Source)).Order());
        Assert.All(_userData.Exceptions, exception => Assert.Equal(KeysOf("nfr"), WithoutTime(exception.Keys)));
    }

    [Fact]
    public void ATextOfTwoLanguages_IsForbiddenInBothDirections_EvenWhereTheContextPickedOne()
    {
        // дякую (uk) first, so that the context history's uk label picks Ukrainian for так; the user then switches back to
        // US. The correction switches to Ukrainian, and the undo forbids both directions all the same.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("lzre. ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("nfr ", Layouts.Us).Undo(),
            Layouts.Us,
            Layouts.Us,
            Layouts.Russian,
            Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так", "дякую"]), ("en", ["hello"])));

        Assert.Equal("дякую nfr", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal([("en", "ru"), ("en", "uk")], _userData.Exceptions.Select(exception => (exception.From, exception.To)).Order());
    }

    [Theory]
    [InlineData(1, 999, true)]
    [InlineData(1, 1000, false)]
    [InlineData(5, 4999, true)]
    [InlineData(5, 5000, false)]
    [InlineData(10, 9999, true)]
    [InlineData(10, 10000, false)]
    public void TheWindow_LastsTheLengthOfTheSettings_FromTheCorrection(int seconds, int waitMs, bool undone)
    {
        // ADR-0053: the length holds for both Backspaces together, the first of them half-way.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(waitMs / 2).Press(KeyKind.Backspace).Wait(waitMs - (waitMs / 2)).Press(KeyKind.Backspace),
            Layouts.Us);

        Run(platform, undoWindow: TimeSpan.FromSeconds(seconds));

        Assert.Equal(undone ? "ghbdtn" : "приве", platform.Surface.Text);
        Assert.Equal(undone ? Layouts.Us.Id : Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(10_001)]
    public void ALengthOutOfRange_IsRefused(int milliseconds)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript(), Layouts.Us);

        _ = Assert.Throws<ArgumentException>(() => Run(platform, undoWindow: TimeSpan.FromMilliseconds(milliseconds)));
        Assert.Equal(TimeSpan.FromSeconds(3), EngineSettings.Default.UndoWindow);
    }

    [Theory]
    [InlineData(2999, 0, true)]
    [InlineData(0, 2999, true)]
    [InlineData(1500, 1499, true)]
    [InlineData(1500, 1500, false)]
    [InlineData(0, 3000, false)]
    [InlineData(3000, 0, false)]
    public void TheSecondBackspace_UndoesOnlyWithin3sOfTheCorrection(int beforeMs, int betweenMs, bool undone)
    {
        // ADR-0050: the first Backspace does not start the time again.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(beforeMs).Press(KeyKind.Backspace).Wait(betweenMs).Press(KeyKind.Backspace), Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal(undone ? "ghbdtn" : "приве", platform.Surface.Text);
        Assert.Equal(undone ? Layouts.Us.Id : Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(undone ? 1 : 0, _userData.Exceptions.Count);

        // Undo is pending from the first Backspace to the second or the timeout, whichever comes first, and never where the
        // window ran out before the first; the engine disarmed the gate when it stopped.
        Assert.Equal(
            beforeMs < 3000
                ? [new GateArming(true, false), new GateArming(true, true), new GateArming(true, false), default]
                : [new GateArming(true, false), default],
            keyboard.Armings);
    }

    [Fact]
    public void TheFirstBackspace_OnlyDeletesTheSpace_AsAKeyTheGateNeverHeld()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        var injector = new SpyInjector(platform.Injector);

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Single(injector.Plans);
        Assert.Single(engine.Journal.Entries);
        Assert.Empty(_userData.Exceptions);
    }

    [Theory]
    [InlineData(1, "приве")]
    [InlineData(3, "при")]
    public void ABackspaceHeldDown_OnlyDeletes_AndClosesTheWindow(int repeats, string expected)
    {
        // ADR-0050: Windows' auto-repeat is no second press; the Backspace pressed after it is ordinary too.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).HoldBackspace(repeats).Type("ы", Layouts.Russian).Press(KeyKind.Backspace), Layouts.Us);
        FakePlatform pressedAgain = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).HoldBackspace(repeats).Press(KeyKind.Backspace), Layouts.Us);
        var keyboard = new RecordingKeyboard(pressedAgain.Keyboard);

        Run(platform);
        Run(pressedAgain, keyboard: keyboard);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(expected[..^1], pressedAgain.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.DoesNotContain(keyboard.Armings, arming => arming.IsUndoPending);
    }

    [Fact]
    public void ModifierOnlyPressesBeforeEitherBackspace_StillUndo()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us)
                .Press(KeyKind.LeftShift).Press(KeyKind.RightCtrl).Press(KeyKind.Backspace)
                .Press(KeyKind.LeftShift).Press(KeyKind.RightCtrl).Press(KeyKind.Backspace),
            Layouts.Us);

        Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
    }

    /// <summary>What closes the window, the text after it and two Backspaces, and the text where it comes between the two.</summary>
    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>, string, string> WhatClosesTheWindow => new()
    {
        { "a letter", script => script.Type("а", Layouts.Russian), "привет", "привет" },
        { "a full stop", script => script.Type(".", Layouts.Russian), "привет", "привет" },
        { "a Space", script => script.Press(KeyKind.Space), "привет", "привет" },
        { "a navigation key", script => script.Press(KeyKind.Navigation), "приве", "приве" },
        { "Ctrl+Backspace", script => script.Press(KeyKind.Backspace, ModifierState.Ctrl), "приве", "приве" },
        { "a click", script => script.Click(), "приве", "приве" },
        { "foreign input", script => script.ForeignInput(), "приве", "приве" },
        { "the user's layout switch", script => script.SwitchLayout(Layouts.Us.Id), "приве", "приве" },
        { "another focus", script => script.Focus(FocusSnapshots.OtherTextField), "приве", "приве" },
    };

    [Theory]
    [MemberData(nameof(WhatClosesTheWindow))]
    public void AKeyOrAResetTrigger_ClosesTheWindow_SoTheBackspacesAreOrdinary(
        string what, Func<KeystrokeScript, KeystrokeScript> closing, string before, string between)
    {
        // The Backspaces delete a letter or a Space typed before them; after the rest, which type nothing on the fake surface
        // (it keeps one text, whatever has the focus), they delete the correction's Space and a letter.
        _ = what;
        FakePlatform first = OnTextField(closing(new KeystrokeScript().Type("ghbdtn ", Layouts.Us)).Undo(), Layouts.Us);
        FakePlatform second = OnTextField(
            closing(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace)).Press(KeyKind.Backspace), Layouts.Us);
        var untouched = new RecordingKeyboard(first.Keyboard);
        var pending = new RecordingKeyboard(second.Keyboard);

        Run(first, keyboard: untouched);
        Run(second, keyboard: pending);

        Assert.Equal((before, between), (first.Surface.Text, second.Surface.Text));
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));

        // The engine closes the window itself, not only the gate: closed before the first Backspace, undo is never pending;
        // after it, the engine publishes that it no longer is.
        Assert.Equal([new GateArming(true, false), default], untouched.Armings);
        Assert.Equal([new GateArming(true, false), new GateArming(true, true), new GateArming(true, false), default], pending.Armings);
    }

    [Theory]
    [InlineData("ghbdtn\n", "приве")]
    [InlineData("ghbdtn\t", "приве")]
    public void ACorrectionWithAnEnterOrTabBoundary_OpensNoUndoWindow(string typed, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(typed, Layouts.Us).Undo(), Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Empty(_userData.Exceptions);
        Assert.DoesNotContain(keyboard.Armings, arming => arming.IsUndoPending);
    }

    [Fact]
    public void NoActionAtASpace_OpensNoUndoWindow()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("hello ", Layouts.Us).Undo(), Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal("hell", platform.Surface.Text);
        Assert.DoesNotContain(keyboard.Armings, arming => arming.IsUndoPending);
    }

    [Fact]
    public void TheUndo_IsJournalledAsAnUndo()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Collection(
            engine.Journal.Entries,
            correction =>
            {
                Assert.False(correction.IsUndo);
                Assert.Equal(("ghbdtn", "привет", "en", "ru"), (correction.AsTyped, correction.Text, correction.SourceLanguage, correction.TargetLanguage));
                UndoException exception = Assert.Single(correction.UndoExceptions);
                Assert.Equal(KeysOf("ghbdtn"), WithoutTime(exception.CoreKeys));
                Assert.Equal(("en", "ru"), (exception.FromLanguage, exception.ToLanguage));
            },
            undo => Assert.Equal(
                new CorrectionJournalEntry(
                    undo.At,
                    FocusSnapshots.TextField.Id,
                    Layouts.Russian.Id,
                    "ru",
                    "en",
                    Layouts.Us.Id,
                    LayoutSwitched: true,
                    "привет",
                    "ghbdtn",
                    BoundaryKind.None,
                    undo.UndoExceptions,
                    IsUndo: true),
                undo));
        Assert.Empty(engine.Journal.Entries[1].UndoExceptions);
    }

    [Fact]
    public void ABackspaceAfterTheUndo_IsOrdinary_TheUndoOpensNoWindow()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Press(KeyKind.Backspace),
            Layouts.Us);

        Run(platform);

        Assert.Equal("ghbdt", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
    }

    [Fact]
    public void ByDefault_AnUndoRecordsNoException_AndTheSameWordConvertsAgain()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(" ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, undosBeforeException: null);

        Assert.Equal("ghbdtn привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Empty(_userData.Exceptions);
        Assert.Null(EngineSettings.Default.UndosBeforeException);
    }

    [Theory]
    [InlineData(2, "ghbdtn ghbdtn привет ", 0)]
    [InlineData(3, "ghbdtn ghbdtn ghbdtn ghbdtn ", 1)]
    public void TheThirdUndoOfACorrection_RecordsItsException_WhereTheRuleAsksForThree(int undos, string expected, int exceptions)
    {
        // Another word's undo between them counts for that word alone, and Shift does not tell words apart (ADR-0025).
        var script = new KeystrokeScript();
        for (int i = 0; i < undos; i++)
        {
            _ = script.Type("ghbdtn ", Layouts.Us).Undo().Type(" ", Layouts.Us);
        }

        FakePlatform platform = OnTextField(script.Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, undosBeforeException: 3);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(exceptions, _userData.Exceptions.Count);
    }

    [Fact]
    public void UndosOfOtherWords_AreCountedApart()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript()
                .Type("ghbdtn ", Layouts.Us).Undo()
                .Type(" rfr ", Layouts.Us).Undo()
                .Type(" Ghbdtn ", Layouts.Us).Undo(),
            Layouts.Us);

        Run(platform, new TestLexicons(("ru", ["привет", "Привет", "как"]), ("en", ["hello"])), undosBeforeException: 2);

        Assert.Equal(KeysOf("Ghbdtn"), WithoutTime(Assert.Single(_userData.Exceptions).Keys));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ARuleOfNoUndos_IsRefused(int undos)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript(), Layouts.Us);

        _ = Assert.Throws<ArgumentException>(() => Run(platform, undosBeforeException: undos));
    }

    [Fact]
    public void TheUndo_RemovesTheCorrectionsLabelFromTheContextHistory()
    {
        // ADR-0043: the same keys are decided as they were the first time. привыт (ru) and привіт (uk) tie for ghbdsn; with
        // the correction's ru label left, the tie-break would pick привыт.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(" ghbdsn ", Layouts.Us),
            Layouts.Us,
            Layouts.Us,
            Layouts.Russian,
            Layouts.Ukrainian);

        Engine engine = Run(
            platform,
            new TestLexicons(("en", ["hello"]), ("ru", ["привет", "привыт"]), ("uk", ["привіт"])),
            TestThresholds.Uniform(new ThresholdSet(double.Epsilon, 4)));

        Assert.Equal("ghbdtn ghbdsn ", platform.Surface.Text);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void AManualConversionAfterTheUndo_RecordsALabelOfItsOwn()
    {
        // The undone token has no label any more: the conversion's is added, and hello's stays.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("hello ghbdtn ", Layouts.Us).Undo().Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Click(), Layouts.Us);

        Engine engine = Run(platform, new TestLexicons(("ru", ["привет"]), ("en", ["hello"])).WithClass("ru", "привет", 20));

        Assert.Equal("hello привет", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(["en", "ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void TheUndoOfATextOfTwoLanguages_LeavesTheContextHistoryAsItWas()
    {
        // так names no target language, so its correction recorded no label: the undo has none to remove.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("hello nfr ", Layouts.Us).Undo(), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Engine engine = Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])).WithClass("ru", "так", 20).WithClass("uk", "так", 20));

        Assert.Equal("hello nfr", platform.Surface.Text);
        Assert.Equal(["en"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    /// <summary>ADR-0071: Word makes the first letter of a sentence a capital once the Space comes.</summary>
    [Fact]
    public void WhereTheApplicationCapitalisedTheCorrectedText_TheUndoRestoresTheTextAsTyped_AndTheLayout()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        platform.Surface.AutoCorrect = text => text.EndsWith("привет ", StringComparison.Ordinal) ? text[..^7] + "Привет " : text;

        Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    /// <summary>ADR-0071: an application may type another apostrophe for the correction's.</summary>
    [Theory]
    [InlineData('\u2019')]
    [InlineData('\u02BC')]
    [InlineData('\u2018')]
    public void WhereTheApplicationChangedTheApostrophe_TheUndoRestoresTheTextAsTyped(char apostrophe)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("вщтэе ", Layouts.Russian).Undo(), Layouts.Russian);
        platform.Surface.AutoCorrect = text => text.Replace('\'', apostrophe);

        Run(platform, new TestLexicons(("ru", ["привет"]), ("en", ["don't"])));

        Assert.Equal("вщтэе", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Theory]
    [InlineData("превет ")]
    [InlineData("привеТ ")]
    [InlineData("ПРИВЕТ ")]
    [InlineData("привет, ")]
    [InlineData("ривет ")]
    public void WhenTheApplicationChangedTheCorrectedText_TheUndoMismatches_AndTheBackspaceIsOrdinary(string changed)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        platform.Surface.AutoCorrect = text => text == "привет " ? changed : text;

        Engine engine = Run(platform);

        Assert.Equal(changed[..^2], platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
        Assert.Empty(_userData.Exceptions);
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void WhereVerificationCannotTell_TheUndoGoesOn()
    {
        // The focus says its text can be read, so the verified set decided the correction; the undo is asked once text
        // access is gone.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { AfterFirst = () => platform.Verifier.CanReadText = false };

        Run(platform, injector: injector);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
    }

    [Fact]
    public void WhereTheFocusCannotReadItsText_TheUndoGoesOn_WithoutAskingTheVerifier()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Undo(), Layouts.Us, focus: FocusSnapshots.UnreadableTextField);

        Run(platform);

        Assert.Equal(" ghbdtn", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void AnUndoThePlatformRefuses_ReleasesTheBackspace_AndRecordsNothing()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { AfterFirst = () => platform.Injector.RefusesPlans = true };

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("приве", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.NotInserted));
        Assert.Empty(_userData.Exceptions);
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void WhenTheWatchdogOpenedTheUndosClosingFirst_NothingIsInjected_GateTimeout()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { BeforeSecond = () => platform.Time.Advance(_watchdog) };

        Run(platform, injector: injector);

        Assert.Equal("приве", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.GateTimeout));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void WhenTheLayoutCannotBeRestored_TheTextIsStillRestored_AndTheSwitchIsCounted()
    {
        // The switch to Russian is confirmed; then the target stops taking switches, so the undo's switch back is not.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { BeforeSecond = () => platform.Layouts.RefusesSwitches = true };

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.SwitchUnconfirmed));
        Assert.Single(_userData.Exceptions);
        Assert.False(engine.Journal.Entries[1].LayoutSwitched);
    }

    // The undone token (ADR-0050): the current token again, which stays as typed unless the setting corrects it again.

    private static TestLexicons WithPrivetik => new(("ru", ["привет", "приветик"]), ("en", ["hello"]));

    [Theory]
    [InlineData(false, " ", "ghbdtn ")]
    [InlineData(false, "br ", "ghbdtnbr ")]
    [InlineData(true, " ", "привет ")]
    [InlineData(true, "br ", "приветик ")]
    [InlineData(true, "z ", "ghbdtnz ")]
    public void TheUndoneToken_IsCorrectedAgain_OnlyWhereTheSettingSaysSo(bool corrects, string typedNext, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(typedNext, Layouts.Us), Layouts.Us);

        Run(platform, WithPrivetik, undosBeforeException: null, correctsUndoneTokens: corrects);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.False(EngineSettings.Default.CorrectsUndoneTokens);
    }

    [Fact]
    public void ABoundaryHeldForTheUndoneToken_IsNoAction_Undone()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type("br ", Layouts.Us), Layouts.Us);

        Run(platform, WithPrivetik);

        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Undone));
    }

    [Fact]
    public void WithTheSetting_AWordGoesBackAndForth()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(" ", Layouts.Us).Undo().Type(" ", Layouts.Us).Undo(), Layouts.Us);

        Run(platform, undosBeforeException: null, correctsUndoneTokens: true);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(3, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(3, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void WithTheSetting_TheRuleOfUndosStillEndsIt()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Type(" ", Layouts.Us).Undo().Type(" ", Layouts.Us), Layouts.Us);

        Run(platform, undosBeforeException: 2, correctsUndoneTokens: true);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
    }

    [Fact]
    public void WithTheSetting_AnUndonePairIsAPairAgain()
    {
        // The token before the undone one is the previous token again, as before the Space.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ,ele ", Layouts.Us).Undo().Type(" ", Layouts.Us), Layouts.Us);

        Run(platform, new TestLexicons(("ru", ["не", "буду"]), ("en", ["hello"])), undosBeforeException: null, correctsUndoneTokens: true, pairs: true);

        Assert.Equal("не буду ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void TheUndoneToken_DeletedWholeAndTypedAnew_IsCorrected()
    {
        KeystrokeScript script = new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo();
        for (int i = 0; i < "ghbdtn".Length; i++)
        {
            _ = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = OnTextField(script.Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, undosBeforeException: null);

        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void AfterTheUndoneToken_TheWordBeforeIsKnown_SoDeletingBothLeavesNoDoubt()
    {
        // The field cannot be read: only the count of the Backspaces proves where the last ghbdtn stands (ADR-0043).
        KeystrokeScript script = new KeystrokeScript().Type(" hello ghbdtn ", Layouts.Us).Undo();
        for (int i = 0; i < "hello ghbdtn".Length; i++)
        {
            _ = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = OnTextField(script.Type("ghbdtn ", Layouts.Us), Layouts.Us, FocusSnapshots.UnreadableTextField);

        Run(platform, Golden.WithClass("ru", "привет", 20), undosBeforeException: null);

        Assert.Equal(" привет ", platform.Surface.Text);
    }

    [Fact]
    public void WhenTheLayoutCannotBeRestored_TheUndoneTokenIsForgotten()
    {
        // Its keys would type привет under the layout that stayed, while ghbdtn is on screen: no manual conversion of it.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Undo().Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl),
            Layouts.Us,
            FocusSnapshots.UnreadableTextField);
        var injector = new SpyInjector(platform.Injector) { BeforeSecond = () => platform.Layouts.RefusesSwitches = true };

        Run(platform, injector: injector);

        Assert.Equal(" ghbdtn", platform.Surface.Text);
        Assert.Equal(2, injector.Plans.Count);
    }

    [Theory]
    [InlineData(false, "yt буду ")]
    [InlineData(true, "не буду ")]
    public void AnUndoneShortWord_IsNoPartOfAPair_UnlessTheSettingCorrectsItAgain(bool corrects, string expected)
    {
        // yt is a listed short word, corrected on its own (ADR-0049) and undone; then its Space and a word that pairs with it.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("yt ", Layouts.Us).Undo().Type(" ,ele ", Layouts.Us), Layouts.Us);

        Run(
            platform,
            new TestLexicons(("ru", ["не", "буду"]), ("en", ["hello"])).WithShortWord("ru", "не", "en"),
            TestThresholds.LowestWithShortWords,
            undosBeforeException: null,
            correctsUndoneTokens: corrects,
            pairs: true);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AnUndoInsertedInPart_LeavesTheTextUnknown_SoNoCountOfBackspacesProvesTheNextWord()
    {
        // What stands before the caret is unknown, and the field cannot be read: the six Backspaces that would delete привет
        // prove nothing (ADR-0043).
        KeystrokeScript script = new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Undo();
        for (int i = 0; i < "привет".Length; i++)
        {
            _ = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = OnTextField(
            script.SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us), Layouts.Us, FocusSnapshots.UnreadableTextField);
        var injector = new SpyInjector(platform.Injector) { InsertsSecondInPart = true };

        Run(platform, injector: injector);

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Partial));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void AfterAResetTrigger_TheNextTokenIsNoUndoneOne()
    {
        // The undone word is selected with the mouse and deleted; the word typed in its place is read to stand alone.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo().Select(0, 6).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, undosBeforeException: null);

        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void TheUndosOpening_NamesTheKeysOfATokenThatMayBeCorrectedAgain()
    {
        var releases = new List<int>();
        foreach (bool corrects in new[] { false, true })
        {
            FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo(), Layouts.Us);
            var keyboard = new RecordingKeyboard(platform.Keyboard);
            Run(platform, keyboard: keyboard, undosBeforeException: null, correctsUndoneTokens: corrects);
            releases.AddRange(keyboard.Releases.Select(release => release.TokenKeys));
        }

        Assert.Equal([0, 0, 0, 6], releases);
    }

    /// <summary>The keys that type a text in the US layout, without their timestamps.</summary>
    private static Keystroke[] KeysOf(string text) => WithoutTime(Typing.Keys(Layouts.Us, text));

    private static Keystroke[] WithoutTime(Keystroke[] keys) => [.. keys.Select(key => key with { TimestampMs = 0 })];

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
    /// the test's user data, en, ru and uk enabled, the thresholds given (the lowest by default), and the keyboard and
    /// injector given (the platform's by default); it reports to the test's sink.
    /// </summary>
    private Engine Run(
        FakePlatform platform,
        TestLexicons? lexicons = null,
        Thresholds? thresholds = null,
        IKeyboardSource? keyboard = null,
        ITextInjector? injector = null,
        int? undosBeforeException = 1,
        bool correctsUndoneTokens = false,
        bool pairs = false,
        TimeSpan? undoWindow = null)
    {
        var engine = new Engine(
            keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            injector ?? platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Golden,
            _userData,
            TestLanguages.Enabled,
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            new EngineSettings
            {
                UndosBeforeException = undosBeforeException,
                CorrectsUndoneTokens = correctsUndoneTokens,
                RetroactivePairCorrection = pairs,
                UndoWindow = undoWindow ?? EngineSettings.Default.UndoWindow,
            });
        EngineThread.RunUntilStopped(engine);
        return engine;
    }

    /// <summary>
    /// Passes every plan to the platform's injector, recording it with its closing; runs an action after the first plan
    /// (the correction) and before the second (the undo), so that a test can change the platform in between.
    /// </summary>
    private sealed class SpyInjector(ITextInjector? platform) : ITextInjector
    {
        internal ITextInjector? Inner { get; set; } = platform;

        internal Action? AfterFirst { get; init; }

        internal Action? BeforeSecond { get; init; }

        /// <summary>Whether only part of the second plan reaches the target.</summary>
        internal bool InsertsSecondInPart { get; init; }

        internal List<ReplacementPlan> Plans { get; } = [];

        internal List<GateEpoch?> Gates { get; } = [];

        public async Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Plans.Add(plan);
            Gates.Add(heldGate);
            if (Plans.Count == 2)
            {
                BeforeSecond?.Invoke();
            }

            InjectionResult result = await Inner!.ApplyAsync(plan, heldGate);
            if (Plans.Count == 1)
            {
                AfterFirst?.Invoke();
            }

            return Plans.Count == 2 && InsertsSecondInPart ? new InjectionResult(InjectionStatus.Partial, result.RequestedEvents, 1) : result;
        }
    }
}
