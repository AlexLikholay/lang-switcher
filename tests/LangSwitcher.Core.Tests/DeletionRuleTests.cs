using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The deletion rule (ADR-0043, decision 4, ticket 034), off by default: the corrected word, selected whole and deleted with
/// Delete, by typing or by pasting over it, records the correction's exceptions. The selection is read once it has settled,
/// 100 ms after the last input that could change it; whatever is not certain records nothing. Replayed streams on the fake
/// platform: ghbdtn typed on US becomes привет, with the lexicon {ru: привет, не, буду, en: hello} and the lowest thresholds.
/// </summary>
public sealed class DeletionRuleTests
{
    /// <summary>The time a selection takes to settle, and the reading after it.</summary>
    private const int Settled = 110;

    private static readonly EngineSettings _on = new() { ExceptionAfterDeletion = true };

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>> WhatDeletes => new()
    {
        { "Delete", script => script.Press(KeyKind.Delete) },
        { "a letter", script => script.Type("я", Layouts.Russian) },
        { "a letter with Shift", script => script.Type("Я", Layouts.Russian) },
        { "Ctrl+V", script => script.Shortcut('v', Layouts.Us) },
        { "Shift+Insert", script => script.Press(KeyKind.Other, ModifierState.Shift) },
    };

    [Theory]
    [MemberData(nameof(WhatDeletes))]
    public void TheCorrectedWordSelectedAndDeleted_RecordsItsException_Once(string what, Func<KeystrokeScript, KeystrokeScript> delete)
    {
        _ = what;
        FakePlatform platform = On(delete(delete(Corrected().Select(0, 6).Wait(Settled))));

        SpySelection selection = Run(platform);

        (Keystroke[] keys, string from, string to, ExceptionSource source) = Assert.Single(_userData.Exceptions);
        Assert.Equal(("en", "ru", ExceptionSource.Undo), (from, to, source));
        Assert.Equal(KeySequenceForms.Of(KeysOf("ghbdtn")), KeySequenceForms.Of(keys));
        Assert.Equal(1, selection.Reads);
        Assert.Single(_diagnostics.DurationsOf(EngineMetric.SelectionRead));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public void TheWordWithOrWithoutItsSpace_SelectedWithTheKeys_IsTheCorrectedWord(int length)
    {
        // Shift+arrow, held: the selection grows with every press and is read once, after the last.
        KeystrokeScript script = Corrected();
        for (int i = 0; i <= length; i++)
        {
            _ = script.Press(KeyKind.Navigation, ModifierState.Shift).Wait(30);
        }

        FakePlatform platform = On(script.SurfaceSelects(0, length).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Single(_userData.Exceptions);
        Assert.Equal(1, selection.Reads);
    }

    [Theory]
    [InlineData("привет ", "Привет ", 1)]
    [InlineData("привет ", "ПРИВЕТ ", 0)]
    [InlineData("привет ", "приВет ", 0)]
    [InlineData("привет ", "Привез ", 0)]
    public void AWordWhoseFirstLetterTheApplicationCapitalised_IsTheCorrectedWord(string corrected, string shown, int exceptions)
    {
        // ADR-0044: as Word does at the start of a sentence.
        FakePlatform platform = On(Corrected().Select(0, 7).Wait(Settled).Press(KeyKind.Delete));
        platform.Surface.AutoCorrect = text => text == corrected ? shown : text;

        Run(platform);

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(exceptions, _userData.Exceptions.Count);
    }

    [Fact]
    public void AfterIt_TheSameKeysStayAsTyped()
    {
        FakePlatform platform = On(Corrected().Select(0, 7).Wait(Settled).Press(KeyKind.Delete).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us));

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Exception));
    }

    [Fact]
    public void ByDefault_TheRuleIsOff_AndNoSelectionIsRead()
    {
        FakePlatform platform = On(Corrected().Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform, EngineSettings.Default);

        Assert.False(EngineSettings.Default.ExceptionAfterDeletion);
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Fact]
    public void WithoutACorrection_NoSelectionIsRead()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("hello ", Layouts.Us).Select(0, 5).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Theory]
    [InlineData("как ", 0, 11)] // Two words, the selection of Ctrl+A too.
    [InlineData("как ", 0, 3)] // Another word.
    [InlineData("как ", 3, 7)] // The Space before it.
    [InlineData("", 0, 5)] // Part of the word.
    [InlineData("", 1, 5)]
    [InlineData("", 3, 0)] // Nothing.
    public void AnotherSelection_RecordsNothing(string before, int start, int length)
    {
        FakePlatform platform = On(Corrected().Select(start, length).Wait(Settled).Press(KeyKind.Delete), surface: before);

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(1, selection.Reads);
    }

    [Fact]
    public void TheWordWithTextAfterIt_RecordsNothing()
    {
        FakePlatform platform = On(new KeystrokeScript().Select(0, 0).Type("ghbdtn ", Layouts.Us).Select(0, 10).Wait(Settled).Press(KeyKind.Delete), surface: "как");

        Run(platform);

        Assert.Equal(string.Empty, platform.Surface.Text);
        Assert.Empty(_userData.Exceptions);
    }

    [Theory]
    [InlineData("как ", 0, 11, 0)]
    [InlineData("", 0, 7, 1)]
    public void CtrlA_RecordsOnlyWhereTheWordIsAllTheText(string before, int start, int length, int exceptions)
    {
        FakePlatform platform = On(Corrected().Shortcut('a', Layouts.Us).SurfaceSelects(start, length).Wait(Settled).Press(KeyKind.Delete), surface: before);

        Run(platform);

        Assert.Equal(exceptions, _userData.Exceptions.Count);
    }

    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>> WhatIsNoDeletion => new()
    {
        { "Backspace", script => script.Press(KeyKind.Backspace) },
        { "Ctrl+X", script => script.Shortcut('x', Layouts.Us) },
        { "Shift+Delete, a cut", script => script.Press(KeyKind.Delete, ModifierState.Shift) },
        { "Ctrl+Delete", script => script.Press(KeyKind.Delete, ModifierState.Ctrl) },
        { "Ctrl+Insert, a copy", script => script.Press(KeyKind.Other, ModifierState.Ctrl) },
        { "Insert", script => script.Press(KeyKind.Other) },
        { "Space", script => script.Press(KeyKind.Space) },
        { "Enter", script => script.Press(KeyKind.Enter) },
        { "Escape", script => script.Press(KeyKind.Escape) },
        { "Ctrl+Shift+V", script => script.Shortcut('v', Layouts.Us, ModifierState.Ctrl | ModifierState.Shift) },
        { "Ctrl+C", script => script.Shortcut('c', Layouts.Us) },
        { "a paste by mouse", script => script.Click() },
        { "foreign input", script => script.ForeignInput() },
    };

    [Theory]
    [MemberData(nameof(WhatIsNoDeletion))]
    public void AnotherInput_RecordsNothing_NorDoesADeleteRightAfterIt(string what, Func<KeystrokeScript, KeystrokeScript> input)
    {
        _ = what;
        FakePlatform platform = On(input(Corrected().Select(0, 6).Wait(Settled)).Press(KeyKind.Delete));

        Run(platform);

        Assert.Empty(_userData.Exceptions);
    }

    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>> WhatComesBetween => new()
    {
        { "a letter typed", script => script.Type("я", Layouts.Russian) },
        { "a Space typed", script => script.Press(KeyKind.Space) },
        { "another focus, and back", script => script.Focus(FocusSnapshots.OtherTextField).Focus(FocusSnapshots.TextField) },
        { "a focus not classified, and back", script => script.Focus(default).Focus(FocusSnapshots.TextField) },
        { "foreign input", script => script.ForeignInput() },
        { "Ctrl+Z", script => script.Shortcut('z', Layouts.Us) },
        { "Alt+arrow", script => script.Press(KeyKind.Navigation, ModifierState.Alt) },
        { "a selection's conversion", script => script.PressHotkey(Hotkey.ConvertSelection) },
        { "a pause", script => script.PressHotkey(Hotkey.Pause) },
    };

    [Theory]
    [MemberData(nameof(WhatComesBetween))]
    public void SomethingElseSinceTheCorrection_RecordsNothing(string what, Func<KeystrokeScript, KeystrokeScript> between)
    {
        _ = what;
        FakePlatform platform = On(between(Corrected()).Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Fact]
    public void AManualConversionSinceTheCorrection_RecordsNothing()
    {
        // Back to ghbdtn and to привет again, by the user: only the conversion itself reads the selection.
        KeystrokeScript script = Corrected();
        for (int i = 0; i < 4; i++)
        {
            _ = script.Press(KeyKind.RightCtrl);
        }

        FakePlatform platform = On(script.Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(1, selection.Reads);
    }

    [Fact]
    public void TheUsersLayoutSwitch_IsNothingTyped()
    {
        FakePlatform platform = On(Corrected().SwitchLayout(Layouts.Us.Id).Select(0, 7).Wait(Settled).Type("g", Layouts.Us));

        Run(platform);

        Assert.Single(_userData.Exceptions);
    }

    [Fact]
    public void AnUndoneCorrection_RecordsNothing_WhenItsAsTypedTextOrItsWordIsDeleted()
    {
        FakePlatform platform = On(Corrected().Press(KeyKind.Backspace).Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Theory]
    [InlineData('\n')]
    [InlineData('\t')]
    public void ACorrectionEndedByEnterOrTab_IsNotFollowed(char boundary)
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn" + boundary, Layouts.Us).Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    // The reading: in time, and after the last input that could change the selection.

    [Fact]
    public void ADeletionBeforeTheSelectionSettled_RecordsNothing()
    {
        FakePlatform platform = On(Corrected().Select(0, 6).Wait(90).Press(KeyKind.Delete).Wait(Settled));

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Theory]
    [InlineData(20)] // Read, but after the key.
    [InlineData(40)] // Past its deadline.
    public void ALateReading_RecordsNothing(int delayMs)
    {
        FakePlatform platform = On(Corrected().Select(0, 6).Wait(105).Press(KeyKind.Delete).Wait(Settled));
        platform.Selection.Delay = TimeSpan.FromMilliseconds(delayMs);

        Run(platform);

        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void ASelectionExtendedAfterItWasRead_RecordsNothing()
    {
        // The word was read; Shift+arrow then takes in the word before it, and Delete comes before that is read.
        FakePlatform platform = On(
            Corrected().Select(4, 6).Wait(Settled).Press(KeyKind.Navigation, ModifierState.Shift).SurfaceSelects(0, 10).Wait(20).Press(KeyKind.Delete),
            surface: "как ");

        Run(platform);

        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void WhileTheMouseButtonIsDown_NothingIsRead()
    {
        // A double click selects the word; the user, the button still down, drags on.
        FakePlatform platform = On(Corrected().Click().MouseDown().SurfaceSelects(0, 6).Wait(300).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Fact]
    public void ADoubleClick_IsReadOnce_AfterItsLastRelease()
    {
        FakePlatform platform = On(Corrected().Click().Wait(80).Select(0, 7).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform);

        Assert.Single(_userData.Exceptions);
        Assert.Equal(1, selection.Reads);
    }

    [Fact]
    public void AFieldWhoseSelectionCannotBeRead_IsNeverAsked()
    {
        FakePlatform platform = On(
            Corrected().Select(0, 6).Wait(Settled).Press(KeyKind.Delete), focus: FocusSnapshots.TextField with { CanReadSelection = false });

        SpySelection selection = Run(platform);

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Fact]
    public void AReadingThatGivesNothing_RecordsNothing()
    {
        FakePlatform platform = On(Corrected().Select(0, 6).Wait(Settled).Press(KeyKind.Delete));
        platform.Selection.CanReadSelection = false;

        SpySelection selection = Run(platform);

        Assert.Empty(_userData.Exceptions);
        Assert.Equal(1, selection.Reads);
    }

    [Fact]
    public void ASettlingOverWithAnInputBeforeIt_IsNotRead()
    {
        // The time of the first Shift+arrow's settling runs out while the second one waits to be handled: the application has
        // not shown the longer selection yet, and what is read then is the word alone.
        FakePlatform platform = On(
            Corrected().Press(KeyKind.Navigation, ModifierState.Shift).SurfaceSelects(0, 6).Press(KeyKind.Navigation, ModifierState.Shift)
                .Wait(10).Press(KeyKind.Delete));
        int presses = 0;
        var keyboard = new AfterEvent(platform.Keyboard, inputEvent =>
        {
            if (inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Navigation, Direction: KeyDirection.Down } } && ++presses == 2)
            {
                platform.Time.Advance(TimeSpan.FromMilliseconds(100));
            }
        });

        SpySelection selection = Run(platform, keyboard: keyboard);

        Assert.Equal(2, presses);
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Fact]
    public void AFaultOfTheReading_EndsTheFollowing()
    {
        FakePlatform platform = On(Corrected().Select(0, 6).Wait(Settled).Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform, firstReadFails: true);

        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.InternalError));
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(1, selection.Reads);
    }

    // Which key it is.

    [Theory]
    [InlineData(KeyKind.Delete, 0xE053, ModifierState.None, true)]
    [InlineData(KeyKind.Delete, 0xE053, ModifierState.CapsLock, true)]
    [InlineData(KeyKind.Printable, 0x002F, ModifierState.Ctrl | ModifierState.CapsLock, true)]
    [InlineData(KeyKind.Printable, 0x002F, ModifierState.CapsLock, true)]
    [InlineData(KeyKind.Printable, 0x002F, ModifierState.Ctrl | ModifierState.Alt, false)]
    [InlineData(KeyKind.Printable, 0x002F, ModifierState.Win, false)]
    [InlineData(KeyKind.Other, 0xE052, ModifierState.Shift | ModifierState.CapsLock, true)]
    [InlineData(KeyKind.Other, 0x0052, ModifierState.Shift, false)]
    public void AKey_DeletesTheSelection_WhateverCapsLockIs(KeyKind kind, ushort code, ModifierState modifiers, bool deletes)
    {
        var key = new Keystroke(ScanCode.FromValue(code), kind, modifiers, KeyDirection.Down, TimestampMs: 0);

        Assert.Equal(deletes, SelectionKeys.Deletes(key, Layouts.Russian.Map));
    }

    [Fact]
    public void WithoutAnInstalledLayout_NoLetterKeyIsCertain()
    {
        var v = new Keystroke(new ScanCode(0x2F, IsExtended: false), KeyKind.Printable, ModifierState.Ctrl, KeyDirection.Down, TimestampMs: 0);

        Assert.True(SelectionKeys.Deletes(v, Layouts.Us.Map));
        Assert.False(SelectionKeys.Deletes(v, layout: null));
        Assert.False(SelectionKeys.Deletes(v with { Modifiers = ModifierState.None }, layout: null));
    }

    [Fact]
    public void InALayoutThatMovesTheLetters_TheKeyOfItsOwnV_Pastes()
    {
        // The key of US's . types v on Dvorak, and US's V key types k there: Ctrl+K pastes nothing.
        FakePlatform pasted = On(Corrected().SwitchLayout(_dvorak.Id).Select(0, 6).Wait(Settled).Shortcut('v', _dvorak), installed: [Layouts.Us, Layouts.Russian, _dvorak]);
        FakePlatform other = On(Corrected().SwitchLayout(_dvorak.Id).Select(0, 6).Wait(Settled).Shortcut('k', _dvorak), installed: [Layouts.Us, Layouts.Russian, _dvorak]);

        Run(other);
        Assert.Empty(_userData.Exceptions);

        Run(pasted);
        Assert.Single(_userData.Exceptions);
    }

    [Fact]
    public void ADeadKey_TypesNothingYet_AndRecordsNothing()
    {
        LayoutInfo dead = Layouts.UsWithADeadApostrophe;
        FakePlatform platform = On(
            Corrected().SwitchLayout(dead.Id).Select(0, 6).Wait(Settled).Type("'", Layouts.Us), installed: [Layouts.Us, Layouts.Russian, dead]);

        Run(platform);

        Assert.Empty(_userData.Exceptions);
    }

    // Which correction it is.

    [Fact]
    public void ATextOfTwoLanguages_IsForbiddenInBothDirections()
    {
        FakePlatform platform = On(
            new KeystrokeScript().Type("nfr ", Layouts.Us).Select(0, 3).Wait(Settled).Press(KeyKind.Delete), installed: [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Run(platform, lexicons: new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["hello"])));

        Assert.Equal([("en", "ru"), ("en", "uk")], _userData.Exceptions.Select(exception => (exception.From, exception.To)).Order());
    }

    [Fact]
    public void ATypoCorrection_RecordsItsTypoException()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("пирвет ", Layouts.Russian).Select(0, 6).Wait(Settled).Press(KeyKind.Delete), current: Layouts.Russian);

        Run(platform, _on with { TypoMode = TypoMode.Auto });

        Assert.Equal(("ru", "пирвет", TypoExceptionSource.Undo), Assert.Single(_userData.TypoExceptions));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void ACombinedCorrection_RecordsItsLayoutExceptionsOnly()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("gbhdtn ", Layouts.Us).Select(0, 6).Wait(Settled).Press(KeyKind.Delete));

        Run(platform, _on with { TypoMode = TypoMode.Auto });

        Assert.Equal(("en", "ru"), (Assert.Single(_userData.Exceptions).From, _userData.Exceptions[0].To));
        Assert.Empty(_userData.TypoExceptions);
    }

    [Theory]
    [InlineData(0, 7)]
    [InlineData(3, 4)]
    public void ARetroactivePair_IsSeveralWords_AndRecordsNothing(int start, int length)
    {
        FakePlatform platform = On(new KeystrokeScript().Type("yt ,ele ", Layouts.Us).Select(start, length).Wait(Settled).Press(KeyKind.Delete));

        SpySelection selection = Run(platform, _on with { RetroactivePairCorrection = true });

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(0, selection.Reads);
    }

    [Fact]
    public void OnlyTheLastCorrectionsWord_IsFollowed()
    {
        FakePlatform platform = On(
            Corrected().SwitchLayout(Layouts.Us.Id).Type(",ele ", Layouts.Us).Select(0, 6).Wait(Settled).Select(7, 4).Wait(Settled).Press(KeyKind.Delete));

        Run(platform);

        Assert.Equal(KeySequenceForms.Of(KeysOf(",ele")), KeySequenceForms.Of(Assert.Single(_userData.Exceptions).Keys));
    }

    /// <summary>A layout built here: US with the letters of the keys of v and . moved as on Dvorak.</summary>
    private static readonly LayoutInfo _dvorak = new(
        new LayoutId("test:en-dvorak"),
        "en",
        new LayoutMap(Layouts.Us.Map.Entries.Select(entry => entry with { Text = entry.Text switch { "v" => "k", "k" => "t", "." => "v", _ => entry.Text } })));

    private static KeystrokeScript Corrected() => new KeystrokeScript().Type("ghbdtn ", Layouts.Us);

    private static Keystroke[] KeysOf(string text) =>
        [.. new KeystrokeScript().Type(text, Layouts.Us).Keystrokes.Where(key => key is { Kind: KeyKind.Printable, Direction: KeyDirection.Down })];

    private static FakePlatform On(
        KeystrokeScript script, string surface = "", FocusSnapshot? focus = null, LayoutInfo[]? installed = null, LayoutInfo? current = null)
    {
        var platform = new FakePlatform(installed ?? [Layouts.Us, Layouts.Russian], (current ?? Layouts.Us).Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        platform.Keyboard.SetHotkeys(
        [
            new(Hotkey.Pause, new KeyChord(ModifierState.Ctrl, new ScanCode(0x26, IsExtended: false))),
            new(Hotkey.ConvertSelection, new KeyChord(ModifierState.Ctrl, new ScanCode(0x24, IsExtended: false))),
        ]);
        return platform;
    }

    /// <summary>Runs an engine with the rule on, unless the settings given say otherwise, until the script has played.</summary>
    private SpySelection Run(FakePlatform platform, EngineSettings? settings = null, TestLexicons? lexicons = null, IKeyboardSource? keyboard = null, bool firstReadFails = false)
    {
        var selection = new SpySelection(platform.Selection) { FirstReadFails = firstReadFails };
        EngineThread.RunUntilStopped(new Engine(
            keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            selection,
            platform.Clipboard,
            lexicons ?? new TestLexicons(("ru", ["привет", "не", "буду"]), ("en", ["hello"])),
            _userData,
            TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings ?? _on));
        return selection;
    }

    /// <summary>The platform's selection reader, its reads counted.</summary>
    private sealed class SpySelection(ISelectionReader inner) : ISelectionReader
    {
        internal int Reads { get; private set; }

        internal bool FirstReadFails { get; init; }

        public Task<string?> GetSelectionAsync(TimeSpan timeout)
        {
            Reads++;
            return FirstReadFails && Reads == 1 ? throw new InvalidOperationException("The reading fails.") : inner.GetSelectionAsync(timeout);
        }
    }

    /// <summary>The platform's keyboard source; runs an action once the engine has taken each event and before it handles it.</summary>
    private sealed class AfterEvent(IKeyboardSource inner, Action<InputEvent> taken) : IKeyboardSource
    {
        public IAsyncEnumerable<InputEvent> Events => Deliver();

        public void SetArming(GateArming arming) => inner.SetArming(arming);

        public void OpenGate(GateRelease release) => inner.OpenGate(release);

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);

        private async IAsyncEnumerable<InputEvent> Deliver()
        {
            await foreach (InputEvent inputEvent in inner.Events)
            {
                yield return inputEvent;
                taken(inputEvent);
            }
        }
    }
}
