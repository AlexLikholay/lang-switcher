using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// What the user meets of typo correction in the engine (ADR-0035, ARCHITECTURE §5.7 steps 5–8, ticket 085), on the fake
/// platform: the typo modes, the typo hint and its lifetime (<see cref="Engine.TypoHintChanged"/>), ignored hints, the
/// accept typo fix command and hotkey, the conversion cycle's typo texts, and the undo, journal and "never like this" of
/// typo corrections. US and Russian are installed, Russian current, en and ru enabled; the lexicon is {ru: привет, мир;
/// en: hello}, every word of one class, the character model telling no word from another; every set the lowest, so that
/// <c>пирвет</c> (привет with и and р swapped) meets every typo set.
/// </summary>
public sealed class TypoHintTests
{
    private static readonly ThresholdSet _lowest = new(double.Epsilon, double.Epsilon);
    private static readonly KeyChord _ctrlH = new(ModifierState.Ctrl, new ScanCode(0x23, IsExtended: false));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();
    private readonly List<TypoHint?> _hints = [];

    private static TestLexicons Lexicons => new(("ru", ["привет", "мир"]), ("en", ["hello"]));

    private static TypoHint Privet => new("пирвет", "привет", "ru");

    // The modes on `пирвет␣` (acceptance criterion 1).

    [Fact]
    public void Off_ShowsNothing_AndTheCycleHasNoTypoText()
    {
        FakePlatform platform = Run(TypoMode.Off, Typed("пирвет ").Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl));

        Assert.Empty(_hints);

        // The cycle's first text is the US rendering, the only layout text; no typo text comes before it.
        Assert.Equal("gbhdtn ", platform.Surface.Text);
    }

    [Fact]
    public void Hotkey_ShowsNoHint_AndTheCycleGivesTheTypoText()
    {
        FakePlatform platform = Run(TypoMode.Hotkey, Typed("пирвет ").Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl));

        Assert.Empty(_hints);
        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void Hint_ShowsAHint_AndTheAcceptHotkeyTypesIt()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет ").PressHotkey(Hotkey.AcceptTypoFix));

        Assert.Equal([Privet, null], _hints);
        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(TypoDiagnostic.Hint));
    }

    [Fact]
    public void Auto_Corrects_AndShowsNoHint()
    {
        FakePlatform platform = Run(TypoMode.Auto, Typed("пирвет "));

        Assert.Empty(_hints);
        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void Hint_TheManualConversionHotkey_TypesTheHintsTextFirst()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет ").Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl));

        Assert.Equal([Privet, null], _hints);
        Assert.Equal("привет ", platform.Surface.Text);
    }

    // The hint's lifetime (acceptance criterion 2).

    [Fact]
    public void TheHint_EndsOnTheNextTokensFirstKey()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет м"));

        Assert.Equal([Privet, null], _hints);
        Assert.Equal("пирвет м", platform.Surface.Text);
    }

    public static TheoryData<string> Resets => ["click", "focus", "backspace", "foreign", "layout"];

    [Theory]
    [MemberData(nameof(Resets))]
    public void TheHint_EndsOnABufferResetTrigger_OrABackspaceIntoItsWord(string reset)
    {
        KeystrokeScript script = Typed("пирвет ");
        script = reset switch
        {
            "click" => script.Click(),
            "focus" => script.Focus(FocusSnapshots.OtherTextField),
            "backspace" => script.Press(KeyKind.Backspace),
            "foreign" => script.ForeignInput(),
            _ => script.SwitchLayout(Layouts.Us.Id),
        };

        _ = Run(TypoMode.Hint, script.PressHotkey(Hotkey.AcceptTypoFix));

        // The hint ended, so the accept hotkey after it finds none.
        Assert.Equal([Privet, null], _hints);
        Assert.Empty(_userData.TypoExceptions);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    [Theory]
    [InlineData(KeyKind.Enter)]
    [InlineData(KeyKind.Tab)]
    public void AfterEnterOrTab_NoHintIsRaised(KeyKind boundary)
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет").Press(boundary).PressHotkey(Hotkey.AcceptTypoFix));

        Assert.Empty(_hints);
        Assert.StartsWith("пирвет", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AModifierPress_AndAHotkey_DoNotEndTheHint()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет ").Press(KeyKind.LeftShift).PressHotkey(Hotkey.AddLastWord).PressHotkey(Hotkey.AcceptTypoFix));

        Assert.Equal([Privet, null], _hints);
        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void APause_EndsTheHint_AndAPausedEngineShowsNone()
    {
        _ = Run(TypoMode.Hint, Typed("пирвет ").PressHotkey(Hotkey.Pause).Type("пирвет ", Layouts.Russian));

        Assert.Equal([Privet, null], _hints);
    }

    [Fact]
    public void NoHint_WhereThePasswordStatusIsUnknown_EvenWhereTheProfileAllowsIt()
    {
        // Acceptance criterion 6: no hint and no typo text in the cycle.
        AppProfiles allow = AppProfiles.WithUserOverrides(
            """{ "format": 1, "profiles": [{ "processes": ["editor.exe"], "passwordUnknown": "allow" }] }""", _diagnostics);
        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Hint, Profiles = allow },
            Typed("пирвет ").Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl),
            FocusSnapshots.UnknownField);

        Assert.Empty(_hints);
        Assert.Equal("gbhdtn ", platform.Surface.Text);
    }

    [Fact]
    public void TheHint_PrintsNoText()
    {
        Assert.DoesNotContain("пирвет", Privet.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("привет", Privet.ToString(), StringComparison.Ordinal);
    }

    // Ignored hints (acceptance criterion 3).

    [Fact]
    public void ThreeIgnoredHintsOfOneWord_RecordOneTypoException_AndNoHintFollows()
    {
        _ = Run(TypoMode.Hint, Typed("пирвет мир пирвет мир пирвет мир пирвет мир"));

        Assert.Equal([Privet, null, Privet, null, Privet, null], _hints);
        Assert.Equal(("ru", "пирвет", TypoExceptionSource.Ignored), Assert.Single(_userData.TypoExceptions));
    }

    [Fact]
    public void AHintEndedOtherwise_IsNotIgnored()
    {
        _ = Run(TypoMode.Hint, Typed("пирвет мир пирвет ").Click().Type("пирвет ", Layouts.Russian).PressHotkey(Hotkey.AcceptTypoFix).Type("мир", Layouts.Russian));

        Assert.Empty(_userData.TypoExceptions);
    }

    [Fact]
    public void ANewEngine_StartsTheCountersAgain()
    {
        _ = Run(TypoMode.Hint, Typed("пирвет мир пирвет мир"));
        _ = Run(TypoMode.Hint, Typed("пирвет мир"));

        Assert.Empty(_userData.TypoExceptions);
    }

    // Accept typo fix.

    [Fact]
    public void TheAcceptCommand_TypesTheHintsText_AndJournalsAManualTypoEntry()
    {
        Engine? engine = null;
        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Hint },
            Typed("пирвет "),
            beforeRun: created =>
            {
                engine = created;
                created.TypoHintChanged += (_, hint) =>
                {
                    if (hint is not null)
                    {
                        created.AcceptTypoFix();
                    }
                };
            });

        Assert.Equal("привет ", platform.Surface.Text);
        CorrectionJournalEntry entry = Assert.Single(engine!.Journal.Entries);
        Assert.Equal((CorrectionKind.Typo, true, "пирвет", "привет", "ru"), (entry.Kind, entry.IsManual, entry.AsTyped, entry.Text, entry.TargetLanguage));
        Assert.Equal(new TypoWord("ru", "пирвет"), entry.TypoException);
        Assert.Empty(_learningWords());
    }

    [Fact]
    public void TheAcceptCommand_DoesNothingWithoutAHint()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет").PressHotkey(Hotkey.AcceptTypoFix));

        Assert.Equal("пирвет", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    [Fact]
    public void TheAcceptCommand_StopsOnAVerificationMismatch()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет ").PressHotkey(Hotkey.AcceptTypoFix), surface: string.Empty, autoCorrect: text => text.EndsWith("пирвет ", StringComparison.Ordinal) ? text[..^7] + "пирвен " : text);

        Assert.DoesNotContain("привет", platform.Surface.Text, StringComparison.Ordinal);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    /// <summary>ADR-0071.</summary>
    [Fact]
    public void TheAcceptCommand_ReplacesAWordTheApplicationCapitalised()
    {
        FakePlatform platform = Run(TypoMode.Hint, Typed("пирвет ").PressHotkey(Hotkey.AcceptTypoFix), autoCorrect: text => text == "пирвет " ? "Пирвет " : text);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Fact]
    public void ACombinedHint_IsAcceptedInItsLayout()
    {
        // gbhdtn typed on US: its Russian rendering пирвет is one edit from привет.
        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Hint },
            new KeystrokeScript().Type("gbhdtn ", Layouts.Us).PressHotkey(Hotkey.AcceptTypoFix),
            current: Layouts.Us);

        Assert.Equal([new TypoHint("gbhdtn", "привет", "ru"), null], _hints);
        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    // The conversion cycle.

    [Fact]
    public void TheCycle_PutsTheTypoTextBeforeTheLayoutText_AndEndsOnTheOriginal()
    {
        FakePlatform once = Run(TypoMode.Hotkey, Typed("пирвет").Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl));
        FakePlatform twice = Run(TypoMode.Hotkey, DoubleRightCtrl(DoubleRightCtrl(Typed("пирвет"))));
        FakePlatform thrice = Run(TypoMode.Hotkey, DoubleRightCtrl(DoubleRightCtrl(DoubleRightCtrl(Typed("пирвет")))));

        Assert.Equal("привет", once.Surface.Text);
        Assert.Equal("gbhdtn", twice.Surface.Text);
        Assert.Equal("пирвет", thrice.Surface.Text);
    }

    [Fact]
    public void ATypoTextKept_TeachesNothing_AndIsJournalledAsAManualTypoEntry()
    {
        Engine? engine = null;
        _ = Run(
            new EngineSettings { TypoMode = TypoMode.Hotkey },
            DoubleRightCtrl(Typed("пирвет ")).Type("мир ", Layouts.Russian).Type("пирвет ", Layouts.Russian).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Type("мир", Layouts.Russian),
            beforeRun: created => engine = created);

        Assert.Empty(_learningWords());
        Assert.All(engine!.Journal.Entries, entry => Assert.Equal((CorrectionKind.Typo, true), (entry.Kind, entry.IsManual)));
        Assert.Equal(2, engine.Journal.Entries.Count);
    }

    [Fact]
    public void TheCycle_HasNoTypoText_UnderAProfileWithTypoOff()
    {
        AppProfiles off = AppProfiles.WithUserOverrides("""{ "format": 1, "profiles": [{ "processes": ["editor.exe"], "typo": "off" }] }""", _diagnostics);

        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Hotkey, Profiles = off },
            DoubleRightCtrl(Typed("пирвет")));

        Assert.Equal("gbhdtn", platform.Surface.Text);
    }

    [Fact]
    public void TheCycle_HasNoTypoTextForAShortWord()
    {
        // The hard rules of the typo stage hold in the cycle, the case rule aside: under 5 letters gets no typo text.
        FakePlatform platform = Run(TypoMode.Hotkey, DoubleRightCtrl(Typed("ьри")), lexicons: new TestLexicons(("ru", ["мир"]), ("en", ["hello"])));

        Assert.Equal("mhb", platform.Surface.Text);
    }

    [Fact]
    public void TheCycle_GivesATitleCaseTypoText_MidSentence()
    {
        // The case rule is the one hard rule the cycle does not apply (ADR-0035).
        FakePlatform platform = Run(TypoMode.Hotkey, DoubleRightCtrl(Typed("мир Пирвет")));

        Assert.Equal("мир Привет", platform.Surface.Text);
    }

    [Fact]
    public void TheCycle_GivesAtMostThreeTypoTexts()
    {
        // пирвет is one edit from each word: three typo texts, best first, then the layout text, then the original.
        // By class and edit (ADR-0074): 9 and 0, 10 − 2, 11 − 4, 8 − 2.
        var lexicons = new TestLexicons(("ru", ["привет", "пирует", "пирвёт", "пилвет", "пиовет"]), ("en", ["hello"]))
            .WithClass("ru", "привет", 9).WithClass("ru", "пирует", 10).WithClass("ru", "пилвет", 11).WithClass("ru", "пиовет", 8);
        string[] texts = [.. Enumerable.Range(1, 5).Select(presses =>
        {
            KeystrokeScript script = Typed("пирвет");
            for (int i = 0; i < presses; i++)
            {
                script = DoubleRightCtrl(script);
            }

            return Run(TypoMode.Hotkey, script, lexicons: lexicons).Surface.Text;
        })];

        Assert.Equal(["привет", "пирует", "пилвет", "gbhdtn", "пирвет"], texts);
    }

    // Undo, journal, "never like this" (acceptance criterion 5).

    [Fact]
    public void TheUndoOfATypoCorrection_RecordsATypoException_AndTheWordStaysAsTypedAfterIt()
    {
        Engine? engine = null;
        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Auto, UndosBeforeException = 1 },
            Typed("пирвет ").Undo().Type(" пирвет ", Layouts.Russian),
            beforeRun: created => engine = created);

        Assert.Equal("пирвет пирвет ", platform.Surface.Text);
        Assert.Equal(("ru", "пирвет", TypoExceptionSource.Undo), Assert.Single(_userData.TypoExceptions));
        Assert.Empty(_userData.Exceptions);
        Assert.Equal([CorrectionKind.Typo, CorrectionKind.Typo], engine!.Journal.Entries.Select(entry => entry.Kind));
        Assert.Empty(_hints);
    }

    [Fact]
    public void ByDefault_TheUndoOfATypoCorrection_RecordsNothing_AndTheWordIsCorrectedAgain()
    {
        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Auto }, Typed("пирвет ").Undo().Type(" пирвет ", Layouts.Russian));

        Assert.Equal("пирвет привет ", platform.Surface.Text);
        Assert.Empty(_userData.TypoExceptions);
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void TheSecondUndoOfATypoCorrection_RecordsItsTypoException_WhereTheRuleAsksForTwo()
    {
        FakePlatform platform = Run(
            new EngineSettings { TypoMode = TypoMode.Auto, UndosBeforeException = 2 },
            Typed("пирвет ").Undo().Type(" пирвет ", Layouts.Russian).Undo().Type(" пирвет ", Layouts.Russian));

        Assert.Equal("пирвет пирвет пирвет ", platform.Surface.Text);
        Assert.Equal(("ru", "пирвет", TypoExceptionSource.Undo), Assert.Single(_userData.TypoExceptions));
    }

    [Fact]
    public void TheUndoOfACombinedCorrection_RecordsLayoutExceptions_AndNoTypoException()
    {
        _ = Run(
            new EngineSettings { TypoMode = TypoMode.Auto, UndosBeforeException = 1 },
            new KeystrokeScript().Type("gbhdtn ", Layouts.Us).Undo(),
            current: Layouts.Us);

        Assert.Empty(_userData.TypoExceptions);
        Assert.Equal(("en", "ru", ExceptionSource.Undo), (_userData.Exceptions.Single().From, _userData.Exceptions.Single().To, _userData.Exceptions.Single().Source));
    }

    [Fact]
    public void TheTypoEntryOfACorrection_NamesItsTypoException()
    {
        Engine? engine = null;
        _ = Run(new EngineSettings { TypoMode = TypoMode.Auto }, Typed("пирвет, "), beforeRun: created => engine = created);

        CorrectionJournalEntry entry = Assert.Single(engine!.Journal.Entries);
        Assert.Equal(new TypoWord("ru", "пирвет"), entry.TypoException);
    }

    [Fact]
    public void NeverLikeThis_OnATypoEntry_RecordsATypoException()
    {
        CorrectionJournalEntry typo = Entry(CorrectionKind.Typo) with { TypoException = new TypoWord("ru", "пирвет") };

        _ = Run(new EngineSettings { TypoMode = TypoMode.Auto }, new KeystrokeScript(), beforeRun: engine => engine.NeverLikeThis(typo));

        Assert.Equal(("ru", "пирвет", TypoExceptionSource.Manual), Assert.Single(_userData.TypoExceptions));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void NeverLikeThis_OnACombinedEntry_RecordsATypoException()
    {
        // Decision of the user (2026-12-15): a combined entry is a typo entry; its undo's layout exceptions are not recorded.
        Keystroke[] keys = Typing.Keys(Layouts.Us, "gbhdtn");
        CorrectionJournalEntry combined = Entry(CorrectionKind.Typo) with
        {
            TypoException = new TypoWord("en", "gbhdtn"),
            UndoExceptions = [new UndoException(keys, "en", "ru")],
        };

        _ = Run(new EngineSettings { TypoMode = TypoMode.Auto }, new KeystrokeScript(), beforeRun: engine => engine.NeverLikeThis(combined));

        Assert.Equal(("en", "gbhdtn", TypoExceptionSource.Manual), Assert.Single(_userData.TypoExceptions));
        Assert.Empty(_userData.Exceptions);
    }

    [Fact]
    public void NeverLikeThis_OnALayoutEntry_RecordsItsExceptions()
    {
        Keystroke[] keys = Typing.Keys(Layouts.Us, "ghbdtn");
        CorrectionJournalEntry layout = Entry(CorrectionKind.Layout) with { UndoExceptions = [new UndoException(keys, "en", "ru")] };

        _ = Run(new EngineSettings { TypoMode = TypoMode.Auto }, new KeystrokeScript(), beforeRun: engine => engine.NeverLikeThis(layout));

        Assert.Equal(("en", "ru", ExceptionSource.Manual), (_userData.Exceptions.Single().From, _userData.Exceptions.Single().To, _userData.Exceptions.Single().Source));
        Assert.Empty(_userData.TypoExceptions);
    }

    private static CorrectionJournalEntry Entry(CorrectionKind kind) => new(
        DateTimeOffset.UnixEpoch,
        FocusSnapshots.TextField.Id,
        Layouts.Russian.Id,
        "ru",
        "ru",
        TargetLayout: null,
        LayoutSwitched: false,
        "пирвет",
        "привет",
        BoundaryKind.Space,
        [],
        IsUndo: false,
        Kind: kind);

    private static KeystrokeScript Typed(string text) => new KeystrokeScript().Type(text, Layouts.Russian);

    private static KeystrokeScript DoubleRightCtrl(KeystrokeScript script) => script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);

    private List<(string, string, UserLexiconSource)> _learningWords() => [.. _userData.AddedWords.Where(word => word.Source == UserLexiconSource.Learned)];

    private FakePlatform Run(TypoMode mode, KeystrokeScript script, string surface = "", Func<string, string>? autoCorrect = null, TestLexicons? lexicons = null) =>
        Run(new EngineSettings { TypoMode = mode }, script, surface: surface, autoCorrect: autoCorrect, lexicons: lexicons);

    /// <summary>Runs an engine on the fake platform until the script has played; the hints it raised go to <see cref="_hints"/>.</summary>
    private FakePlatform Run(
        EngineSettings settings,
        KeystrokeScript script,
        FocusSnapshot? focus = null,
        LayoutInfo? current = null,
        Action<Engine>? beforeRun = null,
        string surface = "",
        Func<string, string>? autoCorrect = null,
        TestLexicons? lexicons = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], (current ?? Layouts.Russian).Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        platform.Keyboard.SetHotkeys(
        [
            new(Hotkey.AcceptTypoFix, _ctrlH),
            new(Hotkey.Pause, new KeyChord(ModifierState.Ctrl, new ScanCode(0x26, IsExtended: false))),
            new(Hotkey.AddLastWord, new KeyChord(ModifierState.Ctrl, new ScanCode(0x24, IsExtended: false))),
        ]);
        if (autoCorrect is not null)
        {
            platform.Surface.AutoCorrect = autoCorrect;
        }

        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Lexicons,
            _userData,
            new HashSet<string>(["en", "ru"], StringComparer.Ordinal),
            TestThresholds.WithTypo(new TypoThresholdSets(_lowest, _lowest, _lowest)),
            _diagnostics,
            platform.Time,
            settings);
        engine.TypoHintChanged += (_, hint) => _hints.Add(hint);
        beforeRun?.Invoke(engine);
        _ = EngineThread.RunUntilStopped(engine);
        return platform;
    }
}
