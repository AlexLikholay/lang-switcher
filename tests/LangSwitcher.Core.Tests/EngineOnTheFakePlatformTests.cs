using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The tracer slice of ticket 014 on the fake platform (ticket 020): a keystroke script typed through the fake keyboard
/// source and its input gate, the real engine deciding with the golden lexicon {ru: привет, en: hello} unless a test
/// authors its own, and the result read from the text surface. The engine publishes no arming before ticket 026, so the
/// test arms the gate, as the tracer host does; the focus is a classified text field that is no password field (ticket
/// 021). The hard rules of ticket 023 in replayed streams: short words, the veto, text candidates, exceptions, the user
/// lexicon and the languages enabled in the settings. The engine decides with the lowest thresholds unless a test says
/// otherwise; ticket 024's threshold set follows the focus.
/// </summary>
public sealed class EngineOnTheFakePlatformTests
{
    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    /// <summary>Enough for a score 1 above the as-typed text on the verified path of the normal profile, too little elsewhere.</summary>
    private static readonly Thresholds _verifiedOnly = TestThresholds.With(
        normalVerified: new ThresholdSet(1, double.Epsilon),
        normalUnverified: new ThresholdSet(2, double.Epsilon),
        strictVerified: new ThresholdSet(2, double.Epsilon),
        strictUnverified: new ThresholdSet(2, double.Epsilon));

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

    [Fact]
    public void ItAndADotAndSpaceOnUs_StaysAsTyped_ThoughItsRussianReadingIsAWord()
    {
        // Three keys, so the gate holds the Space; the core it is a short word, though the keys type шею in Russian.
        FakePlatform platform = Armed(new KeystrokeScript().Type("it. ", Layouts.Us), Layouts.Us);

        Run(platform, new TestLexicons(("en", ["hello"]), ("ru", ["шею"])));

        Assert.Equal("it. ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void HerAndSpaceOnUs_StaysAsTyped_ThoughItsRussianRenderingIsAWord()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("her ", Layouts.Us), Layouts.Us);

        Run(platform, new TestLexicons(("en", ["her"]), ("ru", ["рук"])));

        Assert.Equal("her ", platform.Surface.Text);
    }

    [Fact]
    public void NfrAndSpaceOnUs_BecomesТак_AndTheLayoutStaysUs()
    {
        // так in Russian and Ukrainian alike, a word of both: the text is converted, the layout not switched (ADR-0026).
        FakePlatform platform = Armed(new KeystrokeScript().Type("nfr ", Layouts.Us), Layouts.Us, Layouts.Us, Layouts.Russian, Layouts.Ukrainian);

        Run(platform, new TestLexicons(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"])));

        Assert.Equal("так ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AnException_KeepsGhbdtnAndGhbdtnWithACapitalFromBeingConverted()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn Ghbdtn ", Layouts.Us), Layouts.Us);
        TestUserData userData = new TestUserData().WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");

        Run(platform, new TestLexicons(("en", ["hello"]), ("ru", ["привет", "Привет"])), userData);

        Assert.Equal("ghbdtn Ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void RjnAndSpaceOnUs_BecomesКот_AWordOfTheUsersRussianLexicon()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("rjn ", Layouts.Us), Layouts.Us);

        Run(platform, Golden, new TestUserData().WithWord("ru", "кот"));

        Assert.Equal("кот ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void GhbdtnAndSpaceOnUs_StaysAsTyped_WhenRussianIsDisabledInTheSettings()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, Golden, enabled: new HashSet<string>(["en"], StringComparer.Ordinal));

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    // Ticket 024: the threshold set of the focus.

    [Theory]
    [InlineData(true, "привет ")]
    [InlineData(false, "ghbdtn ")]
    public void TheEngine_DecidesWithTheUnverifiedSet_WhereTheTextCannotBeRead(bool canReadText, string text)
    {
        // привет scores 1 over ghbdtn: enough for the verified set here, too little for the unverified one.
        FocusSnapshot focus = canReadText ? FocusSnapshots.TextField : FocusSnapshots.UnreadableTextField;
        FakePlatform platform = ArmedIn(focus, new KeystrokeScript().Type("ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, thresholds: _verifiedOnly);

        Assert.Equal(text, platform.Surface.Text);
    }

    [Theory]
    [InlineData(false, true, "привет ")]
    [InlineData(true, false, "ghbdtn ")]
    public void TheEngine_DecidesWithTheFocusTheTokenWasTypedIn(bool canReadTextBefore, bool canReadTextThen, string text)
    {
        // The script moves the focus to another field before typing: the engine follows it to the decision.
        FakePlatform platform = ArmedIn(
            canReadTextBefore ? FocusSnapshots.TextField : FocusSnapshots.UnreadableTextField,
            new KeystrokeScript().Focus(canReadTextThen ? FocusSnapshots.OtherTextField : FocusSnapshots.UnreadableTextField).Type("ghbdtn ", Layouts.Us),
            Layouts.Us);

        Run(platform, thresholds: _verifiedOnly);

        Assert.Equal(text, platform.Surface.Text);
    }

    /// <summary>The layouts given installed, US and Russian by default, the current layout given, a text field focused, the gate armed.</summary>
    private static FakePlatform Armed(KeystrokeScript script, LayoutInfo current, params LayoutInfo[] installed) =>
        ArmedIn(FocusSnapshots.TextField, script, current, installed);

    /// <summary>The layouts given installed, US and Russian by default, the current layout given, the focus given, the gate armed.</summary>
    private static FakePlatform ArmedIn(FocusSnapshot focus, KeystrokeScript script, LayoutInfo current, params LayoutInfo[] installed)
    {
        var platform = new FakePlatform(installed.Length == 0 ? [Layouts.Us, Layouts.Russian] : installed, current.Id, script);
        platform.Focus.Publish(focus);
        platform.Keyboard.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
        return platform;
    }

    /// <summary>
    /// Runs the engine on the platform, on a thread of its own, until the script has played: with the lexicons given (the
    /// golden ones by default), the user data given (none by default), the languages given enabled (en, ru and uk by
    /// default) and the thresholds given (the lowest by default).
    /// </summary>
    private static void Run(
        FakePlatform platform, TestLexicons? lexicons = null, TestUserData? userData = null, IReadOnlySet<string>? enabled = null, Thresholds? thresholds = null) =>
        EngineThread.RunUntilStopped(
            new Engine(
                platform.Keyboard,
                platform.Layouts,
                platform.Focus,
                platform.Injector,
                lexicons ?? Golden,
                userData ?? new TestUserData(),
                enabled ?? TestLanguages.Enabled,
                thresholds ?? TestThresholds.Lowest));
}
