using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// <see cref="Engine.Corrected"/> (ticket 091): what the tray's correction feedback follows. Raised once for each automatic
/// correction the platform applied, layout or typo, and for nothing else.
/// </summary>
public sealed class CorrectedEventTests
{
    private static readonly HashSet<string> _enRu = new(["en", "ru"], StringComparer.Ordinal);

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly List<CorrectionKind> _raised = [];
    private readonly List<int> _threads = [];

    [Fact]
    public void EachLayoutCorrection_IsRaisedOnce_OnTheEngineThread()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us), Layouts.Us);

        int engineThread = Run(platform);

        Assert.Equal("привет привет ", platform.Surface.Text);
        Assert.Equal([CorrectionKind.Layout, CorrectionKind.Layout], _raised);
        Assert.All(_threads, thread => Assert.Equal(engineThread, thread));
    }

    [Fact]
    public void AnAutomaticTypoCorrection_IsRaised_WithItsKind()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("пирвет ", Layouts.Russian), Layouts.Russian);

        Run(platform, new EngineSettings { TypoMode = TypoMode.Auto });

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal([CorrectionKind.Typo], _raised);
    }

    [Fact]
    public void ATokenLeftAsTyped_RaisesNothing()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("hello ", Layouts.Us), Layouts.Us);

        Run(platform);

        Assert.Equal("hello ", platform.Surface.Text);
        Assert.Empty(_raised);
    }

    [Fact]
    public void AnUndo_RaisesNothingMore()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Press(KeyKind.Backspace), Layouts.Us);

        Run(platform);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal([CorrectionKind.Layout], _raised);
    }

    [Fact]
    public void AManualConversion_RaisesNothing()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl), Layouts.Us);

        Run(platform);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Empty(_raised);
    }

    [Fact]
    public void AHandlersFault_IsCounted_AndTheEngineGoesOn()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, beforeRun: engine => engine.Corrected += (_, _) => throw new InvalidOperationException("A handler's fault (test)."));

        Assert.Equal("привет привет ", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(2, _diagnostics.CountOf(NoActionReason.InternalError));
    }

    /// <summary>US and Russian installed, the layout given current, a text field focused.</summary>
    private static FakePlatform On(KeystrokeScript script, LayoutInfo current)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], current.Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    private int Run(FakePlatform platform, EngineSettings? settings = null, Action<Engine>? beforeRun = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            new TestLexicons(("ru", ["привет", "как"]), ("en", ["hello"])),
            new TestUserData(),
            _enRu,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings);
        engine.Corrected += (_, kind) =>
        {
            _raised.Add(kind);
            _threads.Add(Environment.CurrentManagedThreadId);
        };
        beforeRun?.Invoke(engine);
        return EngineThread.RunUntilStopped(engine);
    }
}
