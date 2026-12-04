using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Replayed keystroke streams through the engine loop of ticket 014 with stub ports: each held boundary is decided on
/// the token before it; a correction is injected under the closing, the layout switched, and the gate opened without
/// the closing key; no action opens the gate with it. The golden pairs use the lexicon {ru: привет, en: hello}. The
/// focus is a classified text field that is no password field unless a test says otherwise (ticket 021).
/// </summary>
public sealed class EngineTests
{
    private static readonly TimeSpan _switchTimeout = TimeSpan.FromMilliseconds(50);

    private static TestLexicons Golden => new(("ru", ["привет"]), ("en", ["hello"]));

    [Fact]
    public void GhbdtnAndSpaceOnUs_IsCorrectedToPrivet_AndTheLayoutSwitchedToRussian()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us);

        rig.Run();

        var plan = new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn");
        Assert.Equal([(plan, new GateEpoch(1))], rig.Injector.Applied.Select(call => (call.Plan, call.HeldGate)));
        Assert.Equal([(Layouts.Russian.Id, _switchTimeout)], rig.LayoutService.Switches.Select(call => (call.Target, call.ConfirmTimeout)));
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: false, Layouts.Russian.Id)], rig.Keyboard.Releases);
    }

    [Fact]
    public void RuddshchAndSpaceOnRussian_IsCorrectedToHello_AndTheLayoutSwitchedToUs()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Russian, "руддщ"), Typing.Held(KeyKind.Space, 1)], Layouts.Russian);

        rig.Run();

        Assert.Equal([new ReplacementPlan(5, "hello", BoundaryKind.Space, Layouts.Us.Id, "руддщ")], rig.Injector.Plans);
        Assert.Equal([Layouts.Us.Id], rig.LayoutService.Switches.Select(call => call.Target));
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: false, Layouts.Us.Id)], rig.Keyboard.Releases);
    }

    [Fact]
    public void HelloAndSpaceOnUs_IsLeftAlone_AndTheSpaceReplayed()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "hello"), Typing.Held(KeyKind.Space, 1)], Layouts.Us);

        rig.Run();

        Assert.Empty(rig.Injector.Applied);
        Assert.Empty(rig.LayoutService.Switches);
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null)], rig.Keyboard.Releases);
    }

    [Fact]
    public void GhbdtnnBackspaceAndSpace_StillConverts()
    {
        var rig = new Rig(
            [.. Typing.Stream(Layouts.Us, "ghbdtnn"), .. Typing.Tap(KeyKind.Backspace), Typing.Held(KeyKind.Space, 1)], Layouts.Us);

        rig.Run();

        Assert.Equal([new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn")], rig.Injector.Plans);
    }

    [Fact]
    public void APlanThePlatformRefuses_ReplaysTheClosingKey_AndKeepsTheLayout()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us)
        {
            Injector = new StubTextInjector { Status = InjectionStatus.NotInserted },
        };

        rig.Run();

        Assert.Single(rig.Injector.Applied);
        Assert.Empty(rig.LayoutService.Switches);
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null)], rig.Keyboard.Releases);
    }

    [Theory]
    [InlineData(InjectionStatus.Applied, true)]
    [InlineData(InjectionStatus.NotInserted, false)]
    [InlineData(InjectionStatus.Partial, false)]
    public void ACorrection_RecordsItsTargetLanguage_OnlyWhereThePlatformAppliedIt(InjectionStatus status, bool recorded)
    {
        // lzre. becomes дякую, a Ukrainian word only; the switch to Ukrainian is not confirmed, so US stays. ghbdsn then
        // types привыт in Russian and привіт in Ukrainian, which tie unless the context history says Ukrainian (ticket 025).
        var rig = new Rig(
            [
                .. Typing.Stream(Layouts.Us, "lzre."), Typing.Held(KeyKind.Space, 1),
                .. Typing.Stream(Layouts.Us, "ghbdsn"), Typing.Held(KeyKind.Space, 2),
            ],
            Layouts.Us)
        {
            LayoutService = new StubLayoutService([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], Layouts.Us.Id) { ConfirmsSwitches = false },
            Injector = new StubTextInjector { Status = status },
            Lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт", "дякую"])),
        };

        rig.Run();

        var thanks = new ReplacementPlan(5, "дякую", BoundaryKind.Space, Layouts.Ukrainian.Id, "lzre.");
        ReplacementPlan[] expected = recorded ? [thanks, new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn")] : [thanks];
        Assert.Equal(expected, rig.Injector.Plans);
    }

    [Fact]
    public void ASwitchThatIsNotConfirmed_StillOpensTheGateWithoutTheClosingKey_ForNoNewLayout()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us)
        {
            LayoutService = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id) { ConfirmsSwitches = false },
        };

        rig.Run();

        Assert.Single(rig.LayoutService.Switches);
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: false, Layout: null)], rig.Keyboard.Releases);
    }

    [Fact]
    public void ATokenTypedDuringAHold_IsRenderedInTheLayoutTheCorrectionSwitchedTo()
    {
        // ghbdtn␣rfr␣ typed fast (ticket 015): rfr is replayed under Russian, where it types the word как.
        var rig = new Rig(
            [
                .. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1),
                .. Typing.Stream(Layouts.Us, "rfr"), Typing.Held(KeyKind.Space, 2),
            ],
            Layouts.Us)
        {
            Lexicons = new TestLexicons(("ru", ["привет", "как"]), ("en", ["hello"])),
        };

        rig.Run();

        Assert.Equal([new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn")], rig.Injector.Plans);
        Assert.Equal(
            [
                new GateRelease(new GateEpoch(1), ReplayClosingKey: false, Layouts.Russian.Id),
                new GateRelease(new GateEpoch(2), ReplayClosingKey: true, Layout: null),
            ],
            rig.Keyboard.Releases);
    }

    [Fact]
    public void APartlyInsertedPlan_KeepsTheLayout_RecordsNothing_AndOpensTheGateWithTheClosingKey()
    {
        // The text before the caret is unknown: no switch, no journal entry; the gate does not replay a closing key a plan
        // reached the target in place of (ticket 013), so the engine opens it as for no action.
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us)
        {
            Injector = new StubTextInjector { Status = InjectionStatus.Partial },
        };

        rig.Run();

        Assert.Empty(rig.LayoutService.Switches);
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null)], rig.Keyboard.Releases);
        Assert.Equal(1, rig.Diagnostics.CountOf(CorrectionOutcome.Partial));
        Assert.Equal(0, rig.Diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Empty(rig.Engine!.Journal.Entries);
    }

    [Fact]
    public void AFaultOfTheInjector_OpensTheGateWithTheClosingKey_AndTheEngineGoesOn()
    {
        bool failed = false;
        var rig = new Rig(
            [
                .. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1),
                .. Typing.Stream(Layouts.Us, "hello"), Typing.Held(KeyKind.Space, 2),
            ],
            Layouts.Us)
        {
            Injector = new StubTextInjector
            {
                WhileApplying = () =>
                {
                    if (!failed)
                    {
                        failed = true;
                        throw new InvalidOperationException("The injector failed (test).");
                    }
                },
            },
        };

        rig.Run();

        Assert.Equal(
            [new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null), new GateRelease(new GateEpoch(2), ReplayClosingKey: true, Layout: null)],
            rig.Keyboard.Releases);
        Assert.Equal(1, rig.Diagnostics.CountOf(NoActionReason.InternalError));
        Assert.Equal(1, rig.Diagnostics.CountOf(NoActionReason.Incomplete));
        Assert.Empty(rig.Engine!.Journal.Entries);
    }

    [Fact]
    public void AFaultOfTheLayoutSwitch_OpensTheGate_AndTheEngineGoesOn()
    {
        // The plan reached the target already, so the gate replays no closing key, whatever the opening says (ticket 013).
        var rig = new Rig(
            [.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1), .. Typing.Stream(Layouts.Us, "rfr")],
            Layouts.Us)
        {
            LayoutService = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id)
            {
                WhileSwitching = () => throw new InvalidOperationException("The switch failed (test)."),
            },
        };

        rig.Run();

        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null)], rig.Keyboard.Releases);
        Assert.Equal(1, rig.Diagnostics.CountOf(NoActionReason.InternalError));
    }

    [Fact]
    public void TheEngine_PublishesItsArming_AndDisarmsTheGateWhenItStops()
    {
        var rig = new Rig(Typing.Stream(Layouts.Us, "ghbdtn"), Layouts.Us);

        int engineThread = rig.Run();

        Assert.Equal(
            [(new GateArming(IsArmed: true, IsUndoPending: false), engineThread), (default(GateArming), engineThread)],
            rig.Keyboard.Armings);
    }

    [Theory]
    [MemberData(nameof(FociThatAreNotArmed))]
    public void TheEngine_DoesNotArmTheGate_UnlessTheFocusIsAClassifiedFieldThatIsNoPasswordField(FocusSnapshot focus)
    {
        var rig = new Rig(Typing.Stream(Layouts.Us, "ghbdtn"), Layouts.Us) { Focus = new StubFocusContextProvider(focus) };

        rig.Run();

        Assert.Equal([default, default], rig.Keyboard.Armings.Select(arming => arming.Arming));
    }

    public static TheoryData<FocusSnapshot> FociThatAreNotArmed => new(default, FocusSnapshots.PasswordField, FocusSnapshots.UnknownField);

    [Fact]
    public void AFaultOfTheKeyboardSource_StillEndsTheRun_AndTheGateIsDisarmed()
    {
        var fault = new InvalidOperationException("The keyboard source failed.");
        var keyboard = new ScriptedKeyboardSource(Typing.Stream(Layouts.Us, "ghbdtn")) { FailsAfterTheScript = fault };

        EngineThread thread = EngineThread.Start(EngineOn(keyboard), TestContext.Current.CancellationToken);

        Assert.Same(fault, Assert.Throws<InvalidOperationException>(thread.Join));
        Assert.Equal(default, keyboard.Armings.Last().Arming);
    }

    [Fact]
    public void TheConstructors_RefuseAMissingVerifier()
    {
        var keyboard = new ScriptedKeyboardSource([]);
        var layouts = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id);
        var focus = new StubFocusContextProvider(FocusSnapshots.TextField);
        var injector = new StubTextInjector();

        Assert.Throws<ArgumentNullException>(() => new Engine(keyboard, layouts, focus, injector, verifier: null!, Golden, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest));
        Assert.Throws<ArgumentNullException>(
            () => new Engine(
                keyboard, layouts, focus, injector, verifier: null!, Golden, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest, new RecordingDiagnostics(), TimeProvider.System));
    }

    [Fact]
    public void TheVerifier_IsAskedForTheAsTypedText_Within30Ms()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us);

        rig.Run();

        Assert.Equal([("ghbdtn", TimeSpan.FromMilliseconds(30))], rig.Verifier.Requests);
    }

    [Fact]
    public void ABoundaryTheGateDidNotHold_EndsTheTokenWithoutADecision()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), .. Typing.Tap(KeyKind.Space)], Layouts.Us);

        rig.Run();

        Assert.Empty(rig.Lexicons.LookupThreads);
        Assert.Empty(rig.Injector.Applied);
        Assert.Empty(rig.Keyboard.Openings);
    }

    [Fact]
    public void AnUndoRequestTheEngineDidNotAskFor_IsReleasedWithItsBackspace()
    {
        // The engine opens no undo window yet (ticket 027): the Backspace reaches the target and takes a key back.
        var rig = new Rig(
            [
                .. Typing.Stream(Layouts.Us, "ghbdtnn"), new UndoRequested(Typing.Press(KeyKind.Backspace), new GateEpoch(1)),
                Typing.Held(KeyKind.Space, 2),
            ],
            Layouts.Us);

        rig.Run();

        Assert.Equal(
            [
                new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null),
                new GateRelease(new GateEpoch(2), ReplayClosingKey: false, Layouts.Russian.Id),
            ],
            rig.Keyboard.Releases);
        Assert.Equal("ghbdtn", Assert.Single(rig.Injector.Plans).ExpectedText);
    }

    [Fact]
    public void ATokenTypedBeforeTheFocusIsClassified_IsLeftAlone()
    {
        // Nothing is buffered until the focus is classified (ADR-0010): the same stream on a classified field converts.
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us)
        {
            Focus = new StubFocusContextProvider(default),
        };

        rig.Run();

        Assert.Empty(rig.Injector.Applied);
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null)], rig.Keyboard.Releases);
    }

    [Fact]
    public void InAPasswordField_NothingIsConverted()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us)
        {
            Focus = new StubFocusContextProvider(FocusSnapshots.PasswordField),
        };

        rig.Run();

        Assert.Empty(rig.Injector.Applied);
        Assert.Equal([new GateRelease(new GateEpoch(1), ReplayClosingKey: true, Layout: null)], rig.Keyboard.Releases);
    }

    [Fact]
    public void TheEngine_FollowsTheFocus_OnlyWhileItRuns()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], Layouts.Us);

        rig.Run();

        Assert.Equal(1, rig.Focus.Subscriptions);
        Assert.Equal(0, rig.Focus.Followers);
    }

    [Fact]
    public void EngineWorkAndAwaitedContinuations_RunOnTheEngineThread()
    {
        // Events arrive from thread-pool threads and every port call completes on one: the engine must come back to its
        // thread after each of them. hello is typed during the first hold, so it is replayed under Russian (руддщ). The
        // first correction records Russian in the context history, which gives руддщ a prior of 1 (ticket 025): hello is
        // of class 2 here, so that it still scores higher.
        var rig = new Rig(
            [
                .. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1),
                .. Typing.Stream(Layouts.Us, "hello"), Typing.Held(KeyKind.Space, 2),
            ],
            Layouts.Us)
        {
            Lexicons = Golden.WithClass("en", "hello", 2),
            DeliversFromOtherThreads = true,
            Injector = new StubTextInjector { CompletesOnOtherThreads = true },
            LayoutService = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id) { CompletesOnOtherThreads = true },
        };

        int engineThread = rig.Run();

        Assert.Equal(
            [
                new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn"),
                new ReplacementPlan(5, "hello", BoundaryKind.Space, Layouts.Us.Id, "руддщ"),
            ],
            rig.Injector.Plans);
        Assert.Equal(2, rig.Keyboard.Openings.Count);
        Assert.NotEmpty(rig.Lexicons.LookupThreads);
        Assert.All(rig.Keyboard.Openings, call => Assert.Equal(engineThread, call.ThreadId));
        Assert.All(rig.Keyboard.Armings, call => Assert.Equal(engineThread, call.ThreadId));
        Assert.All(rig.Injector.Applied, call => Assert.Equal(engineThread, call.ThreadId));
        Assert.All(rig.LayoutService.Switches, call => Assert.Equal(engineThread, call.ThreadId));
        Assert.All(rig.LayoutService.ReadThreads, thread => Assert.Equal(engineThread, thread));
        Assert.All(rig.Lexicons.LookupThreads, thread => Assert.Equal(engineThread, thread));
        Assert.NotEmpty(rig.Focus.ReadThreads);
        Assert.All(rig.Focus.ReadThreads, thread => Assert.Equal(engineThread, thread));

        // The test proves something only if the events and the completions really came from other threads.
        Assert.DoesNotContain(engineThread, rig.Keyboard.DeliveryThreads);
        Assert.DoesNotContain(engineThread, rig.Injector.CompletionThreads);
        Assert.DoesNotContain(engineThread, rig.LayoutService.CompletionThreads);
    }

    [Fact]
    public void Run_ReturnsWhenTheEventsEnd()
    {
        var rig = new Rig(Typing.Stream(Layouts.Us, "ghbdtn"), Layouts.Us);

        rig.Run();

        Assert.True(rig.Keyboard.EventsDisposed);
    }

    [Fact]
    public void Run_ReturnsWhenCancelled()
    {
        var keyboard = new ScriptedKeyboardSource(Typing.Stream(Layouts.Us, "ghbdtn")) { WaitsForCancellationAfterTheScript = true };
        using var cancellation = new CancellationTokenSource();

        EngineThread thread = EngineThread.Start(EngineOn(keyboard), cancellation.Token);
        cancellation.Cancel();

        thread.Join();
    }

    [Fact]
    public void Run_RethrowsAFaultOfTheKeyboardSource()
    {
        var fault = new InvalidOperationException("The keyboard source failed.");
        var keyboard = new ScriptedKeyboardSource(Typing.Stream(Layouts.Us, "ghbdtn")) { FailsAfterTheScript = fault };

        EngineThread thread = EngineThread.Start(EngineOn(keyboard), TestContext.Current.CancellationToken);

        Assert.Same(fault, Assert.Throws<InvalidOperationException>(thread.Join));
    }

    [Fact]
    public void TheConstructors_RefuseAMissingFocusContextProvider()
    {
        var keyboard = new ScriptedKeyboardSource([]);
        var layouts = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id);
        var injector = new StubTextInjector();

        Assert.Throws<ArgumentNullException>(() => new Engine(keyboard, layouts, focus: null!, injector, new StubTextVerifier(), Golden, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest));
        Assert.Throws<ArgumentNullException>(
            () => new Engine(
                keyboard, layouts, focus: null!, injector, new StubTextVerifier(), Golden, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest, new RecordingDiagnostics(), TimeProvider.System));
    }

    [Fact]
    public void TheConstructors_RefuseMissingUserDataOrEnabledLanguages()
    {
        var keyboard = new ScriptedKeyboardSource([]);
        var layouts = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id);
        var focus = new StubFocusContextProvider(FocusSnapshots.TextField);
        var injector = new StubTextInjector();
        var diagnostics = new RecordingDiagnostics();

        Assert.Throws<ArgumentNullException>(() => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), Golden, userData: null!, TestLanguages.Enabled, TestThresholds.Lowest));
        Assert.Throws<ArgumentNullException>(() => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), Golden, new TestUserData(), enabledLanguages: null!, TestThresholds.Lowest));
        Assert.Throws<ArgumentNullException>(
            () => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), Golden, userData: null!, TestLanguages.Enabled, TestThresholds.Lowest, diagnostics, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(
            () => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), Golden, new TestUserData(), enabledLanguages: null!, TestThresholds.Lowest, diagnostics, TimeProvider.System));
    }

    [Fact]
    public void TheConstructors_RefuseMissingThresholds()
    {
        var keyboard = new ScriptedKeyboardSource([]);
        var layouts = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id);
        var focus = new StubFocusContextProvider(FocusSnapshots.TextField);
        var injector = new StubTextInjector();

        Assert.Throws<ArgumentNullException>(() => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), Golden, new TestUserData(), TestLanguages.Enabled, thresholds: null!));
        Assert.Throws<ArgumentNullException>(
            () => new Engine(
                keyboard, layouts, focus, injector, new StubTextVerifier(), Golden, new TestUserData(), TestLanguages.Enabled, thresholds: null!, new RecordingDiagnostics(), TimeProvider.System));
    }

    [Fact]
    public void TheEngine_DecidesWithACopyOfTheEnabledLanguages()
    {
        // The caller's set changes after the engine was created: the engine keeps the languages it was given (ticket 023).
        var enabled = new HashSet<string>(["en", "ru"], StringComparer.Ordinal);
        var keyboard = new ScriptedKeyboardSource([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)]);
        var injector = new StubTextInjector();
        var engine = new Engine(
            keyboard,
            new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id),
            new StubFocusContextProvider(FocusSnapshots.TextField),
            injector,
            new StubTextVerifier(),
            Golden,
            new TestUserData(),
            enabled,
            TestThresholds.Lowest);
        _ = enabled.Remove("ru");

        EngineThread.RunUntilStopped(engine);

        Assert.Equal("привет", Assert.Single(injector.Applied).Plan.Text);
    }

    [Fact]
    public void Run_RunsOnce()
    {
        Engine engine = EngineOn(new ScriptedKeyboardSource([]));
        EngineThread.RunUntilStopped(engine);

        Assert.Throws<InvalidOperationException>(() => engine.Run(TestContext.Current.CancellationToken));
    }

    /// <summary>An engine on a keyboard source, with the golden setup for the other ports.</summary>
    private static Engine EngineOn(ScriptedKeyboardSource keyboard) =>
        new(
            keyboard,
            new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id),
            new StubFocusContextProvider(FocusSnapshots.TextField),
            new StubTextInjector(),
            new StubTextVerifier(),
            Golden,
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Lowest);

    /// <summary>
    /// The stub ports of a replayed stream. The defaults are the golden setup: US and Russian installed, the current layout
    /// given, a classified text field that is no password field, the lexicon {ru: привет, en: hello}, every plan applied
    /// and every switch confirmed.
    /// </summary>
    /// <param name="script">The input events of the keyboard source.</param>
    /// <param name="current">The layout active at first.</param>
    private sealed class Rig(InputEvent[] script, LayoutInfo current)
    {
        private ScriptedKeyboardSource? _keyboard;
        private StubLayoutService? _layoutService;

        /// <summary>Deliver the script's events from thread-pool threads.</summary>
        internal bool DeliversFromOtherThreads { get; init; }

        internal ScriptedKeyboardSource Keyboard =>
            _keyboard ??= new ScriptedKeyboardSource(script) { DeliversFromOtherThreads = DeliversFromOtherThreads };

        internal StubLayoutService LayoutService
        {
            get => _layoutService ??= new StubLayoutService([Layouts.Us, Layouts.Russian], current.Id);
            init => _layoutService = value;
        }

        internal StubFocusContextProvider Focus { get; init; } = new(FocusSnapshots.TextField);

        internal StubTextInjector Injector { get; init; } = new();

        internal StubTextVerifier Verifier { get; init; } = new();

        internal TestLexicons Lexicons { get; init; } = Golden;

        /// <summary>Runs the engine on a thread of its own until the script ends.</summary>
        /// <returns>The managed id of the engine thread.</returns>
        internal int Run()
        {
            Engine = new Engine(
                Keyboard, LayoutService, Focus, Injector, Verifier, Lexicons, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest, Diagnostics, TimeProvider.System);
            return EngineThread.RunUntilStopped(Engine);
        }

        /// <summary>What the engine counted and timed.</summary>
        internal RecordingDiagnostics Diagnostics { get; } = new();

        /// <summary>The engine of the last run.</summary>
        internal Engine? Engine { get; private set; }
    }
}
