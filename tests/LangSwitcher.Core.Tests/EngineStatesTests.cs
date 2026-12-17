using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The engine's states and app profiles on the fake platform (ARCHITECTURE §4.2, §6, ADR-0010, ADR-0024, ticket 031;
/// decisions of 2026-12-04): what each state arms, buffers and converts, the user's pause, the password policy of the
/// profiles, a language without a pack, and the state-change events for the tray. Golden forbidden cases: the password
/// field, the field whose password status is unknown and the excluded application. The engine decides with the golden
/// lexicon {ru: привет, как, en: hello} and the lowest thresholds, with en and ru enabled unless a test says otherwise.
/// </summary>
public sealed class EngineStatesTests
{
    private static readonly HashSet<string> _enRu = new(["en", "ru"], StringComparer.Ordinal);

    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();

    [Theory]
    [InlineData("keepassxc.exe")]
    [InlineData("1password.exe")]
    [InlineData("mstsc.exe")]
    [InlineData("vmconnect.exe")]
    public void AnExcludedApplication_IsNeitherArmed_NorBuffered_NorConvertedManually(string process)
    {
        FakePlatform platform = On(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Type("ghbdtn", Layouts.Us)), FocusSnapshots.FieldOf(process));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        RecordedEngine engine = Run(platform, keyboard: keyboard);

        Assert.Equal("ghbdtn ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.All(keyboard.Armings, arming => Assert.False(arming.IsArmed));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
        Assert.Equal([EngineState.Excluded], engine.StatesRaised);
    }

    [Fact]
    public void AnElevatedWindow_IsUnsupported_NeitherArmed_NorConvertedManually()
    {
        FakePlatform platform = On(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Type("ghbdtn", Layouts.Us)), FocusSnapshots.TextField with { IsElevated = true });
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        RecordedEngine engine = Run(platform, keyboard: keyboard);

        Assert.Equal("ghbdtn ghbdtn", platform.Surface.Text);
        Assert.All(keyboard.Armings, arming => Assert.False(arming.IsArmed));
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
        Assert.Equal(EngineState.Unsupported, engine.State);
    }

    [Fact]
    public void APasswordField_IsNeitherArmed_NorConverted()
    {
        FakePlatform platform = On(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Type("ghbdtn", Layouts.Us)), FocusSnapshots.PasswordField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        RecordedEngine engine = Run(platform, keyboard: keyboard);

        Assert.Equal("ghbdtn ghbdtn", platform.Surface.Text);
        Assert.All(keyboard.Armings, arming => Assert.False(arming.IsArmed));
        Assert.Equal(EngineState.PasswordField, engine.State);
    }

    [Fact]
    public void AnUnknownPasswordStatus_IsNotArmed_AndConvertsNothing_UnderTheDefaultProfile()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.UnknownField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        RecordedEngine engine = Run(platform, keyboard: keyboard);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.All(keyboard.Armings, arming => Assert.False(arming.IsArmed));
        Assert.Equal(EngineState.Active, engine.State);
    }

    [Fact]
    public void AnUnknownPasswordStatus_IsArmed_AndConverts_WhereTheUsersProfileAllowsIt()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.UnknownField);
        AppProfiles profiles = AppProfiles.WithUserOverrides(
            """{ "format": 1, "profiles": [{ "processes": ["EDITOR.EXE"], "passwordUnknown": "allow" }] }""", _diagnostics);

        Run(platform, settings: new EngineSettings { Profiles = profiles });

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ABoundaryHeldInAnUnknownField_IsNoAction_PasswordUnknown()
    {
        // The gate armed before it learnt of the focus: the engine's own rule decides.
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.UnknownField);

        Run(platform, keyboard: new AlwaysArmedKeyboard(platform.Keyboard));

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.PasswordUnknown));
    }

    [Fact]
    public void WhilePaused_NothingIsCorrectedAutomatically_ButManualConversionWorks()
    {
        FakePlatform platform = On(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Type("ghbdtn", Layouts.Us)), FocusSnapshots.TextField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        RecordedEngine engine = Run(platform, keyboard: keyboard, beforeRun: e => e.Pause());

        // The first focus is followed when the run starts, before the pause queued ahead of every key; the end disarms again.
        Assert.Equal("ghbdtn привет", platform.Surface.Text);
        Assert.Equal([new GateArming(true, false), default, default], keyboard.Armings);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
        Assert.Equal(EngineState.Paused, engine.State);
    }

    [Fact]
    public void ABoundaryHeldWhilePaused_IsNoAction_NotActive()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.TextField);

        Run(platform, keyboard: new AlwaysArmedKeyboard(platform.Keyboard), beforeRun: e => e.Pause());

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.NotActive));
    }

    [Fact]
    public void PauseAndResume_DisarmAndArmTheGate_AndRaiseTheStateChanges_OnTheEngineThread()
    {
        // The first click pauses, the second resumes.
        FakePlatform platform = On(
            new KeystrokeScript().Click().Type("ghbdtn ", Layouts.Us).Click().Type("ghbdtn ", Layouts.Us), FocusSnapshots.TextField);
        var commands = new OnClicks(platform.Keyboard);
        var keyboard = new RecordingKeyboard(commands);

        RecordedEngine engine = Run(platform, keyboard: keyboard, beforeRun: e => commands.Actions.AddRange([e.Pause, e.Resume]));

        Assert.Equal("ghbdtn привет ", platform.Surface.Text);
        // Armed for the field, disarmed by the pause, armed by the resume, undo pending after the correction, disarmed at the end.
        Assert.Equal(
            [new GateArming(true, false), new GateArming(false, false), new GateArming(true, false), new GateArming(true, true), default],
            keyboard.Armings);
        Assert.Equal([EngineState.Paused, EngineState.Active], engine.StatesRaised);
        Assert.All(engine.StateThreads, thread => Assert.Equal(engine.EngineThreadId, thread));
        Assert.Equal(1, _diagnostics.CountOf(EngineState.Paused));
        Assert.Equal(1, _diagnostics.CountOf(EngineState.Active));
    }

    [Fact]
    public void TheStateFollowsTheFocus_AndCorrectionResumesInAnOrdinaryField()
    {
        FakePlatform platform = On(
            new KeystrokeScript()
                .Type("hello ", Layouts.Us)
                .Focus(FocusSnapshots.FieldOf("KeePassXC.exe"))
                .Type("ghbdtn ", Layouts.Us)
                .Focus(FocusSnapshots.PasswordField)
                .Focus(FocusSnapshots.OtherTextField)
                .Type("ghbdtn ", Layouts.Us),
            FocusSnapshots.TextField);

        RecordedEngine engine = Run(platform);

        Assert.Equal("hello ghbdtn привет ", platform.Surface.Text);
        Assert.Equal([EngineState.Excluded, EngineState.PasswordField, EngineState.Active], engine.StatesRaised);
        Assert.Equal(EngineState.Active, engine.State);
    }

    [Fact]
    public void AnEnabledLanguageWithoutAPack_IsDegraded_AndTheOthersStillCorrect()
    {
        // uk is enabled but has no pack; en and ru convert as before.
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.TextField, Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        RecordedEngine engine = Run(platform, enabled: TestLanguages.Enabled);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(EngineState.Degraded, engine.State);
        Assert.Equal([EngineState.Degraded], engine.StatesRaised);
    }

    [Fact]
    public void ManualConversion_ReachesALanguageWithoutAPack_AfterTheTextsThatScore()
    {
        // ghbdsn: привыт in Russian (scored, though no word), привіт in Ukrainian, which has no pack. Typo correction off, so
        // that the cycle has the layout texts alone: привыт is one edit from привет, a typo text in the other modes (ticket 085).
        FakePlatform platform = On(
            DoubleRightCtrl(DoubleRightCtrl(new KeystrokeScript().Type("ghbdsn", Layouts.Us))), FocusSnapshots.TextField, Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, settings: new EngineSettings { TypoMode = TypoMode.Off }, enabled: TestLanguages.Enabled);

        Assert.Equal("привіт", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ManualConversion_FromALanguageWithoutAPack_StillWorks()
    {
        // Typed on Ukrainian, which has no pack: no automatic decision, but double Right Ctrl converts.
        FakePlatform platform = On(
            DoubleRightCtrl(new KeystrokeScript().Type("руддщ", Layouts.Ukrainian)), FocusSnapshots.TextField, Layouts.Ukrainian, Layouts.Us, Layouts.Ukrainian);

        Run(platform, enabled: TestLanguages.Enabled);

        Assert.Equal("hello", platform.Surface.Text);
    }

    [Fact]
    public void AFaultWhileLookingUpThePacksAtTheStart_IsCounted_TheEngineIsDegraded_AndGoesOn()
    {
        // Fail-open (ADR-0016): the packs cannot be told, so the engine is Degraded; it still runs and arms the gate.
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.TextField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);
        var engine = new Engine(
            keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            new FaultingFacts(Golden),
            new TestUserData(),
            _enRu,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time);

        EngineThread.RunUntilStopped(engine);

        Assert.Equal(EngineState.Degraded, engine.State);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.InternalError));
        Assert.True(keyboard.Armings[0].IsArmed);
    }

    [Fact]
    public void UnavailableThresholds_MakeTheEngineDegraded_AndNothingIsCorrectedAutomatically()
    {
        // Ticket 090: a thresholds file that is missing or invalid leaves the app Degraded (decision of the user,
        // 2026-12-17): no score reaches Thresholds.Unavailable, and the gate is still armed, so typing goes on as typed.
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), FocusSnapshots.TextField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        RecordedEngine engine = Run(platform, keyboard: keyboard, thresholds: Thresholds.Unavailable);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(EngineState.Degraded, engine.State);
        Assert.Equal([EngineState.Degraded], engine.StatesRaised);
        Assert.True(keyboard.Armings[0].IsArmed);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.InsufficientEvidence));
    }

    [Fact]
    public void UnavailableThresholds_ShowNoTypoHint_AndCorrectNoTypo()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("пирвет ", Layouts.Russian), FocusSnapshots.TextField, Layouts.Russian, Layouts.Us, Layouts.Russian);
        var hints = new List<TypoHint?>();

        RecordedEngine engine = Run(
            platform,
            settings: new EngineSettings { TypoMode = TypoMode.Auto },
            thresholds: Thresholds.Unavailable,
            beforeRun: e => e.TypoHintChanged += (_, hint) => hints.Add(hint));

        Assert.Equal("пирвет ", platform.Surface.Text);
        Assert.Empty(hints);
        Assert.Equal(0, _diagnostics.CountOf(TypoDiagnostic.Hint));
        Assert.Equal(EngineState.Degraded, engine.State);
    }

    [Fact]
    public void UnavailableThresholds_LeaveManualConversionWorking()
    {
        FakePlatform platform = On(DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)), FocusSnapshots.TextField);

        Run(platform, thresholds: Thresholds.Unavailable);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ThresholdsUnavailable_IsOneInstance_ThatParsedThresholdsAreNot()
    {
        Assert.Same(Thresholds.Unavailable, Thresholds.Unavailable);
        Assert.True(Thresholds.Unavailable.IsUnavailable);
        Assert.False(TestThresholds.Committed.IsUnavailable);
    }

    [Fact]
    public void BeforeTheRun_TheStateIsActive_ForThePacksAreLookedUpOnTheEngineThread()
    {
        FakePlatform platform = On(new KeystrokeScript(), FocusSnapshots.TextField);

        var engine = new Engine(
            platform.Keyboard, platform.Layouts, platform.Focus, platform.Injector, platform.Verifier, Golden, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest);

        Assert.Equal(EngineState.Active, engine.State);
    }

    private static KeystrokeScript DoubleRightCtrl(KeystrokeScript script) => script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);

    /// <summary>The layouts given installed (US and Russian by default), the first given current, and the focus given published.</summary>
    private static FakePlatform On(KeystrokeScript script, FocusSnapshot focus, params LayoutInfo[] layouts)
    {
        LayoutInfo[] installed = layouts.Length == 0 ? [Layouts.Us, Layouts.Russian] : layouts[1..];
        var platform = new FakePlatform(installed, (layouts.Length == 0 ? Layouts.Us : layouts[0]).Id, script);
        platform.Focus.Publish(focus);
        return platform;
    }

    /// <summary>
    /// Runs the engine on the platform until the script has played, with the golden lexicons, no user data, the languages
    /// given enabled (en and ru by default), the lowest thresholds and the settings given; it reports to the test's sink.
    /// </summary>
    private RecordedEngine Run(
        FakePlatform platform,
        IKeyboardSource? keyboard = null,
        EngineSettings? settings = null,
        IReadOnlySet<string>? enabled = null,
        Action<Engine>? beforeRun = null,
        Thresholds? thresholds = null)
    {
        var engine = new Engine(
            keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            Golden,
            new TestUserData(),
            enabled ?? _enRu,
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings);
        var recorded = new RecordedEngine(engine);
        beforeRun?.Invoke(engine);
        recorded.EngineThreadId = EngineThread.RunUntilStopped(engine);
        return recorded;
    }

    /// <summary>An engine with the state changes it raised, and the threads it raised them on.</summary>
    private sealed class RecordedEngine
    {
        internal RecordedEngine(Engine engine)
        {
            Engine = engine;
            engine.StateChanged += (_, state) =>
            {
                StatesRaised.Add(state);
                StateThreads.Add(Environment.CurrentManagedThreadId);
            };
        }

        internal Engine Engine { get; }

        internal List<EngineState> StatesRaised { get; } = [];

        internal List<int> StateThreads { get; } = [];

        internal int EngineThreadId { get; set; }

        internal EngineState State => Engine.State;

        public static implicit operator Engine(RecordedEngine recorded) => recorded.Engine;
    }

    /// <summary>A lexicon provider whose pack facts fault once, as a pack that fails while it is read could.</summary>
    private sealed class FaultingFacts(ILexiconProvider inner) : ILexiconProvider
    {
        private bool _faulted;

        public ILanguageInfo? LanguageInfoFor(string language) =>
            _faulted ? inner.LanguageInfoFor(language) : throw Fault();

        public ILexicon? LexiconFor(string language) => inner.LexiconFor(language);

        public ICharModel? CharModelFor(string language) => inner.CharModelFor(language);

        private InvalidOperationException Fault()
        {
            _faulted = true;
            return new InvalidOperationException("A fault while reading a pack (test).");
        }
    }

    /// <summary>A keyboard source that runs the next of its actions after each click it reports: the tray's commands.</summary>
    private sealed class OnClicks(IKeyboardSource inner) : IKeyboardSource
    {
        internal List<Action> Actions { get; } = [];

        public IAsyncEnumerable<InputEvent> Events => Play();

        public void SetArming(GateArming arming) => inner.SetArming(arming);

        public void OpenGate(GateRelease release) => inner.OpenGate(release);

        public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);

        private async IAsyncEnumerable<InputEvent> Play()
        {
            int next = 0;
            await foreach (InputEvent inputEvent in inner.Events)
            {
                yield return inputEvent;
                if (inputEvent is MouseDown && next < Actions.Count)
                {
                    Actions[next++]();
                }
            }
        }
    }
}
