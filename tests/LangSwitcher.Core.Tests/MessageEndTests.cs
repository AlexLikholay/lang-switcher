using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The context history ends with the message (ADR-0062, ticket 121): Enter ends it, and so does a first word that is, as the
/// text read tells, all there is in its field; with it ends what the last manual layout says about the language. Replayed
/// keystroke streams on the fake platform with US, Russian and Ukrainian installed and the lowest thresholds. The platform
/// refuses the engine's switches, so that every word is typed on US. <c>так</c> is a word of Russian and Ukrainian alike:
/// it gets a label only where the history or the last manual layout tells its language, so the labels show what was read.
/// </summary>
public sealed class MessageEndTests
{
    private static readonly FocusContextId _field = FocusSnapshots.TextField.Id;

    /// <summary>Milliseconds after which a correction whose switch the platform refuses is over (it waits 50 for the confirmation).</summary>
    private const int SwitchRefused = 100;

    private readonly RecordingDiagnostics _diagnostics = new();

    // Enter.

    [Theory]
    [InlineData("ghbdsn nfr ", "uk uk")] // Inside a message the history works as before.
    [InlineData("ghbdsn\nnfr ", "")] // An Enter the gate held.
    [InlineData("ghbdsn \nnfr ", "")] // One it did not: no key before it.
    [InlineData("ghbdsn z\nnfr ", "")] // Nor with one key.
    [InlineData("ghbdsn hello\nnfr ", "")] // After a word that stays as typed.
    [InlineData("ghbdsn nfr\n", "")]
    [InlineData("ghbdsn\nghbdtn nfr ", "ru ru")] // The next message has a history of its own.
    public void Enter_EndsTheHistoryOfItsField(string typed, string labels)
    {
        Engine engine = Run(On(Typed(typed)));

        Assert.Equal(Labels(labels), engine.ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void TheWordEnterEnds_IsDecidedWithItsMessagesHistory()
    {
        // The journal keeps the language the correction was labelled with.
        Engine engine = Run(On(Typed("ghbdsn nfr\n")));

        Assert.Equal(["uk", "uk"], engine.Journal.Entries.Select(entry => entry.TargetLanguage));
    }

    [Theory]
    [InlineData(KeyKind.Enter, ModifierState.Shift)]
    [InlineData(KeyKind.Tab, ModifierState.None)]
    public void ShiftEnterAndTab_EndNoMessage(KeyKind key, ModifierState modifiers)
    {
        Engine engine = Run(On(Typed("ghbdsn").Press(key, modifiers).Type("nfr ", Layouts.Us)));

        Assert.Equal(["uk", "uk"], engine.ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void Enter_LeavesTheHistoryOfAnotherField()
    {
        Engine engine = Run(On(Typed("ghbdsn ").Focus(FocusSnapshots.OtherTextField).Type("ghbdtn\n", Layouts.Us)));

        Assert.Equal(["uk"], engine.ContextHistories.LanguagesOf(_field));
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.OtherTextField.Id));
    }

    [Fact]
    public void Enter_EndsTheMessage_WhereTheTextCannotBeRead()
    {
        Engine engine = Run(On(Typed("hello ghbdsn\nhello nfr "), FocusSnapshots.UnreadableTextField));

        Assert.Equal(["en"], engine.ContextHistories.LanguagesOf(FocusSnapshots.UnreadableTextField.Id));
    }

    [Fact]
    public void Enter_WhilePaused_EndsTheMessage()
    {
        FakePlatform platform = On(Typed("ghbdsn ").PressHotkey(Hotkey.Pause).Type("hello\n", Layouts.Us));
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.Pause, new KeyChord(ModifierState.Ctrl, new ScanCode(0x19, false)))]);

        Engine engine = Run(platform);

        Assert.Empty(engine.ContextHistories.LanguagesOf(_field));
    }

    // A message Enter did not end.

    [Theory]
    [InlineData("nfr ", "")] // Its first word, held.
    [InlineData("z nfr ", "")] // After a word of one key, whose boundary the gate does not hold.
    [InlineData("z b f nfr ", "")]
    [InlineData("z b f d c nfr ", "uk uk")] // More words than the buffer keeps: not told.
    [InlineData("ghbdtn nfr ", "ru ru")]
    public void AFirstWordThatIsAllTheText_EndsTheMessageBeforeIt(string typed, string labels)
    {
        Engine engine = Run(On(SentWithTheMouse("ghbdsn ").Type(typed, Layouts.Us)));

        Assert.Equal(Labels(labels), engine.ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void AMessageThatFollowsATextDeletedWhole_HasNoHistory()
    {
        KeystrokeScript script = Typed("ghbdsn ");
        for (int i = 0; i < 7; i++)
        {
            script.Press(KeyKind.Backspace);
            script.Wait(4_000); // No undo: each Backspace deletes.
        }

        Engine engine = Run(On(script.Type("nfr ", Layouts.Us)));

        Assert.Empty(engine.ContextHistories.LanguagesOf(_field));
    }

    [Theory]
    [InlineData("nfr ", "uk uk")]
    [InlineData("z nfr ", "uk uk")]
    public void AWordTypedAfterAClickIntoTheMessage_KeepsItsHistory(string typed, string labels)
    {
        Engine engine = Run(On(Typed("ghbdsn ").Click().Type(typed, Layouts.Us)));

        Assert.Equal(Labels(labels), engine.ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void WhereTheVerifierGivesNoAnswer_TheHistoryStays()
    {
        FakePlatform platform = On(SentWithTheMouse("ghbdsn ").Type("hello ", Layouts.Us));
        platform.Verifier.CanReadText = false;
        platform.Focus.Publish(FocusSnapshots.TextField);

        Engine engine = Run(platform, history: ["uk"]);

        Assert.Equal(["uk", "en"], engine.ContextHistories.LanguagesOf(_field));
    }

    [Theory]
    [InlineData("ghbdtn ", 1)] // Read once: the correction needs no second reading of the same text.
    [InlineData("z ghbdtn ", 1)] // The pair replaces the whole of the text read.
    [InlineData("hello ", 1)]
    public void TheReading_IsTheCorrectionsOwn(string typed, int readings)
    {
        FakePlatform platform = On(new KeystrokeScript().Type(typed, Layouts.Us));

        Run(platform, history: ["uk"]);

        Assert.Equal(readings, _diagnostics.DurationsOf(EngineMetric.Verification).Length);
    }

    [Theory]
    [InlineData("hello ", 0)]
    [InlineData("ghbdtn ", 1)] // The correction's own.
    public void WithNothingToEnd_NothingIsRead(string typed, int readings)
    {
        Run(On(Typed(typed)));

        Assert.Equal(readings, _diagnostics.DurationsOf(EngineMetric.Verification).Length);
    }

    [Fact]
    public void ASentenceStartWordThatIsNotFirst_IsAskedAboutOnce()
    {
        // The answer to the question about the message answers ADR-0056's too.
        FakePlatform platform = On(new KeystrokeScript().Type("vs ", Layouts.Us), surface: "x ");

        Run(platform, history: ["uk"]);

        Assert.Equal("x vs ", platform.Surface.Text);
        Assert.Single(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void AWordAtTheStartOfALine_IsASentenceStart_AskedAboutOnce_AndEndsNoMessage()
    {
        // Shift+Enter is a line of the same message (ADR-0062): its history stays, though the line starts a sentence (ADR-0064).
        FakePlatform platform = On(new KeystrokeScript().Type("vs ", Layouts.Us), surface: "x\n");

        Engine engine = Run(platform, history: ["uk"]);

        Assert.Equal("x\nмы ", platform.Surface.Text);
        Assert.Single(_diagnostics.DurationsOf(EngineMetric.Verification));
        Assert.Equal(["uk", "ru"], engine.ContextHistories.LanguagesOf(_field));
    }

    [Theory]
    [InlineData("hello hello ", 1)] // Asked about the first held word only, whatever the answer.
    [InlineData("z\thello ", 0)] // A Tab is no Space between two words of a message.
    [InlineData("z\nhello ", 0)] // The Enter ended the message already.
    public void TheQuestion_IsAskedOnlyWhereItCanBeAnswered(string typed, int readings)
    {
        Run(On(Typed(typed), surface: "x "), history: ["uk"]);

        Assert.Equal(readings, _diagnostics.DurationsOf(EngineMetric.Verification).Length);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_NothingIsAsked()
    {
        Run(On(Typed("hello ").Click().Type("hello ", Layouts.Us), FocusSnapshots.UnreadableTextField));

        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void WithNoLabelButTheWordsOwn_NothingIsAsked()
    {
        // A manual conversion labels the word before its boundary; its own verification is the only one.
        KeystrokeScript script = Typed("ghbdsn").Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Type(" ", Layouts.Us);

        Run(On(script, refusesSwitches: false));

        Assert.Single(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    // The last manual layout.

    [Theory]
    [InlineData("nfr ", "uk")] // The switch tells the language of the message it was made in.
    [InlineData("hello\nnfr ", "")]
    [InlineData("hello\nghbdtn nfr ", "ru ru")]
    public void Enter_EndsWhatTheLastManualLayoutSaysAboutTheLanguage(string typed, string labels)
    {
        Engine engine = Run(On(SwitchedTo(Layouts.Ukrainian).Type(typed, Layouts.Us)));

        Assert.Equal(Labels(labels), engine.ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void ASwitchAfterEnter_TellsTheLanguageAgain()
    {
        KeystrokeScript script = SwitchedTo(Layouts.Russian).Type("hello\n", Layouts.Us).SwitchLayout(Layouts.Ukrainian.Id).SwitchLayout(Layouts.Us.Id).Type("nfr ", Layouts.Us);

        Assert.Equal(["uk"], Run(On(script)).ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void ASwitchToAnotherScript_GivesTheEndedOneNoSayBack()
    {
        KeystrokeScript script = SwitchedTo(Layouts.Ukrainian).Type("hello\n", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("nfr ", Layouts.Us);

        Assert.Empty(Run(On(script)).ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void AMessageFoundByReading_EndsTheSayOfASwitchMadeBeforeIt()
    {
        KeystrokeScript script = SentWithTheMouse("hello ", SwitchedTo(Layouts.Ukrainian)).Type("nfr ", Layouts.Us);

        Assert.Empty(Run(On(script)).ContextHistories.LanguagesOf(_field));
    }

    [Theory]
    [InlineData("ghbdtn ", "nfr ")] // The switch right before the message's first word belongs to it.
    [InlineData("ghbdtn", "nfr ")] // Also where the message before was sent without a Space after its last word.
    [InlineData("ghbdtn ", "z nfr ")]
    public void ASwitchMadeForTheNewMessage_KeepsItsSay(string before, string typed)
    {
        KeystrokeScript script = SentWithTheMouse(before).Wait(SwitchRefused).SwitchLayout(Layouts.Ukrainian.Id).SwitchLayout(Layouts.Us.Id).Type(typed, Layouts.Us);

        Assert.Equal(["uk"], Run(On(script)).ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void ASwitchBeforeALastWordSentWithoutASpace_IsOfTheMessageBefore()
    {
        KeystrokeScript script = SentWithTheMouse("hello", SwitchedTo(Layouts.Ukrainian)).Type("nfr ", Layouts.Us);

        Assert.Empty(Run(On(script)).ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void ASwitchBeforeALastWordSentWithCtrlEnter_IsOfTheMessageBefore()
    {
        KeystrokeScript script = SwitchedTo(Layouts.Ukrainian).Type("hello", Layouts.Us).Press(KeyKind.Enter, ModifierState.Ctrl).SurfaceSelects(0, 5).Type("nfr ", Layouts.Us);

        Assert.Empty(Run(On(script)).ContextHistories.LanguagesOf(_field));
    }

    // Undo and manual conversion.

    [Fact]
    public void AnUndoInTheNextMessage_RemovesItsOwnLabelAlone()
    {
        Engine engine = Run(On(Typed("ghbdsn\n").SwitchLayout(Layouts.Us.Id).Type("ghbdsn ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("ghbdsn ", Layouts.Us).Undo(), refusesSwitches: false));

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(["uk"], engine.ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void AManualConversionOfTheNextMessagesFirstWord_KeepsItsLabel_AndReplacesNoneOfTheMessageBefore()
    {
        // The word is labelled when its cycle ends, before its boundary is decided and the text read.
        KeystrokeScript script = SentWithTheMouse("ghbdsn ").Wait(SwitchRefused).SwitchLayout(Layouts.Us.Id).Type("ghbdsn", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Type(" ", Layouts.Us);

        Assert.Equal(["uk"], Run(On(script, refusesSwitches: false)).ContextHistories.LanguagesOf(_field));
    }

    [Fact]
    public void AWordOfOneKeyConvertedManually_KeepsItsLabelToo()
    {
        KeystrokeScript script = SentWithTheMouse("ghbdsn ").Wait(SwitchRefused).SwitchLayout(Layouts.Us.Id)
            .Type("z", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Type(" ", Layouts.Us).Type("привіт ", Layouts.Ukrainian);

        Assert.Equal(["uk", "uk"], Run(On(script, refusesSwitches: false)).ContextHistories.LanguagesOf(_field));
    }

    private static string[] Labels(string labels) => labels.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static KeystrokeScript Typed(string text) => new KeystrokeScript().Type(text, Layouts.Us);

    /// <summary>The user switches to a layout by themselves, then back to US.</summary>
    private static KeystrokeScript SwitchedTo(LayoutInfo layout) => new KeystrokeScript().SwitchLayout(layout.Id).SwitchLayout(Layouts.Us.Id);

    /// <summary>A message sent with a click: the text typed next replaces it, so that nothing is before that.</summary>
    private static KeystrokeScript SentWithTheMouse(string message, KeystrokeScript? before = null) =>
        (before ?? new KeystrokeScript()).Type(message, Layouts.Us).Select(0, message.Length);

    private static FakePlatform On(KeystrokeScript script, FocusSnapshot? focus = null, string surface = "", bool refusesSwitches = true)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], Layouts.Us.Id, script, surface);
        platform.Layouts.RefusesSwitches = refusesSwitches;
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, string[]? history = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            new TestLexicons(("en", ["hello", "vs"]), ("ru", ["привет", "так", "мы", "я"]), ("uk", ["привіт", "так", "я"])).WithClass("ru", "мы", 20).WithSentenceStartWord("ru", "мы", "en"),
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time);
        foreach (string label in history ?? [])
        {
            engine.ContextHistories.Record(_field, label);
        }

        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
