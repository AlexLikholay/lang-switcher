using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The correction flow of ticket 026 on the fake platform (ARCHITECTURE §5.5): verify → inject → switch → replay, with the
/// correction journal, the engine's own gate arming, fail-open handling of faults and the content-free counters. Unlike
/// <see cref="EngineOnTheFakePlatformTests"/>, no test arms the gate: the engine publishes its arming from the focus it
/// follows. The engine decides with the golden lexicon {ru: привет, как, en: hello} and the lowest thresholds unless a test
/// says otherwise, on the fake platform's clock, and reports to a recording sink.
/// </summary>
public sealed class CorrectionFlowTests
{
    private static readonly TimeSpan _watchdog = TimeSpan.FromMilliseconds(150);

    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    /// <summary>
    /// The golden lexicon with words of class 3, so that a context history of the other language (a prior of up to 1,
    /// ticket 025) does not outweigh them: for tests that correct in both directions.
    /// </summary>
    private static TestLexicons BothWays => Golden.WithClass("ru", "привет", 3).WithClass("en", "hello", 3);

    private readonly RecordingDiagnostics _diagnostics = new();

    [Fact]
    public void GhbdtnAndSpace_BecomesPrivetAndSpace_AndRfrTypedDuringTheHold_IsRenderedUnderRussian()
    {
        // The switch takes 5 ms of fake time, so rfr is typed while the gate holds the Space: held, then replayed under
        // Russian, where it types как; the second Space is a closing of its own, and как is a word of Russian.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn rfr ", Layouts.Us), Layouts.Us);
        platform.Layouts.SwitchLatency = TimeSpan.FromMilliseconds(5);

        Engine engine = Run(platform);

        Assert.Equal("привет как ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Single(_diagnostics.DurationsOf(EngineMetric.Verification));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Veto));
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal(
            new CorrectionJournalEntry(
                entry.At,
                FocusSnapshots.TextField.Id,
                Layouts.Us.Id,
                "en",
                "ru",
                Layouts.Russian.Id,
                LayoutSwitched: true,
                "ghbdtn",
                "привет",
                BoundaryKind.Space,
                entry.UndoExceptions,
                IsUndo: false,
                Label: entry.Label),
            entry);
    }

    [Fact]
    public void WhenTheApplicationCorrectedTheTextItself_VerificationMismatches_AndTheTextIsLeftAsItIs()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);
        platform.Surface.AutoCorrect = text => text.EndsWith("ghbdtn", StringComparison.Ordinal) ? text[..^1] + "N" : text;

        Engine engine = Run(platform);

        Assert.Equal("ghbdtN ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Injection));
        Assert.Empty(engine.Journal.Entries);
    }

    /// <summary>ADR-0071: Word capitalises a sentence's first word at a comma key, and types another apostrophe for a <c>'</c>.</summary>
    [Theory]
    [InlineData("cgfcb,j ", "cgfcb,", "Cgfcb,", "спасибо ")]
    [InlineData("gj'njve ", "gj'", "gj\u2019", "поэтому ")]
    public void AWordTheApplicationCapitalised_OrWhoseApostropheItChanged_IsCorrected(string typed, string from, string to, string expected)
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(typed, Layouts.Us), Layouts.Us);
        platform.Surface.AutoCorrect = text => text == from ? to : text;

        Run(platform, new TestLexicons(("ru", ["спасибо", "поэтому", "это"]), ("en", ["hello"])));

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    /// <summary>ADR-0071: Word types an opening quote for a <c>'</c> that starts a word, as in a pair with <c>это</c>.</summary>
    [Fact]
    public void APair_WhoseLeadingApostropheTheApplicationChanged_IsCorrected()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("'nj ghbdtn ", Layouts.Us), Layouts.Us);
        platform.Surface.AutoCorrect = text => text == "'" ? "\u2018" : text;

        Run(platform, new TestLexicons(("ru", ["это", "привет"]), ("en", ["hello"])), settings: new EngineSettings { RetroactivePairCorrection = true });

        Assert.Equal("это привет ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    /// <summary>ADR-0045 holds for a text the application changed as well.</summary>
    [Fact]
    public void ACapitalisedWord_JoinedToOtherText_IsLeftAsItIs()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);
        platform.Surface.AutoCorrect = text => text == "ghbdtn" ? "xGhbdtn" : text;

        Run(platform);

        Assert.Equal("xGhbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Fact]
    public void AMismatchedCorrection_RecordsNoLanguageInTheContextHistory()
    {
        // As in EngineOnTheFakePlatformTests.ACorrection_RecordsItsTargetLanguage, but the application corrects lzre.
        // itself: дякую is never typed, so no Ukrainian label tells привыт from привіт, which tie.
        FakePlatform platform = OnTextField(
            new KeystrokeScript().Type("lzre. ", Layouts.Us).Type("ghbdsn ", Layouts.Us), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);
        platform.Surface.AutoCorrect = text => text.EndsWith("lzre.", StringComparison.Ordinal) ? text[..^1] + "!" : text;

        Run(
            platform,
            new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт", "дякую"])),
            TestThresholds.Uniform(new ThresholdSet(double.Epsilon, 4)));

        Assert.Equal("lzre! ghbdsn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Ambiguous));
    }

    [Theory]
    [InlineData(false, 31)]
    [InlineData(true, 0)]
    public void WhereVerificationCannotTell_AConversionOnTheVerifiedSet_IsAborted(bool noTextAccess, int delayMs)
    {
        // The focus says its text can be read, so the verified set decides; the verifier then cannot read it, or answers
        // after the 30 ms timeout.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);
        platform.Verifier.CanReadText = !noTextAccess;
        platform.Verifier.Delay = TimeSpan.FromMilliseconds(delayMs);

        Engine engine = Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
        Assert.Empty(engine.Journal.Entries);
    }

    [Fact]
    public void WhereVerificationCannotTell_AConversionOnTheUnverifiedSet_GoesOn()
    {
        // A word in ALL CAPS is decided with the unverified set though the focus lets its text be read (ADR-0023). The
        // Space before it proves where it stands (ADR-0045).
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(" GHBDTN ", Layouts.Us), Layouts.Us);
        platform.Verifier.Delay = TimeSpan.FromMilliseconds(31);

        Engine engine = Run(platform, new TestLexicons(("ru", ["ПРИВЕТ"]), ("en", ["hello"])));

        Assert.Equal(" ПРИВЕТ ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal([TimeSpan.FromMilliseconds(30)], _diagnostics.DurationsOf(EngineMetric.Verification));
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void AMismatch_AbortsAConversionOnTheUnverifiedSet_Too()
    {
        // GHBDTN in ALL CAPS is decided with the unverified set; the application corrected it, and verification says so.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("GHBDTN ", Layouts.Us), Layouts.Us);
        platform.Surface.AutoCorrect = text => text.EndsWith("GHBDTN", StringComparison.Ordinal) ? text[..^1] + "n" : text;

        Engine engine = Run(platform, new TestLexicons(("ru", ["ПРИВЕТ"]), ("en", ["hello"])));

        Assert.Equal("GHBDTn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
        Assert.Empty(engine.Journal.Entries);
    }

    [Fact]
    public void WhereTheFocusCannotReadItsText_TheVerifierIsNotAsked_AndTheUnverifiedSetsConversionGoesOn()
    {
        // Were it asked, the verifier would take 100 ms and answer after the 30 ms timeout. The Space before the word
        // proves where it stands (ADR-0045).
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(" ghbdtn ", Layouts.Us), Layouts.Us, focus: FocusSnapshots.UnreadableTextField);
        platform.Verifier.Delay = TimeSpan.FromMilliseconds(100);

        Engine engine = Run(platform);

        Assert.Equal(" привет ", platform.Surface.Text);
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Verification));
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void WhenTheSwitchIsNotConfirmed_TheTextStaysCorrected_AndTheHeldKeysAreReplayedAfterTheTimeout()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn rfr", Layouts.Us), Layouts.Us);
        platform.Layouts.RefusesSwitches = true;

        Engine engine = Run(platform);

        // rfr was held during the 50 ms the engine waited, then replayed under US, which the target kept.
        Assert.Equal("привет rfr", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal([TimeSpan.FromMilliseconds(50)], _diagnostics.DurationsOf(EngineMetric.LayoutSwitch));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.SwitchUnconfirmed));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal(Layouts.Russian.Id, entry.TargetLayout);
        Assert.False(entry.LayoutSwitched);
    }

    [Fact]
    public void AfterACorrectionWhoseSwitchIsNotConfirmed_TheTokensTypedAfterTheUsersSwitches_AreDecidedInTheLayoutsTheyWereTypedIn()
    {
        // Ticket 057: in Russian text the user switches to US for ghbdtn, back to Russian for как, and to US for hello. While
        // the engine waits 50 ms for its unconfirmed switch, the gate holds everything after ghbdtn's Space, the user's
        // switches included (on Windows the switch hotkey is keys the gate holds): как is typed and decided in Russian, a
        // word of it, and hello in US.
        FakePlatform platform = OnTextField(
            new KeystrokeScript()
                .SwitchLayout(Layouts.Us.Id)
                .Type("ghbdtn ", Layouts.Us)
                .SwitchLayout(Layouts.Russian.Id)
                .Type("как ", Layouts.Russian)
                .SwitchLayout(Layouts.Us.Id)
                .Type("hello ", Layouts.Us),
            Layouts.Russian);
        platform.Layouts.RefusesSwitches = true;

        Engine engine = Run(platform);

        Assert.Equal("привет как hello ", platform.Surface.Text);
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal("ghbdtn", entry.AsTyped);
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.Veto));
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void WhenTheWatchdogOpenedTheGateBeforeTheInjection_NothingIsInjected_GateTimeout()
    {
        // 150 ms pass while the engine decides: the watchdog replays the Space, and the plan's epoch is stale. The focus
        // cannot read its text, so no verification sees the Space first.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type(" ghbdtn ", Layouts.Us), Layouts.Us, focus: FocusSnapshots.UnreadableTextField);

        Engine engine = Run(platform, SlowOnce(platform));

        Assert.Equal(" ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.GateTimeout));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(engine.Journal.Entries);
    }

    [Fact]
    public void WhenTheWatchdogOpenedTheGateBeforeVerification_VerificationMismatches()
    {
        // The watchdog's replay of the Space reaches the text before the verifier reads it: the text no longer ends with
        // the as-typed text, so nothing is injected either.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Engine engine = Run(platform, SlowOnce(platform));

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
        Assert.Empty(_diagnostics.DurationsOf(EngineMetric.Injection));
        Assert.Empty(engine.Journal.Entries);
    }

    [Fact]
    public void AFaultWhileScoring_OpensTheGate_KeepsTheTyping_AndTheEngineGoesOn()
    {
        // The first decision throws. The engine opens the gate at once, so fake time never reaches the watchdog; the
        // token after the fault is incomplete, and the one after it is converted.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ghbdtn ghbdtn ", Layouts.Us), Layouts.Us);
        TestLexicons lexicons = Golden;
        lexicons.FaultsWhileScoring = 1;
        DateTimeOffset start = platform.Time.GetUtcNow();

        Engine engine = Run(platform, lexicons);

        Assert.Equal("ghbdtn ghbdtn привет ", platform.Surface.Text);
        Assert.True(platform.Time.GetUtcNow() - start < _watchdog);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.InternalError));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Incomplete));
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void TheJournal_KeepsExactlyTheLast20Corrections()
    {
        // 21 corrections, each switching the layout for the next one: ghbdtn on US, руддщ on Russian, and so on.
        var script = new KeystrokeScript();
        for (int i = 0; i < 21; i++)
        {
            script = i % 2 == 0 ? script.Type("ghbdtn ", Layouts.Us) : script.Type("руддщ ", Layouts.Russian);
        }

        FakePlatform platform = OnTextField(script, Layouts.Us);

        Engine engine = Run(platform, BothWays, settings: new EngineSettings { JournalSize = 20 });

        Assert.Equal(21, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(20, engine.Journal.Entries.Count);

        // The first correction (ghbdtn) is gone; the journal starts with the second, руддщ, and ends with the last, ghbdtn.
        Assert.Equal(["руддщ", "ghbdtn"], [engine.Journal.Entries[0].AsTyped, engine.Journal.Entries[1].AsTyped]);
        Assert.Equal("привет", engine.Journal.Entries[^1].Text);
        Assert.True(engine.Journal.Entries.Zip(engine.Journal.Entries.Skip(1)).All(pair => pair.First.At <= pair.Second.At));
    }

    [Fact]
    public void TheEngine_ArmsTheGate_ForAClassifiedFieldThatIsNoPasswordField_AndDisarmsItWhenItStops()
    {
        // The engine arms the gate for the text field it starts in, disarms it for a field whose password status is
        // unknown, a password field and a focus that is not classified, and arms it again for the text field; the same
        // field twice publishes nothing new.
        FakePlatform platform = OnTextField(
            new KeystrokeScript()
                .Type("ghbdtn ", Layouts.Us)
                .Focus(FocusSnapshots.UnknownField).Type("руддщ ", Layouts.Russian)
                .Focus(FocusSnapshots.PasswordField).Focus(default).Focus(FocusSnapshots.UnknownField)
                .Focus(FocusSnapshots.TextField).Focus(FocusSnapshots.TextField).Type("руддщ ", Layouts.Russian),
            Layouts.Us);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        Run(platform, BothWays, keyboard: keyboard);

        // Nothing was held in the field whose password status is unknown: руддщ stayed as typed there. Each correction
        // with a Space opens an undo window (ticket 027), but undo is pending only after a first Backspace (ADR-0050).
        Assert.Equal("привет руддщ hello ", platform.Surface.Text);
        var armed = new GateArming(IsArmed: true, IsUndoPending: false);
        Assert.Equal([armed, default, armed, default], keyboard.Armings);
    }

    [Fact]
    public void ANoActionReasonAndTheTokenFiltersReasons_AreCounted()
    {
        // hello is vetoed; ghbdtn1 is blocked by the filter: its digit types no letter in Russian.
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("hello ghbdtn1 ", Layouts.Us), Layouts.Us);

        Run(platform);

        Assert.Equal("hello ghbdtn1 ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Veto));
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Filtered));
        Assert.Equal(1, _diagnostics.CountOf(TokenFilterReason.Digit));
    }

    [Fact]
    public void APlanThePlatformRefuses_LeavesTheTextAsTyped_AndIsCounted()
    {
        FakePlatform platform = OnTextField(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);
        platform.Injector.RefusesPlans = true;

        Engine engine = Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.NotInserted));
        Assert.Empty(engine.Journal.Entries);
    }

    /// <summary>Lexicons whose first lookup lets 150 ms of the platform's fake time pass: the watchdog fires during the decision.</summary>
    private static TestLexicons SlowOnce(FakePlatform platform)
    {
        bool slowed = false;
        return new TestLexicons(("ru", ["привет", "как"]), ("en", ["hello"]))
        {
            WhileLookingUp = () =>
            {
                if (!slowed)
                {
                    slowed = true;
                    platform.Time.Advance(_watchdog);
                }
            },
        };
    }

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
    /// no user data, en, ru and uk enabled, the thresholds given (the lowest by default) and the keyboard given (the
    /// platform's by default); it reports to the test's sink.
    /// </summary>
    private Engine Run(FakePlatform platform, TestLexicons? lexicons = null, Thresholds? thresholds = null, IKeyboardSource? keyboard = null, EngineSettings? settings = null)
    {
        var engine = new Engine(
            keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Golden,
            new TestUserData(),
            TestLanguages.Enabled,
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
