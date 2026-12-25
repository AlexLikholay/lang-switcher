using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The deletion window of ticket 109 on the fake platform (ARCHITECTURE §5.6, ADR-0051): where the user turned the option on,
/// the next Backspace after an undo deletes the whole undone text. The option is on in these tests unless one says otherwise;
/// the engine decides with the golden lexicon {ru: привет, как, en: hello} and the lowest thresholds, on fake time.
/// </summary>
public sealed class DeletionWindowTests
{
    private static readonly TimeSpan _watchdog = TimeSpan.FromMilliseconds(150);

    private static readonly EngineSettings _on = new() { DeletesUndoneText = true };

    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    /// <summary>The words of a pair, frequent enough to convert after the label of <c>hello</c>.</summary>
    private static TestLexicons Pair => new TestLexicons(("ru", ["не", "буду"]), ("en", ["hello"])).WithClass("ru", "не", 20).WithClass("ru", "буду", 20);

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    [Fact]
    public void TheThirdBackspace_DeletesTheUndoneText_AndKeepsTheLayoutTheUndoRestored()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        var injector = new SpyInjector(platform.Injector);

        Engine engine = Run(platform, injector: injector);

        Assert.Equal(string.Empty, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(new ReplacementPlan(6, string.Empty, BoundaryKind.None, targetLayout: null, "ghbdtn"), injector.Plans[2]);
        Assert.Equal(new GateEpoch(3), injector.Gates[2]);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
        Assert.Equal(2, engine.Journal.Entries.Count);
    }

    [Fact]
    public void ByDefault_TheThirdBackspaceDeletesALetter()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard, settings: EngineSettings.Default);

        Assert.Equal("ghbdt", platform.Surface.Text);
        Assert.Equal(1, keyboard.Armings.Count(arming => arming.IsUndoPending));
        Assert.False(EngineSettings.Default.DeletesUndoneText);
        Assert.Equal(TimeSpan.FromSeconds(3), EngineSettings.Default.DeletionWindow);
    }

    [Theory]
    [InlineData(3, 2999, true)]
    [InlineData(3, 3000, false)]
    [InlineData(1, 999, true)]
    [InlineData(1, 1000, false)]
    [InlineData(10, 9999, true)]
    [InlineData(10, 10000, false)]
    public void TheWindow_LastsItsOwnLength_FromTheUndo(int seconds, int waitMs, bool deleted)
    {
        // The undo came at the end of its own window, 2.9 s after the correction.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(2900).Undo().Wait(waitMs).Press(KeyKind.Backspace));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard, settings: _on with { DeletionWindow = TimeSpan.FromSeconds(seconds) });

        Assert.Equal(deleted ? string.Empty : "ghbdt", platform.Surface.Text);

        // Pending for the undo, then for the deletion until it or the timeout; the engine disarms the gate when it stops.
        Assert.Equal(
            [new(true, false), new(true, true), new(true, false), new(true, true), new(true, false), default],
            keyboard.Armings);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(10_001)]
    public void ALengthOutOfRange_IsRefused(int milliseconds)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript());

        _ = Assert.Throws<ArgumentException>(() => Run(platform, settings: _on with { DeletionWindow = TimeSpan.FromMilliseconds(milliseconds) }));
    }

    /// <summary>What closes the window between the undo and a Backspace, and the text after both.</summary>
    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>, string> WhatClosesTheWindow => new()
    {
        { "a letter", script => script.Type("a", Layouts.Us), "ghbdtn" },
        { "a Space", script => script.Press(KeyKind.Space), "ghbdtn" },
        { "a navigation key", script => script.Press(KeyKind.Navigation), "ghbdt" },
        { "Ctrl+Backspace", script => script.Press(KeyKind.Backspace, ModifierState.Ctrl), "ghbdt" },
        { "a click", script => script.Click(), "ghbdt" },
        { "foreign input", script => script.ForeignInput(), "ghbdt" },
        { "the user's layout switch", script => script.SwitchLayout(Layouts.Russian.Id), "ghbdt" },
        { "another focus", script => script.Focus(FocusSnapshots.OtherTextField), "ghbdt" },
        { "the timeout", script => script.Wait(3000), "ghbdt" },
    };

    [Theory]
    [MemberData(nameof(WhatClosesTheWindow))]
    public void AnyOtherKeyOrAResetTrigger_ClosesTheWindow(string what, Func<KeystrokeScript, KeystrokeScript> closing, string expected)
    {
        _ = what;
        FakePlatform platform = OnTextField(closing(Undone()).Press(KeyKind.Backspace));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, keyboard: keyboard);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));

        // The engine withdraws the pending deletion itself, not only the gate.
        Assert.Equal([new(true, false), new(true, true), new(true, false), new(true, true), new(true, false), default], keyboard.Armings);
    }

    [Fact]
    public void AManualConversion_ClosesTheWindow()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Press(KeyKind.Backspace));

        Run(platform);

        Assert.Equal("приве", platform.Surface.Text);
    }

    [Fact]
    public void ModifierOnlyPresses_DoNotCloseIt()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.LeftShift).Press(KeyKind.RightCtrl).Press(KeyKind.Backspace));

        Run(platform);

        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    [Theory]
    [InlineData(1, "ghbdt", "ghbd")]
    [InlineData(3, "ghb", "gh")]
    public void TheUndosBackspaceHeldDown_DeletesLetterByLetter_AndClosesTheWindow(int repeats, string held, string pressedAgain)
    {
        KeystrokeScript Held() => new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace).HoldBackspace(repeats);
        FakePlatform first = OnTextField(Held());
        FakePlatform second = OnTextField(Held().Press(KeyKind.Backspace));

        Run(first);
        Run(second);

        Assert.Equal((held, pressedAgain), (first.Surface.Text, second.Surface.Text));
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
    }

    [Fact]
    public void OneDeletionOnly_TheFourthBackspaceIsOrdinary()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("hello ghbdtn ", Layouts.Us).Undo().Press(KeyKind.Backspace).Press(KeyKind.Backspace));

        Run(platform, Golden.WithClass("ru", "привет", 20));

        Assert.Equal("hello", platform.Surface.Text);
    }

    // What the text is checked against.

    /// <summary>ADR-0071.</summary>
    [Fact]
    public void WhereTheApplicationCapitalisedTheUndoneText_ItIsDeleted()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        platform.Surface.AutoCorrect = text => text == "ghbdtn" && _diagnostics.CountOf(CorrectionOutcome.Applied) == 1 ? "Ghbdtn" : text;

        Run(platform);

        Assert.Equal(string.Empty, platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
    }

    [Fact]
    public void WhereTheTextBeforeTheCaretIsAnother_TheBackspaceIsOrdinary()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        platform.Surface.AutoCorrect = text => text == "ghbdtn" && _diagnostics.CountOf(CorrectionOutcome.Applied) == 1 ? "ghbdtN" : text;

        Run(platform);

        Assert.Equal("ghbdt", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
    }

    [Fact]
    public void AfterABackspaceReleasedAsOrdinary_TheTokenHasOneKeyLess()
    {
        // ghbdt is still the undone token: a manual conversion of it types its keys (no typo text, which would be привет).
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl));
        var injector = new SpyInjector(platform.Injector) { Before = { [3] = () => platform.Injector.RefusesPlans = true, [4] = () => platform.Injector.RefusesPlans = false } };

        Run(platform, injector: injector, settings: _on with { TypoMode = TypoMode.Off });

        Assert.Equal("приве", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.NotInserted));
    }

    [Fact]
    public void WhereVerificationCannotTell_TheDeletionGoesOn()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        var injector = new SpyInjector(platform.Injector) { Before = { [2] = () => platform.Verifier.CanReadText = false } };

        Run(platform, injector: injector);

        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    [Fact]
    public void WhereTheFieldCannotBeRead_TheDeletionGoesOn_AndTheWordTypedAnewConverts()
    {
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Undo().Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us),
            FocusSnapshots.UnreadableTextField);

        Run(platform);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    // Afterwards.

    [Fact]
    public void TheWordTypedAnew_IsDecidedAsTheFirstTime_AgainAndAgain()
    {
        KeystrokeScript script = Undone();
        for (int i = 0; i < 3; i++)
        {
            _ = script.Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us).Undo();
        }

        FakePlatform platform = OnTextField(script.Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(4, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
    }

    [Fact]
    public void TheDeletion_CountsForNoRule_AndRecordsNothing()
    {
        // Two undos would record the exception: the undo is the first, the deletion no second.
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));

        Engine engine = Run(platform, settings: _on with { UndosBeforeException = 2, ExceptionAfterDeletion = true });

        Assert.Empty(_userData.Exceptions);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
        Assert.Equal([false, true], engine.Journal.Entries.Select(entry => entry.IsUndo));
    }

    [Fact]
    public void TheDeletedWord_IsNoLastWord()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace).PressHotkey(Hotkey.AddLastWord));
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.AddLastWord, new KeyChord(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false)))]);

        Run(platform);

        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void TheTokenBefore_IsThePreviousOneAgain()
    {
        // The field cannot be read: only the count of the Backspaces over hello proves where the last ghbdtn stands (ADR-0043).
        KeystrokeScript script = new KeystrokeScript().Type(" hello ghbdtn ", Layouts.Us).Undo().Press(KeyKind.Backspace);
        for (int i = 0; i < "hello ".Length; i++)
        {
            _ = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = OnTextField(script.Type("ghbdtn ", Layouts.Us), FocusSnapshots.UnreadableTextField);

        Run(platform, Golden.WithClass("ru", "привет", 20));

        Assert.Equal(" привет ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndonePair_IsDeletedWhole_WithItsSpace_AndTheTextBeforeItStays()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("hello yt ,ele ", Layouts.Us).Undo().Press(KeyKind.Backspace));
        var injector = new SpyInjector(platform.Injector);

        Run(platform, Pair, injector: injector, settings: _on with { RetroactivePairCorrection = true });

        Assert.Equal("hello ", platform.Surface.Text);
        Assert.Equal("yt ,ele", injector.Plans[2].ExpectedText);
    }

    [Fact]
    public void AfterADeletedPair_ItsShortWordIsNoPreviousToken()
    {
        // yt is gone: buffered still, it would pair with the ,ele typed anew and delete the text before.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("hello yt ,ele ", Layouts.Us).Undo().Press(KeyKind.Backspace).Type(",ele ", Layouts.Us),
            FocusSnapshots.UnreadableTextField);

        Run(platform, Pair, settings: _on with { RetroactivePairCorrection = true });

        Assert.Equal("hello буду ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithUndoneTokensCorrectedAgain_TheDeletionWorksAlike(bool typedAgain)
    {
        // A one-letter token's boundary may be held then, as the gate still counts the deleted keys: it stays as typed.
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace).Type(typedAgain ? "ghbdtn " : "z ", Layouts.Us));

        Run(platform, settings: _on with { CorrectsUndoneTokens = true });

        Assert.Equal(typedAgain ? "привет " : "z ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheLayoutWasNotRestored_NoWindowOpens()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        var injector = new SpyInjector(platform.Injector) { Before = { [2] = () => platform.Layouts.RefusesSwitches = true } };

        Run(platform, injector: injector);

        Assert.Equal("ghbdt", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.SwitchUnconfirmed));
    }

    // What the platform did not apply.

    [Fact]
    public void WhenTheWatchdogOpenedTheClosingFirst_TheBackspaceWasOrdinary()
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        var injector = new SpyInjector(platform.Injector) { Before = { [3] = () => platform.Time.Advance(_watchdog) } };

        Run(platform, injector: injector);

        Assert.Equal("ghbdt", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.GateTimeout));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
    }

    [Fact]
    public void ADeletionInsertedInPart_LeavesTheTextUnknown()
    {
        // The word typed next may join what is left, and the field cannot be read: it stays as typed.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Undo().Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us),
            FocusSnapshots.UnreadableTextField);
        var injector = new SpyInjector(platform.Injector) { InsertsInPart = 3 };

        Run(platform, injector: injector);

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Partial));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    // The settings applied live (ticket 093), and the pause: a hotkey is no key, so it closes no window by itself.

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TurnedOffOrPausedWhileTheWindowIsOpen_TheBackspaceIsOrdinary(bool paused)
    {
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.LeftShift).Press(KeyKind.Backspace));
        Engine? engine = null;
        var keyboard = new ActingKeyboard(platform.Keyboard, pending: 2, () =>
        {
            if (paused)
            {
                engine!.Pause();
            }
            else
            {
                engine!.ApplySettings(TestLanguages.Enabled, EngineSettings.Default);
            }
        });

        engine = Create(platform, Golden, keyboard, platform.Injector, _on);
        EngineThread.RunUntilStopped(engine);

        Assert.Equal("ghbdt", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.UndoneTextDeleted));
    }

    [Fact]
    public void TurnedOnLive_ItAppliesToTheNextUndo()
    {
        // Turned on when the first undo becomes pending.
        FakePlatform platform = OnTextField(Undone().Press(KeyKind.Backspace));
        Engine? engine = null;
        var keyboard = new ActingKeyboard(platform.Keyboard, pending: 1, () => engine!.ApplySettings(TestLanguages.Enabled, _on));

        engine = Create(platform, Golden, keyboard, platform.Injector, EngineSettings.Default);
        EngineThread.RunUntilStopped(engine);

        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    [Fact]
    public void SettingsAppliedWithTheOptionOff_LeaveAnOpenUndoWindow()
    {
        FakePlatform platform = OnTextField(Undone());
        Engine? engine = null;
        var keyboard = new ActingKeyboard(platform.Keyboard, pending: 1, () => engine!.ApplySettings(TestLanguages.Enabled, EngineSettings.Default));

        engine = Create(platform, Golden, keyboard, platform.Injector, EngineSettings.Default);
        EngineThread.RunUntilStopped(engine);

        Assert.Equal("ghbdtn", platform.Surface.Text);
    }

    /// <summary><c>ghbdtn␣</c> corrected and undone.</summary>
    private static KeystrokeScript Undone() => new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Undo();

    private static FakePlatform OnTextField(KeystrokeScript script, FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Us.Id, script);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(
        FakePlatform platform, TestLexicons? lexicons = null, IKeyboardSource? keyboard = null, ITextInjector? injector = null, EngineSettings? settings = null)
    {
        Engine engine = Create(platform, lexicons ?? Golden, keyboard ?? platform.Keyboard, injector ?? platform.Injector, settings ?? _on);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }

    private Engine Create(FakePlatform platform, TestLexicons lexicons, IKeyboardSource keyboard, ITextInjector injector, EngineSettings settings) => new(
        keyboard,
        platform.Layouts,
        platform.Focus,
        injector,
        platform.Verifier,
        platform.Selection,
        platform.Clipboard,
        lexicons,
        _userData,
        TestLanguages.Enabled,
        TestThresholds.Lowest,
        _diagnostics,
        platform.Time,
        settings);

    /// <summary>Passes every plan on and records it with its closing; runs an action before the plan of a number, from 1.</summary>
    private sealed class SpyInjector(ITextInjector inner) : ITextInjector
    {
        internal Dictionary<int, Action> Before { get; init; } = [];

        /// <summary>The number of the plan of which only part reaches the target; none by default.</summary>
        internal int InsertsInPart { get; init; }

        internal List<ReplacementPlan> Plans { get; } = [];

        internal List<GateEpoch?> Gates { get; } = [];

        public async Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
        {
            Plans.Add(plan);
            Gates.Add(heldGate);
            int number = Plans.Count;
            if (Before.TryGetValue(number, out Action? action))
            {
                action();
            }

            InjectionResult result = await inner.ApplyAsync(plan, heldGate);
            return number == InsertsInPart ? new InjectionResult(InjectionStatus.Partial, result.RequestedEvents, 1) : result;
        }
    }

    /// <summary>Runs an action once, when the engine publishes undo pending for the time of a number, from 1.</summary>
    private sealed class ActingKeyboard(IKeyboardSource inner, int pending, Action action) : IKeyboardSource
    {
        private int _pending;

        public IAsyncEnumerable<InputEvent> Events => inner.Events;

        public void SetArming(GateArming arming)
        {
            inner.SetArming(arming);
            if (arming.IsUndoPending && ++_pending == pending)
            {
                action();
            }
        }

        public void OpenGate(GateRelease release) => inner.OpenGate(release);

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);
    }
}
