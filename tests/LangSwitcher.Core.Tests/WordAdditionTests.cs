using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The word addition (CONTEXT, ADR-0073, ticket 115) on the fake platform: the selected word joins the user lexicon by the
/// hotkey, at once, and from the tray's menu, once the focus is back in the field; the user is asked the language where
/// several have every letter; what became of it is published. en, ru and uk are enabled, each with a pack.
/// </summary>
public sealed class WordAdditionTests
{
    private static readonly KeyChord _chord = new(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false));

    /// <summary>The tray's menu as the focus provider sees it: a window with no text of its own.</summary>
    private static readonly FocusSnapshot _menu = new(
        new FocusContextId("menu"), "LangSwitcher.App.exe", PasswordStatus.Unknown, IsElevated: false, CanReadText: false, CanReadSelection: false);

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();
    private readonly List<WordAddition> _published = [];

    [Fact]
    public void TheHotkey_AddsTheSelectedWord_AsManual_AndTheTextTheSelectionAndTheClipboardStay()
    {
        FakePlatform platform = On("see kubectl here", new KeystrokeScript().Select(4, 7).PressHotkey(Hotkey.AddSelection));
        platform.Clipboard.Content = "mine";

        Run(platform);

        Assert.Equal([("en", "kubectl", UserLexiconSource.Manual)], _userData.AddedWords);
        AssertPublished((WordAdditionOutcome.Added, "kubectl", "en"));
        Assert.Equal("see kubectl here", platform.Surface.Text);
        Assert.Equal("kubectl", platform.Surface.SelectedText);
        Assert.Equal("mine", platform.Clipboard.Content);
        Assert.Equal(1, _diagnostics.CountOf(WordAdditionOutcome.Added));
    }

    [Fact]
    public void AWordTypedInTheWrongLayout_IsAddedAsItStands_AndThenVetoesItsConversion()
    {
        FakePlatform platform = On(
            "ghbdtn", new KeystrokeScript().Select(0, 6).PressHotkey(Hotkey.AddSelection).Press(KeyKind.Delete).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal([("en", "ghbdtn", UserLexiconSource.Manual)], _userData.AddedWords);
        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Veto));
    }

    [Fact]
    public void AnAddedWord_IsConvertedTo_FromThenOn()
    {
        // віко is no word of a pack.
        FakePlatform platform = On(
            "віко", new KeystrokeScript().Select(0, 4).PressHotkey(Hotkey.AddSelection).Press(KeyKind.Delete).Type("dsrj ", Layouts.Us));
        FakePlatform without = On("віко", new KeystrokeScript().Select(0, 4).Press(KeyKind.Delete).Type("dsrj ", Layouts.Us));

        Run(platform);
        Assert.Equal([("uk", "віко", UserLexiconSource.Manual)], _userData.AddedWords);
        Assert.Equal("віко ", platform.Surface.Text);

        _userData.AddedWords.Clear();
        new WordAdditionTests().Run(without);
        Assert.Equal("dsrj ", without.Surface.Text);
    }

    [Fact]
    public void AWordOfRussianAndUkrainianLetters_AsksTheLanguage_WhateverTheLayout_AndTheAnswerAddsIt()
    {
        FakePlatform platform = On("кава", new KeystrokeScript().Select(0, 4).PressHotkey(Hotkey.AddSelection).Wait(50), Layouts.Russian);

        Run(platform, (engine, addition) =>
        {
            if (addition.Outcome == WordAdditionOutcome.LanguageNeeded)
            {
                Assert.Empty(_userData.AddedWords);
                engine.AddWordToDictionary(addition, "uk");
            }
        });

        AssertPublished((WordAdditionOutcome.LanguageNeeded, "кава", "ru+uk"), (WordAdditionOutcome.Added, "кава", "uk"));
        Assert.Equal([("uk", "кава", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Fact]
    public void WithoutAnAnswer_NothingIsAdded()
    {
        Run(On("кава", new KeystrokeScript().Select(0, 4).PressHotkey(Hotkey.AddSelection).Wait(60_000)));

        AssertPublished((WordAdditionOutcome.LanguageNeeded, "кава", "ru+uk"));
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void AnAnswerTheAdditionDoesNotAskFor_IsRefused()
    {
        Engine engine = Create(On(string.Empty, new KeystrokeScript()));

        Assert.Throws<ArgumentException>(() => engine.AddWordToDictionary(new WordAddition(WordAdditionOutcome.LanguageNeeded, "кава", ["ru", "uk"]), "en"));
        Assert.Throws<ArgumentException>(() => engine.AddWordToDictionary(new WordAddition(WordAdditionOutcome.Added, "кава", ["ru"]), "ru"));
    }

    [Fact]
    public void OfADisabledLanguage_NothingIsAsked()
    {
        Run(On("кава", new KeystrokeScript().Select(0, 4).PressHotkey(Hotkey.AddSelection)), enabled: ["en", "ru"]);

        AssertPublished((WordAdditionOutcome.Added, "кава", "ru"));
    }

    [Fact]
    public void AWordOfTheUserLexicon_IsNotAddedAgain()
    {
        _userData.AddWord("en", "kubectl", UserLexiconSource.Learned);
        _userData.AddWord("ru", "кава", UserLexiconSource.Manual);
        _userData.AddWord("uk", "кава", UserLexiconSource.Manual);
        _userData.AddedWords.Clear();

        Run(On("Kubectl кава", new KeystrokeScript().Select(0, 7).PressHotkey(Hotkey.AddSelection).Select(8, 4).PressHotkey(Hotkey.AddSelection)));

        AssertPublished((WordAdditionOutcome.AlreadyAdded, "Kubectl", "en"), (WordAdditionOutcome.AlreadyAdded, "кава", "ru+uk"));
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void AWordTheUserLexiconHasInOneOfItsLanguages_IsAskedForTheOthersOnly()
    {
        _userData.AddWord("ru", "кава", UserLexiconSource.Manual);
        _userData.AddedWords.Clear();

        Run(On("кава", new KeystrokeScript().Select(0, 4).PressHotkey(Hotkey.AddSelection).Wait(50)), (engine, addition) =>
        {
            if (addition.Outcome == WordAdditionOutcome.LanguageNeeded)
            {
                Assert.Throws<ArgumentException>(() => engine.AddWordToDictionary(addition, "ru"));
                engine.AddWordToDictionary(addition, "uk");
            }
        });

        AssertPublished((WordAdditionOutcome.LanguageNeeded, "кава", "uk"), (WordAdditionOutcome.Added, "кава", "uk"));
        Assert.Equal(["ru"], _published[0].AddedBefore);
        Assert.Equal([("uk", "кава", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Fact]
    public void TheLastWord_Added_IsTold_AndASecondTimeItIsThereAlready()
    {
        Run(On(string.Empty, new KeystrokeScript().Type("kubectl ", Layouts.Us).PressHotkey(Hotkey.AddLastWord).PressHotkey(Hotkey.AddLastWord)));

        AssertPublished((WordAdditionOutcome.Added, "kubectl", "en"), (WordAdditionOutcome.AlreadyAdded, "kubectl", "en"));
        Assert.Equal([("en", "kubectl", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Theory]
    [InlineData("mp3 ")]
    [InlineData("foo@bar ")]
    [InlineData("foo.bar ")]
    public void ALastWordThatIsNoWord_IsNotAdded_AndTheUserIsTold(string typed)
    {
        Run(On(string.Empty, new KeystrokeScript().Type(typed, Layouts.Us).PressHotkey(Hotkey.AddLastWord)));

        AssertPublished((WordAdditionOutcome.NoWord, null, string.Empty));
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void WithoutALastWord_TheUserIsTold()
    {
        Run(On(string.Empty, new KeystrokeScript().PressHotkey(Hotkey.AddLastWord)));

        AssertPublished((WordAdditionOutcome.NoLastWord, null, string.Empty));
    }

    [Fact]
    public void ALastWordOfAFieldOfUnknownPasswordStatus_IsNotAdded_AndTheUserIsTold()
    {
        Run(On(string.Empty, new KeystrokeScript().Type("kubectl ", Layouts.Us).PressHotkey(Hotkey.AddLastWord), focus: FocusSnapshots.UnknownField));

        AssertPublished((WordAdditionOutcome.NotAllowedHere, null, string.Empty));
        Assert.Empty(_userData.AddedWords);
    }

    [Theory]
    [InlineData("hello", 0, WordAdditionOutcome.NothingSelected)]
    [InlineData("two words", 9, WordAdditionOutcome.SeveralWords)]
    [InlineData("mp3", 3, WordAdditionOutcome.NoWord)]
    [InlineData("foo.bar", 7, WordAdditionOutcome.NoWord)]
    [InlineData("cафе", 4, WordAdditionOutcome.NoWord)]
    public void ASelectionThatIsNoWord_AddsNothing_AndSaysWhy(string text, int selected, WordAdditionOutcome expected)
    {
        Run(On(text, new KeystrokeScript().Select(0, selected).PressHotkey(Hotkey.AddSelection)));

        Assert.Equal([expected], _published.Select(addition => addition.Outcome));
        Assert.Null(_published[0].Word);
        Assert.Empty(_userData.AddedWords);
        Assert.Equal(1, _diagnostics.CountOf(expected));
    }

    public static TheoryData<string, WordAdditionOutcome> ForbiddenFocuses => new()
    {
        { "password", WordAdditionOutcome.NotAllowedHere },
        { "excluded", WordAdditionOutcome.NotAllowedHere },
        { "elevated", WordAdditionOutcome.NotAllowedHere },
        { "unclassified", WordAdditionOutcome.NotReadable },
    };

    [Theory]
    [MemberData(nameof(ForbiddenFocuses))]
    public void WhereNothingMayBeRead_NothingIs_NeitherByTheReaderNorTheClipboard(string focus, WordAdditionOutcome expected)
    {
        FocusSnapshot snapshot = focus switch
        {
            "password" => FocusSnapshots.PasswordField,
            "excluded" => FocusSnapshots.FieldOf("KeePassXC.exe"),
            "elevated" => FocusSnapshots.TextField with { IsElevated = true },
            _ => default,
        };
        foreach (bool canRead in new[] { true, false })
        {
            FakePlatform platform = On("hello", new KeystrokeScript().Select(0, 5).PressHotkey(Hotkey.AddSelection), focus: snapshot with { CanReadSelection = canRead });
            var spy = new SpySelection(platform);

            Run(platform, selection: spy);

            Assert.Equal(0, spy.Reads + spy.Copies);
        }

        AssertPublished((expected, null, string.Empty), (expected, null, string.Empty));
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void AFieldOfUnknownPasswordStatus_AndAPausedEngine_AddTheWord()
    {
        Run(On("hello", new KeystrokeScript().PressHotkey(Hotkey.Pause).Select(0, 5).PressHotkey(Hotkey.AddSelection), focus: FocusSnapshots.UnknownField));

        AssertPublished((WordAdditionOutcome.Added, "hello", "en"));
    }

    [Fact]
    public void WhereTheSelectionCannotBeRead_TheHotkeyCopiesIt()
    {
        FakePlatform platform = On("hello", new KeystrokeScript().Select(0, 5).PressHotkey(Hotkey.AddSelection), focus: FocusSnapshots.TextField with { CanReadSelection = false });
        var spy = new SpySelection(platform);

        Run(platform, selection: spy);

        Assert.Equal((0, 1), (spy.Reads, spy.Copies));
        AssertPublished((WordAdditionOutcome.Added, "hello", "en"));
    }

    [Fact]
    public void WhereTheSelectionCanBeRead_NothingIsCopied_ThoughNothingIsSelected()
    {
        FakePlatform platform = On("hello", new KeystrokeScript().PressHotkey(Hotkey.AddSelection));
        var spy = new SpySelection(platform);

        Run(platform, selection: spy);

        Assert.Equal((1, 0), (spy.Reads, spy.Copies));
        AssertPublished((WordAdditionOutcome.NothingSelected, null, string.Empty));
    }

    [Theory]
    [InlineData("hello\r\n")]
    [InlineData("hello\n")]
    public void ACopyWithALineBreak_IsTheCaretsLine_AndNoSelection(string line)
    {
        FakePlatform platform = On(line, new KeystrokeScript().Select(0, line.Length).PressHotkey(Hotkey.AddSelection), focus: FocusSnapshots.TextField with { CanReadSelection = false });

        Run(platform);

        AssertPublished((WordAdditionOutcome.NothingSelected, null, string.Empty));
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void TheHotkey_LeavesTheUndoWindowAndTheTokenAsTheyAre()
    {
        FakePlatform undo = On(string.Empty, new KeystrokeScript().Type("ghbdtn ", Layouts.Us).PressHotkey(Hotkey.AddSelection).Undo());
        FakePlatform token = On(string.Empty, new KeystrokeScript().Type("ghb", Layouts.Us).PressHotkey(Hotkey.AddSelection).Type("dtn ", Layouts.Us));

        Run(undo);
        Run(token);

        Assert.Equal("ghbdtn", undo.Surface.Text);
        Assert.Equal("привет ", token.Surface.Text);
    }

    [Fact]
    public void FromTheTray_TheSelectionIsRead_OnceTheFocusIsBackInItsField()
    {
        FakePlatform platform = On("hello", new KeystrokeScript().SurfaceSelects(0, 5).Focus(_menu).Click().Wait(300).Focus(default).Focus(FocusSnapshots.TextField).Wait(150));
        var spy = new SpySelection(platform);

        RunFromTheTray(platform, spy);

        Assert.Equal((1, 0), (spy.Reads, spy.Copies));
        AssertPublished((WordAdditionOutcome.Added, "hello", "en"));
    }

    [Fact]
    public void FromTheTray_WithTheFocusBackBeforeTheCommand_TheSelectionIsReadToo()
    {
        FakePlatform platform = On("hello", new KeystrokeScript().SurfaceSelects(0, 5).Focus(_menu).Focus(FocusSnapshots.TextField).Click().Wait(150));

        RunFromTheTray(platform, new SpySelection(platform));

        AssertPublished((WordAdditionOutcome.Added, "hello", "en"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FromTheTray_InAnotherField_NothingIsReadOrCopied_AndTheUserIsTold(bool canReadSelection)
    {
        FakePlatform platform = On("hello", new KeystrokeScript().SurfaceSelects(0, 5).Focus(_menu).Click().Focus(FocusSnapshots.OtherTextField with { CanReadSelection = canReadSelection }).Wait(1_100));
        var spy = new SpySelection(platform);

        RunFromTheTray(platform, spy);

        Assert.Equal((0, 0), (spy.Reads, spy.Copies));
        AssertPublished((WordAdditionOutcome.NotReadable, null, string.Empty));
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void FromTheTray_WithNoFieldBefore_TheUserIsToldAtOnce()
    {
        FakePlatform platform = On("hello", new KeystrokeScript().Click(), focus: _menu);

        RunFromTheTray(platform, new SpySelection(platform));

        AssertPublished((WordAdditionOutcome.NotReadable, null, string.Empty));
    }

    [Fact]
    public void FromTheTray_AReadingThatGivesNothing_IsMadeAgain_UntilTheSecondIsOver()
    {
        FakePlatform late = On("hello", new KeystrokeScript().Focus(_menu).Click().Focus(FocusSnapshots.TextField).Wait(150).SurfaceSelects(0, 5).Wait(300));
        FakePlatform never = On("hello", new KeystrokeScript().Focus(_menu).Click().Focus(FocusSnapshots.TextField).Wait(3_000));

        RunFromTheTray(late, new SpySelection(late));
        RunFromTheTray(never, new SpySelection(never));

        AssertPublished((WordAdditionOutcome.Added, "hello", "en"), (WordAdditionOutcome.NothingSelected, null, string.Empty));
    }

    [Fact]
    public void AFieldThatBecameForbidden_IsNotReadFromTheTray()
    {
        FakePlatform platform = On(
            "hello", new KeystrokeScript().SurfaceSelects(0, 5).Focus(_menu).Click().Focus(FocusSnapshots.Field(FocusSnapshots.TextField.Id.Value, PasswordStatus.Password)).Wait(1_100));
        var spy = new SpySelection(platform);

        RunFromTheTray(platform, spy);

        Assert.Equal(0, spy.Reads);
        AssertPublished((WordAdditionOutcome.NotReadable, null, string.Empty));
    }

    [Fact]
    public void AFieldThatBecomesForbiddenBeforeItsReading_IsNotReadFromTheTray()
    {
        FakePlatform platform = On(
            "hello",
            new KeystrokeScript().SurfaceSelects(0, 5).Focus(_menu).Click().Focus(FocusSnapshots.TextField).Wait(50)
                .Focus(FocusSnapshots.Field(FocusSnapshots.TextField.Id.Value, PasswordStatus.Password)).Wait(1_100));
        var spy = new SpySelection(platform);

        RunFromTheTray(platform, spy);

        Assert.Equal(0, spy.Reads);
        AssertPublished((WordAdditionOutcome.NotReadable, null, string.Empty));
    }

    [Fact]
    public void AHandlerThatThrows_IsCounted_AndTheEngineGoesOn()
    {
        FakePlatform platform = On("hello", new KeystrokeScript().Select(5, 0).PressHotkey(Hotkey.AddSelection).Type(" ghbdtn ", Layouts.Us));

        Run(platform, (_, _) => throw new InvalidOperationException("hello"));

        Assert.Equal("hello привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.InternalError));
    }

    [Fact]
    public void AnAddition_PrintsNoWord()
    {
        string text = new WordAddition(WordAdditionOutcome.LanguageNeeded, "кава", ["ru", "uk"]).ToString();

        Assert.DoesNotContain("кава", text, StringComparison.Ordinal);
        Assert.DoesNotContain("кава", new AddWordCommand("кава", "ru").ToString(), StringComparison.Ordinal);
    }

    private void AssertPublished(params (WordAdditionOutcome Outcome, string? Word, string Languages)[] expected) =>
        Assert.Equal(expected, _published.Select(addition => (addition.Outcome, addition.Word, string.Join('+', addition.Languages))));

    /// <summary>US, Russian and Ukrainian installed, a text field with the text, the hotkeys assigned.</summary>
    private static FakePlatform On(string text, KeystrokeScript script, LayoutInfo? current = null, FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], (current ?? Layouts.Us).Id, script, text);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        platform.Keyboard.SetHotkeys(
            [new HotkeyBinding(Hotkey.AddSelection, _chord), new HotkeyBinding(Hotkey.Pause, new KeyChord(ModifierState.Alt, _chord.Key)), new HotkeyBinding(Hotkey.AddLastWord, new KeyChord(ModifierState.Win, _chord.Key))]);
        return platform;
    }

    private Engine Create(FakePlatform platform, SpySelection? selection = null, IKeyboardSource? keyboard = null, string[]? enabled = null) => new(
        keyboard ?? platform.Keyboard,
        platform.Layouts,
        platform.Focus,
        platform.Injector,
        platform.Verifier,
        selection is null ? platform.Selection : selection,
        selection is null ? platform.Clipboard : selection,
        new TestLexicons(("ru", ["привет"]), ("uk", ["привіт"]), ("en", ["hello"])),
        _userData,
        new HashSet<string>(enabled ?? ["en", "ru", "uk"], StringComparer.Ordinal),
        TestThresholds.Lowest,
        _diagnostics,
        platform.Time);

    private void Run(FakePlatform platform, Action<Engine, WordAddition>? onAddition = null, SpySelection? selection = null, string[]? enabled = null)
    {
        Engine engine = Create(platform, selection, enabled: enabled);
        engine.WordAdditionChanged += (_, addition) =>
        {
            _published.Add(addition);
            onAddition?.Invoke(engine, addition);
        };
        _ = EngineThread.RunUntilStopped(engine);
    }

    /// <summary>Runs the engine; the script's click is the one on the tray menu's entry.</summary>
    private void RunFromTheTray(FakePlatform platform, SpySelection selection)
    {
        var clicks = new OnClicks(platform.Keyboard);
        Engine engine = Create(platform, selection, clicks);
        clicks.Actions.Add(engine.AddSelectionToDictionary);
        engine.WordAdditionChanged += (_, addition) => _published.Add(addition);
        _ = EngineThread.RunUntilStopped(engine);
    }

    /// <summary>The fake platform's selection reader and clipboard bridge, counting.</summary>
    private sealed class SpySelection(FakePlatform platform) : ISelectionReader, IClipboardBridge
    {
        internal int Reads { get; private set; }

        internal int Copies { get; private set; }

        public Task<string?> GetSelectionAsync(TimeSpan timeout)
        {
            Reads++;
            return platform.Selection.GetSelectionAsync(timeout);
        }

        public Task<string?> CopySelectionAsync(TimeSpan timeout)
        {
            Copies++;
            return platform.Clipboard.CopySelectionAsync(timeout);
        }
    }
}
