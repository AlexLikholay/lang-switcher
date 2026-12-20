using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A word typed in place of a deleted one (ADR-0043, ticket 033): a token whose keys follow a Backspace that took back no key
/// of it is converted only where it is proved to stand alone, by the count of the Backspaces in any field or by reading the
/// text right before it. Every case that must stay as typed is joined to other text on the surface, or may be. On the fake
/// platform, with the lexicon {ru: привет, как, en: hello, config} and the lowest thresholds; привет is of class 20, so that
/// no label of the words typed before it keeps it as typed.
/// </summary>
public sealed class RetypedWordTests
{
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    // By reading the text: the word selected and deleted with one Backspace.

    [Theory]
    [InlineData(6, "привет  ")]
    [InlineData(7, "привет ")]
    public void ACorrectedWordSelectedAndDeleted_IsConvertedAgain(int length, string expected)
    {
        // The whole word, without or with its Space, as a double click selects it. The user then switches back to US.
        FakePlatform platform = On(
            FocusSnapshots.TextField,
            new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Select(0, length).Press(KeyKind.Backspace).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_ASelectedAndDeletedWord_StaysAsTyped()
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField,
            new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Select(1, 7).Press(KeyKind.Backspace).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(" ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    [Fact]
    public void WhereVerificationGivesNoAnswer_TheWordStaysAsTyped()
    {
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Select(0, 1).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us), "x");
        platform.Verifier.CanReadText = false;

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    [Theory]
    [InlineData("config", 3, 3)] // Part of a word selected: the keys join its rest.
    [InlineData("config x", 6, 2)] // The Space before it selected too.
    [InlineData("(x", 1, 1)] // Punctuation is no proof.
    public void KeysJoinedToTextBeforeThem_StayAsTyped(string surface, int start, int length)
    {
        FakePlatform platform = On(
            FocusSnapshots.TextField, new KeystrokeScript().Select(start, length).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us), surface);

        Run(platform);

        Assert.Equal(surface[..start] + "ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    [Fact]
    public void ATokenProvedWhole_IsUndoneAsAnyOther_AndCountedThen()
    {
        // The undo, then seven Backspaces for ghbdtn and its Space.
        FakePlatform platform = On(
            FocusSnapshots.TextField,
            Backspaces(new KeystrokeScript().Select(0, 1).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us), 1 + 7).Type("ghbdtn ", Layouts.Us),
            "x");

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void ATokenTypedAfterADeletion_GivesNoHint_AndNoLabel()
    {
        // gbhdtn is a typo the engine would hint at, and hello a word it would label; neither is verified, so neither counts.
        FakePlatform platform = On(
            FocusSnapshots.TextField,
            new KeystrokeScript().Select(0, 1).Press(KeyKind.Backspace).Type("hello ", Layouts.Us).Select(5, 1).Press(KeyKind.Backspace).Type("gbhdtn ", Layouts.Us),
            "x");
        List<TypoHint?> hints = [];

        Engine engine = Run(platform, engine => engine.TypoHintChanged += (_, hint) => hints.Add(hint));

        Assert.Empty(hints);
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    [Fact]
    public void WhereTheTextCanBeRead_TheCountAloneProvesNothing()
    {
        // The application added to the text the user typed, as a browser's address bar does: six Backspaces leave some of it.
        FakePlatform platform = On(
            FocusSnapshots.TextField, Backspaces(new KeystrokeScript().Type("hello ", Layouts.Us), 6).Type("ghbdtn ", Layouts.Us));
        platform.Surface.AutoCorrect = text => text == "hello " ? "hello!! " : text;

        Run(platform);

        Assert.Equal("heghbdtn ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    // By count, where the text cannot be read. The Space typed first proves the place of the word after it (ADR-0045).

    [Theory]
    [InlineData(7, " привет ", 2)]
    [InlineData(6, " gghbdtn ", 1)]
    [InlineData(1, " ghbdtnghbdtn ", 1)]
    public void AnUndoneWordDeletedLetterByLetter_IsConvertedAgain_OnlyOnceItIsGone(int deleted, string expected, int corrections)
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField,
            Backspaces(new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), deleted).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(corrections, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void ACorrectedWordDeletedLetterByLetter_AfterTheUndoWindow_IsConvertedAgain()
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField,
            Backspaces(new KeystrokeScript().Type(" ghbdtn ", Layouts.Us).Wait(3000), 7).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void KeysTypedAndTakenBackWithinADeletedWord_DoNotChangeTheCount()
    {
        // The Space and two letters of hello deleted, two others typed and taken back, then its three letters left.
        KeystrokeScript script = Backspaces(new KeystrokeScript().Type(" hello ", Layouts.Us), 3).Type("xy", Layouts.Us);
        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, Backspaces(script, 2 + 3).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(" привет ", platform.Surface.Text);
    }

    [Fact]
    public void OneBackspaceMoreThanTheWord_JoinsTheWordBefore_WhichStaysAsTyped()
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField, Backspaces(new KeystrokeScript().Type("config hello ", Layouts.Us), 7).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal("configghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    [Fact]
    public void ADeletedWordThatWasIncompleteItself_ProvesNothing()
    {
        // hello joins config; deleting it leaves the caret right after config.
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField,
            Backspaces(new KeystrokeScript().Type(" config ", Layouts.Us).Press(KeyKind.Backspace).Type("hello ", Layouts.Us), 6).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(" configghbdtn ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Theory]
    [InlineData(" hello\n")]
    [InlineData(" hello\t")]
    public void AWordEndedByEnterOrTab_ProvesNothing(string typed)
    {
        // Enter may have sent the text and Tab moved the focus: what a Backspace deletes then is unknown.
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField, Backspaces(new KeystrokeScript().Type(typed, Layouts.Us), 6).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(" ghbdtn ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void ATypoCorrectionOfAnotherLength_IsCountedAsItStandsOnScreen()
    {
        // приветт became привет: six letters and the Space are on the screen, seven keys are in the buffer.
        KeystrokeScript script = Backspaces(new KeystrokeScript().Type(" приветт ", Layouts.Russian).Wait(3000), 7).SwitchLayout(Layouts.Us.Id);
        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, script.Type("ghbdtn ", Layouts.Us), current: Layouts.Russian);

        Run(platform, typo: TypoMode.Auto);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void ATypoCorrectionUndone_IsCountedAsTyped()
    {
        // The undo brings приветт back: seven letters and the Space.
        KeystrokeScript script = Backspaces(new KeystrokeScript().Type(" приветт ", Layouts.Russian), 1 + 8).SwitchLayout(Layouts.Us.Id);
        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, script.Type("ghbdtn ", Layouts.Us), current: Layouts.Russian);

        Run(platform, typo: TypoMode.Auto);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Equal((1, 2), (_diagnostics.CountOf(CorrectionOutcome.Undone), _diagnostics.CountOf(CorrectionOutcome.Applied)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATypoTextTheUserChose_IsCountedAsItStandsOnScreen(bool acceptedHint)
    {
        // приветт becomes привет by double Right Ctrl, whose cycle has the hint's text first, or by the accept hotkey.
        KeystrokeScript script = new KeystrokeScript().Type(" приветт ", Layouts.Russian);
        script = acceptedHint ? script.PressHotkey(Hotkey.AcceptTypoFix) : script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField, Backspaces(script, 7).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us), current: Layouts.Russian);
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.AcceptTypoFix, new KeyChord(ModifierState.Ctrl, new ScanCode(0x23, IsExtended: false)))]);

        Run(platform);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Equal((1, 1), (_diagnostics.CountOf(CorrectionOutcome.ManuallyConverted), _diagnostics.CountOf(CorrectionOutcome.Applied)));
    }

    [Fact]
    public void ATokenProvedWhole_CanBeConvertedManuallyThen()
    {
        FakePlatform platform = On(
            FocusSnapshots.TextField,
            new KeystrokeScript().Select(0, 1).Press(KeyKind.Backspace).Type("ghbdtn ", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl),
            "x");

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    [Fact]
    public void AWordConvertedManually_IsCountedAsItStandsOnScreen()
    {
        KeystrokeScript script = new KeystrokeScript().Type(" rfrr ", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);
        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, Backspaces(script, 5).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    // Other reasons for an incomplete token are proved by nothing.

    [Fact]
    public void ALayoutSwitchWithinTheTokenAfterADeletion_LeavesItAsTyped()
    {
        FakePlatform platform = On(
            FocusSnapshots.TextField,
            new KeystrokeScript().Select(0, 1).Press(KeyKind.Backspace).Type("x", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us),
            "x");

        Run(platform);

        Assert.Equal("xghbdtn ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void AFocusChangeAfterADeletion_LeavesTheTokenAsTyped()
    {
        FakePlatform platform = On(
            FocusSnapshots.TextField,
            new KeystrokeScript().Select(0, 1).Press(KeyKind.Backspace).Focus(FocusSnapshots.OtherTextField).Type("ghbdtn ", Layouts.Us),
            "x");

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
    }

    private static KeystrokeScript Backspaces(KeystrokeScript script, int count) =>
        Enumerable.Range(0, count).Aggregate(script, (playing, _) => playing.Press(KeyKind.Backspace));

    private static FakePlatform On(FocusSnapshot focus, KeystrokeScript script, string surface = "", LayoutInfo? current = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], (current ?? Layouts.Us).Id, script, surface);
        platform.Focus.Publish(focus);
        return platform;
    }

    private Engine Run(FakePlatform platform, Action<Engine>? beforeRun = null, TypoMode typo = TypoMode.Hint)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            new TestLexicons(("ru", ["привет", "как"]), ("en", ["hello", "config"])).WithClass("ru", "привет", 20),
            _userData,
            TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            new EngineSettings { TypoMode = typo });
        beforeRun?.Invoke(engine);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
