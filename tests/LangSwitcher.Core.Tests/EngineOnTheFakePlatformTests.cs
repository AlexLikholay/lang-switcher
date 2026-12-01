using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The tracer slice of ticket 014 on the fake platform (ticket 020): a keystroke script typed through the fake keyboard
/// source and its input gate, the real engine deciding with the golden lexicon {ru: привет, en: hello}, and the result
/// read from the text surface. The engine publishes no arming before ticket 026, so the test arms the gate, as the
/// tracer host does; the focus is a classified text field that is no password field (ticket 021).
/// </summary>
public sealed class EngineOnTheFakePlatformTests
{
    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    [Fact]
    public void GhbdtnAndSpaceOnUs_BecomesPrivetAndSpace_AndTheLayoutRussian()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void RuddshchAndSpaceOnRussian_BecomesHelloAndSpace_AndTheLayoutUs()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("руддщ ", Layouts.Russian), Layouts.Russian);

        Run(platform);

        Assert.Equal("hello ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void HelloAndSpaceOnUs_StaysAsTyped()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("hello ", Layouts.Us), Layouts.Us);

        Run(platform);

        Assert.Equal("hello ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void APauseAfterTheBoundary_LetsTheEngineDecideBeforeTheWatchdog()
    {
        // The engine handles the held Space before fake time moves on, so the watchdog never has to open the gate.
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(200), Layouts.Us);

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void ATokenTypedDuringTheHold_IsReplayedInTheLayoutTheCorrectionSwitchedTo()
    {
        // The switch takes 5 ms of fake time, so "rfr␣" is typed while the gate still holds the first Space; replayed
        // under Russian it types как, which the engine then leaves alone.
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Type("rfr ", Layouts.Us).Wait(5), Layouts.Us);
        platform.Layouts.SwitchLatency = TimeSpan.FromMilliseconds(5);

        Run(platform);

        Assert.Equal("привет как ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    /// <summary>US and Russian installed, the current layout given, a text field focused, the gate armed.</summary>
    private static FakePlatform Armed(KeystrokeScript script, LayoutInfo current)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], current.Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        platform.Keyboard.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
        return platform;
    }

    /// <summary>Runs the engine on the platform, on a thread of its own, until the script has played.</summary>
    private static void Run(FakePlatform platform) =>
        EngineThread.RunUntilStopped(new Engine(platform.Keyboard, platform.Layouts, platform.Focus, platform.Injector, Golden));
}
