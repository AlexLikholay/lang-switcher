using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The undo window of ticket 027 on the fake platform (ARCHITECTURE §5.6, ADR-0025): after an automatic correction whose
/// boundary was Space, a Backspace as the next non-modifier key within 3 s restores the as-typed text and its Space and
/// the previous layout. Where the user turned the rule of undos on (ADR-0043), it records an exception (source <c>undo</c>)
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
    public void GhbdtnSpaceCorrected_ThenBackspaceWithin3s_RestoresGhbdtnSpace_TheLayout_AndRecordsAnException()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(1000).Press(KeyKind.Backspace), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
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
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        injector.Inner = platform.Injector;

        Run(platform, injector: injector);

        Assert.Equal(
            [
                new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn"),
                new ReplacementPlan(7, "ghbdtn", BoundaryKind.Space, Layouts.Us.Id, "привет "),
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
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace).Type("ghbdtn Ghbdtn ghbdsn ", Layouts.Us),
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
            new KeystrokeScript().Type("nfr ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])));

        Assert.Equal("nfr ", platform.Surface.Text);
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
            new KeystrokeScript().Type("lzre. ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("nfr ", Layouts.Us).Press(KeyKind.Backspace),
            Layouts.Us,
            Layouts.Us,
            Layouts.Russian,
            Layouts.Ukrainian);

        Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так", "дякую"]), ("en", ["hello"])));

        Assert.Equal("дякую nfr ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal([("en", "ru"), ("en", "uk")], _userData.Exceptions.Select(exception => (exception.From, exception.To)).Order());
    }

    [Theory]
    [InlineData(2999, true)]
    [InlineData(3000, false)]
    public void ABackspace_UndoesOnlyWithin3s(int waitMs, bool undone)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(waitMs).Press(KeyKind.Backspace), Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal(undone ? "ghbdtn " : "привет", platform.Surface.Text);
        Assert.Equal(undone ? Layouts.Us.Id : Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(undone ? 1 : 0, _userData.Exceptions.Count);

        // The window opened with the correction and closed with the Backspace or the timeout, whichever came first; the
        // engine disarmed the gate when it stopped.
        Assert.Equal([new GateArming(true, false), new GateArming(true, true), new GateArming(true, false), default], keyboard.Armings);
    }

    [Fact]
    public void ModifierOnlyPressesBeforeTheBackspace_StillUndo()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.LeftShift).Press(KeyKind.RightCtrl).Press(KeyKind.Backspace), Layouts.Us);

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
    }

    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>, string> WhatClosesTheWindow => new()
    {
        { "a letter", script => script.Type("а", Layouts.Russian), "привет " },
        { "a Space", script => script.Press(KeyKind.Space), "привет " },
        { "a navigation key", script => script.Press(KeyKind.Navigation), "привет" },
        { "Ctrl+Backspace", script => script.Press(KeyKind.Backspace, ModifierState.Ctrl), "привет" },
        { "a click", script => script.Click(), "привет" },
        { "foreign input", script => script.ForeignInput(), "привет" },
        { "the user's layout switch", script => script.SwitchLayout(Layouts.Us.Id), "привет" },
        { "another focus", script => script.Focus(FocusSnapshots.OtherTextField), "привет" },
    };

    [Theory]
    [MemberData(nameof(WhatClosesTheWindow))]
    public void AKeyOrAResetTriggerBeforeTheBackspace_ClosesTheWindow_SoTheBackspaceIsOrdinary(
        string what, Func<KeystrokeScript, KeystrokeScript> before, string expected)
    {
        // The Backspace deletes a letter or a Space typed before it; after the rest, which type nothing on the fake surface
        // (it keeps one text, whatever has the focus), it deletes the correction's Space.
        // The engine closes the window itself, not only the gate: it publishes that undo is no longer pending.
        _ = what;
        FakePlatform platform = OnTextField(before(new KeystrokeScript().Type("ghbdtn ", Layouts.Us)).Press(KeyKind.Backspace), Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal([new GateArming(true, false), new GateArming(true, true), new GateArming(true, false), default], keyboard.Armings);
    }

    [Theory]
    [InlineData("ghbdtn\n", "привет")]
    [InlineData("ghbdtn\t", "привет")]
    public void ACorrectionWithAnEnterOrTabBoundary_OpensNoUndoWindow(string typed, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(typed, Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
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
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("hello ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal("hello", platform.Surface.Text);
        Assert.DoesNotContain(keyboard.Armings, arming => arming.IsUndoPending);
    }

    [Fact]
    public void TheUndo_IsJournalledAsAnUndo()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);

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
                    BoundaryKind.Space,
                    undo.UndoExceptions,
                    IsUndo: true),
                undo));
        Assert.Empty(engine.Journal.Entries[1].UndoExceptions);
    }

    [Fact]
    public void ABackspaceAfterTheUndo_IsOrdinary_TheUndoOpensNoWindow()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.Backspace), Layouts.Us);

        Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
    }

    [Fact]
    public void ByDefault_AnUndoRecordsNoException_AndTheSameWordConvertsAgain()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us), Layouts.Us);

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
            _ = script.Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace);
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
                .Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace)
                .Type("rfr ", Layouts.Us).Press(KeyKind.Backspace)
                .Type("Ghbdtn ", Layouts.Us).Press(KeyKind.Backspace),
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
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace).Type("ghbdsn ", Layouts.Us),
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
            new KeystrokeScript().Type("hello ghbdtn ", Layouts.Us).Press(KeyKind.Backspace).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Click(), Layouts.Us);

        Engine engine = Run(platform, new TestLexicons(("ru", ["привет"]), ("en", ["hello"])).WithClass("ru", "привет", 20));

        Assert.Equal("hello привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(["en", "ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void TheUndoOfATextOfTwoLanguages_LeavesTheContextHistoryAsItWas()
    {
        // так names no target language, so its correction recorded no label: the undo has none to remove.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("hello nfr ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Engine engine = Run(platform, new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])).WithClass("ru", "так", 20).WithClass("uk", "так", 20));

        Assert.Equal("hello nfr ", platform.Surface.Text);
        Assert.Equal(["en"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void WhenTheApplicationChangedTheCorrectedText_TheUndoMismatches_AndTheBackspaceIsOrdinary()
    {
        // The application capitalises привет once the Space after it comes; the undo expects привет and its Space.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        platform.Surface.AutoCorrect = text => text.EndsWith("привет ", StringComparison.Ordinal) ? text[..^7] + "Привет " : text;

        Engine engine = Run(platform);

        Assert.Equal("Привет", platform.Surface.Text);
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
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { AfterFirst = () => platform.Verifier.CanReadText = false };

        Run(platform, injector: injector);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
    }

    [Fact]
    public void WhereTheFocusCannotReadItsText_TheUndoGoesOn_WithoutAskingTheVerifier()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us, focus: FocusSnapshots.UnreadableTextField);

        Run(platform);

        Assert.Equal(" ghbdtn ", platform.Surface.Text);
        Assert.Single(_userData.Exceptions);
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void AnUndoThePlatformRefuses_ReleasesTheBackspace_AndRecordsNothing()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { AfterFirst = () => platform.Injector.RefusesPlans = true };

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.NotInserted));
        Assert.Empty(_userData.Exceptions);
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void WhenTheWatchdogOpenedTheUndosClosingFirst_NothingIsInjected_GateTimeout()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { BeforeSecond = () => platform.Time.Advance(_watchdog) };

        Run(platform, injector: injector);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.GateTimeout));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void WhenTheLayoutCannotBeRestored_TheTextIsStillRestored_AndTheSwitchIsCounted()
    {
        // The switch to Russian is confirmed; then the target stops taking switches, so the undo's switch back is not.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);
        var injector = new SpyInjector(platform.Injector) { BeforeSecond = () => platform.Layouts.RefusesSwitches = true };

        Engine engine = Run(platform, injector: injector);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.SwitchUnconfirmed));
        Assert.Single(_userData.Exceptions);
        Assert.False(engine.Journal.Entries[1].LayoutSwitched);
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
        int? undosBeforeException = 1)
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
            new EngineSettings { UndosBeforeException = undosBeforeException });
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

            return result;
        }
    }
}
