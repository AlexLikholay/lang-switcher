using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The engine's content-free latency metrics (ticket 015): the decision at every held boundary, and the injection and
/// layout switch of a correction, each timed on the engine's clock over its own span and recorded through
/// <see cref="IDiagnosticsSink"/>. The clock stands still unless a stub port moves it, so each duration is exactly the
/// time the test let pass inside its span.
/// </summary>
public sealed class EngineMetricsTests
{
    private static readonly TimeSpan _lookup = TimeSpan.FromTicks(7);
    private static readonly TimeSpan _injection = TimeSpan.FromMilliseconds(3);
    private static readonly TimeSpan _switch = TimeSpan.FromMilliseconds(2);

    [Fact]
    public void ACorrection_RecordsItsDecision_Verification_Injection_AndLayoutSwitch_EachOverItsOwnSpan()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)]);

        rig.Run();

        // The decision spans the lexicon lookups and nothing of the correction; each port call spans only itself.
        Assert.NotEmpty(rig.Lexicons.LookupThreads);
        Assert.Equal([_lookup * rig.Lexicons.LookupThreads.Count], rig.Diagnostics.DurationsOf(EngineMetric.Decision));
        Assert.Equal([_injection], rig.Diagnostics.DurationsOf(EngineMetric.Injection));
        Assert.Equal([_switch], rig.Diagnostics.DurationsOf(EngineMetric.LayoutSwitch));

        // The stub verifier answers at once (ticket 026).
        Assert.Equal([TimeSpan.Zero], rig.Diagnostics.DurationsOf(EngineMetric.Verification));
        Assert.Equal(4, rig.Diagnostics.DurationCount);
    }

    [Fact]
    public void NoAction_RecordsOnlyItsDecision()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "hello"), Typing.Held(KeyKind.Space, 1)]);

        rig.Run();

        Assert.Equal([_lookup * rig.Lexicons.LookupThreads.Count], rig.Diagnostics.DurationsOf(EngineMetric.Decision));
        Assert.Equal(1, rig.Diagnostics.DurationCount);
    }

    [Fact]
    public void APlanThePlatformRefuses_RecordsItsInjection_AndNoLayoutSwitch()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1)], InjectionStatus.NotInserted);

        rig.Run();

        Assert.Single(rig.Diagnostics.DurationsOf(EngineMetric.Decision));
        Assert.Equal([_injection], rig.Diagnostics.DurationsOf(EngineMetric.Injection));
        Assert.Empty(rig.Diagnostics.DurationsOf(EngineMetric.LayoutSwitch));
    }

    [Fact]
    public void EveryHeldBoundary_RecordsADecision_TwoClosingsTypedFastIncluded()
    {
        // ghbdtn␣rfr␣ typed fast: the second closing is decided after the first one's correction.
        var rig = new Rig(
        [
            .. Typing.Stream(Layouts.Us, "ghbdtn"), Typing.Held(KeyKind.Space, 1),
            .. Typing.Stream(Layouts.Us, "rfr"), Typing.Held(KeyKind.Space, 2),
        ]);

        rig.Run();

        Assert.Equal(2, rig.Diagnostics.DurationsOf(EngineMetric.Decision).Length);
        Assert.Single(rig.Diagnostics.DurationsOf(EngineMetric.Injection));
        Assert.Single(rig.Diagnostics.DurationsOf(EngineMetric.LayoutSwitch));
    }

    [Fact]
    public void ABoundaryTheGateDidNotHold_RecordsNothing()
    {
        var rig = new Rig([.. Typing.Stream(Layouts.Us, "ghbdtn"), .. Typing.Tap(KeyKind.Space)]);

        rig.Run();

        Assert.Equal(0, rig.Diagnostics.DurationCount);
    }

    [Fact]
    public void TheConstructor_RefusesMissingDiagnosticsOrClock()
    {
        var keyboard = new ScriptedKeyboardSource([]);
        var layouts = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id);
        var focus = new StubFocusContextProvider(FocusSnapshots.TextField);
        var injector = new StubTextInjector();
        var lexicons = new TestLexicons();

        var userData = new TestUserData();

        Assert.Throws<ArgumentNullException>(
            () => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), lexicons, userData, TestLanguages.Enabled, TestThresholds.Lowest, diagnostics: null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(
            () => new Engine(keyboard, layouts, focus, injector, new StubTextVerifier(), lexicons, userData, TestLanguages.Enabled, TestThresholds.Lowest, new RecordingDiagnostics(), time: null!));
    }

    /// <summary>
    /// The golden setup of <see cref="EngineTests"/> with a standing clock that the stubs move: every lexicon lookup
    /// lets <see cref="_lookup"/> pass, every injection <see cref="_injection"/>, every switch <see cref="_switch"/>.
    /// </summary>
    private sealed class Rig
    {
        private readonly ScriptedKeyboardSource _keyboard;
        private readonly StubLayoutService _layouts;
        private readonly StubTextInjector _injector;
        private readonly ManualTime _time = new();

        internal Rig(InputEvent[] script, InjectionStatus injection = InjectionStatus.Applied)
        {
            _keyboard = new ScriptedKeyboardSource(script);
            _layouts = new StubLayoutService([Layouts.Us, Layouts.Russian], Layouts.Us.Id) { WhileSwitching = () => _time.Advance(_switch) };
            _injector = new StubTextInjector { Status = injection, WhileApplying = () => _time.Advance(_injection) };
            Lexicons = new TestLexicons(("ru", ["привет", "как"]), ("en", ["hello"])) { WhileLookingUp = () => _time.Advance(_lookup) };
        }

        internal TestLexicons Lexicons { get; }

        internal RecordingDiagnostics Diagnostics { get; } = new();

        internal void Run() =>
            EngineThread.RunUntilStopped(
                new Engine(
                    _keyboard,
                    _layouts,
                    new StubFocusContextProvider(FocusSnapshots.TextField),
                    _injector,
                    new StubTextVerifier(),
                    Lexicons,
                    new TestUserData(),
                    TestLanguages.Enabled,
                    TestThresholds.Lowest,
                    Diagnostics,
                    _time));
    }
}
