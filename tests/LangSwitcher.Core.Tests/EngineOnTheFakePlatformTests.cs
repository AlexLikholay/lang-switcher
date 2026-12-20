using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The tracer slice of ticket 014 on the fake platform (ticket 020): a keystroke script typed through the fake keyboard
/// source and its input gate, the real engine deciding with the golden lexicon {ru: привет, en: hello} unless a test
/// authors its own, and the result read from the text surface. The engine publishes no arming before ticket 026, so the
/// test arms the gate, as the tracer host of ticket 015 did; the focus is a classified text field that is no password field (ticket
/// 021). The hard rules of ticket 023 in replayed streams: short words, the veto, text candidates, exceptions, the user
/// lexicon and the languages enabled in the settings. The engine decides with the lowest thresholds unless a test says
/// otherwise; ticket 024's threshold set follows the focus. Ticket 025: the context history each focus context records
/// and the last manual layout of each script, which the user's own layout switches set, break ties of texts of one
/// script. The engine runs on the fake platform's clock.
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

    /// <summary>Texts that score less than 4 apart tie; any Evidence converts.</summary>
    private static readonly Thresholds _tieUnder4 = TestThresholds.Uniform(new ThresholdSet(double.Epsilon, 4));

    private static readonly LayoutInfo[] _usRussianUkrainian = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    /// <summary>
    /// ghbdsn types привыт in Russian and привіт in Ukrainian, here words of the same class, which tie; nfr types так in
    /// both, a word of both; lzre. types дякую in both, a Ukrainian word only.
    /// </summary>
    private static TestLexicons SameScript => new(("en", ["hello"]), ("ru", ["привыт", "так"]), ("uk", ["привіт", "так", "дякую"]));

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
    public void GhbdtnWithACapital_BecomesПриветWithACapital_ThoughTheLexiconStoresItInLowerCase()
    {
        // Ticket 041: a lookup tries the exact form, then the lower-cased form.
        FakePlatform platform = Armed(new KeystrokeScript().Type("Ghbdtn GHBDTN ", Layouts.Us), Layouts.Us);

        Run(platform);

        Assert.Equal("Привет ПРИВЕТ ", platform.Surface.Text);
    }

    [Fact]
    public void HelloWithACapitalOnUs_IsVetoed_ThoughTheLexiconStoresItInLowerCase()
    {
        // Руддщ is made a Russian word, so that only the veto keeps Hello.
        FakePlatform platform = Armed(new KeystrokeScript().Type("Hello ", Layouts.Us), Layouts.Us);

        Run(platform, new TestLexicons(("en", ["hello"]), ("ru", ["Руддщ"])));

        Assert.Equal("Hello ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AWordOfTheUsersLexicon_IsEligibleInAnyCase()
    {
        // Ticket 041: the user lexicon matches in any case; its Кот makes rjn кот.
        FakePlatform platform = Armed(new KeystrokeScript().Type("rjn ", Layouts.Us), Layouts.Us);

        Run(platform, new TestLexicons(("en", ["world"]), ("ru", ["мир"])), new TestUserData().WithWord("ru", "Кот"));

        Assert.Equal("кот ", platform.Surface.Text);
    }

    [Fact]
    public void AWordOfTheUsersLexicon_VetoesInAnyCase()
    {
        // Ticket 041: the user lexicon matches in any case; its HELLO keeps hello from becoming the Russian word руддщ.
        FakePlatform platform = Armed(new KeystrokeScript().Type("hello ", Layouts.Us), Layouts.Us);

        Run(platform, new TestLexicons(("en", ["world"]), ("ru", ["руддщ"])), new TestUserData().WithWord("en", "HELLO"));

        Assert.Equal("hello ", platform.Surface.Text);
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
    [InlineData(true, " привет ")]
    [InlineData(false, " ghbdtn ")]
    public void TheEngine_DecidesWithTheUnverifiedSet_WhereTheTextCannotBeRead(bool canReadText, string text)
    {
        // привет scores 1 over ghbdtn: enough for the verified set here, too little for the unverified one.
        FocusSnapshot focus = canReadText ? FocusSnapshots.TextField : FocusSnapshots.UnreadableTextField;
        FakePlatform platform = ArmedIn(focus, new KeystrokeScript().Type(" ghbdtn ", Layouts.Us), Layouts.Us);

        Run(platform, thresholds: _verifiedOnly);

        Assert.Equal(text, platform.Surface.Text);
    }

    [Theory]
    [InlineData(false, true, " привет ")]
    [InlineData(true, false, " ghbdtn ")]
    public void TheEngine_DecidesWithTheFocusTheTokenWasTypedIn(bool canReadTextBefore, bool canReadTextThen, string text)
    {
        // The script moves the focus to another field before typing: the engine follows it to the decision.
        FakePlatform platform = ArmedIn(
            canReadTextBefore ? FocusSnapshots.TextField : FocusSnapshots.UnreadableTextField,
            new KeystrokeScript().Focus(canReadTextThen ? FocusSnapshots.OtherTextField : FocusSnapshots.UnreadableTextField).Type(" ghbdtn ", Layouts.Us),
            Layouts.Us);

        Run(platform, thresholds: _verifiedOnly);

        Assert.Equal(text, platform.Surface.Text);
    }

    // Ticket 025: the context history and the last manual layout.

    [Theory]
    [InlineData(false, "ghbdsn ", "00000409")]
    [InlineData(true, "привіт ", "00000422")]
    public void GhbdsnOnUs_AfterTheUserSwitchedToUkrainian_BecomesPrivit(bool switched, string text, string layout)
    {
        // At session start привыт and привіт tie, and ghbdsn stays as typed. The user's switch to Ukrainian and back to US
        // makes Ukrainian the last manual Cyrillic layout.
        var script = new KeystrokeScript();
        if (switched)
        {
            _ = script.SwitchLayout(Layouts.Ukrainian.Id).SwitchLayout(Layouts.Us.Id);
        }

        FakePlatform platform = Armed(script.Type("ghbdsn ", Layouts.Us), Layouts.Us, _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal(text, platform.Surface.Text);
        Assert.Equal(new LayoutId(layout), platform.Layouts.Current);
    }

    [Fact]
    public void ACorrection_RecordsItsTargetLanguage()
    {
        // lzre. becomes дякую, a Ukrainian word only, and the history Ukrainian; the user switches back to US.
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("lzre. ", Layouts.Us).SwitchLayout(Layouts.Us.Id).Type("ghbdsn ", Layouts.Us), Layouts.Us, _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal("дякую привіт ", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void TheEnginesOwnLayoutSwitch_IsNoManualSwitch()
    {
        // The correction to дякую switches the layout to Ukrainian; in another focus, which has no history, nothing tells
        // привыт from привіт.
        FakePlatform platform = Armed(
            new KeystrokeScript()
                .Type("lzre. ", Layouts.Us)
                .SwitchLayout(Layouts.Us.Id)
                .Focus(FocusSnapshots.OtherTextField)
                .Type("ghbdsn ", Layouts.Us),
            Layouts.Us,
            _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal("дякую ghbdsn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void TheHistoryOfOneFocus_GoesBeforeTheLastManualLayout_AndAnotherFocusHasNone()
    {
        // In one focus the user types привіт in Ukrainian, a word of it (vetoed: the history says uk), then switches to
        // Russian, the last manual Cyrillic layout, and to US. ghbdsn becomes привіт there, by its history, and привыт in
        // another focus, by the last manual layout.
        FakePlatform platform = Armed(
            new KeystrokeScript()
                .SwitchLayout(Layouts.Ukrainian.Id)
                .Type("привіт ", Layouts.Ukrainian)
                .SwitchLayout(Layouts.Russian.Id)
                .SwitchLayout(Layouts.Us.Id)
                .Type("ghbdsn ", Layouts.Us)
                .SwitchLayout(Layouts.Us.Id)
                .Focus(FocusSnapshots.OtherTextField)
                .Type("ghbdsn ", Layouts.Us),
            Layouts.Us,
            _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal("привіт привіт привыт ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("дякую ", "дякую привіт ")]
    [InlineData("так ", "так ghbdsn ")]
    [InlineData("та ", "та ghbdsn ")]
    [InlineData("ТАК ", "ТАК ghbdsn ")]
    public void AVetoedWord_RecordsTheCurrentLanguage_ASharedShortOrFilteredOneNothing(string typed, string text)
    {
        // дякую is a Ukrainian word, vetoed; так is a word of Ukrainian and Russian, a shared word (ADR-0038); та is a short
        // word; ТАК, ALL CAPS of 3, is filtered. The layout Ukrainian is current from the start, which is no manual switch;
        // the user switches to US.
        FakePlatform platform = Armed(
            new KeystrokeScript().Type(typed, Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type("ghbdsn ", Layouts.Us),
            Layouts.Ukrainian,
            _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal(text, platform.Surface.Text);
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguage_RecordsNothing()
    {
        // еще is a Russian word typed on Ukrainian, left as typed (ADR-0036): unlike a veto, it labels no language, so
        // ghbdsn after it is a tie at session start, as after a short or filtered word.
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("еще ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type("ghbdsn ", Layouts.Us),
            Layouts.Ukrainian,
            _usRussianUkrainian);

        Run(platform, new TestLexicons(("en", ["hello", "tot"]), ("ru", ["привыт", "так", "еще"]), ("uk", ["привіт", "так", "дякую"])), thresholds: _tieUnder4);

        Assert.Equal("еще ghbdsn ", platform.Surface.Text);
    }

    [Fact]
    public void ТакInNoLayoutTheTieBreakTells_RecordsNoLanguage()
    {
        // At session start nfr becomes так with US kept: Russian or Ukrainian, nothing tells, so nothing is recorded.
        FakePlatform platform = Armed(new KeystrokeScript().Type("nfr ghbdsn ", Layouts.Us), Layouts.Us, _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal("так ghbdsn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void NfrOnUs_WithAUkrainianHistory_BecomesТак_AndTheLayoutUkrainian()
    {
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("дякую ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type("nfr ", Layouts.Us),
            Layouts.Ukrainian,
            _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal("дякую так ", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData(599_999, "дякую привіт ")]
    [InlineData(600_000, "дякую ghbdsn ")]
    public void TheContextHistory_ExpiresAfter10MinutesOfIdleTime(int idleMilliseconds, string text)
    {
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("дякую ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Wait(idleMilliseconds).Type("ghbdsn ", Layouts.Us),
            Layouts.Ukrainian,
            _usRussianUkrainian);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal(text, platform.Surface.Text);
    }

    [Fact]
    public void ASwitchToALayoutOfNoKnownScript_ChangesNoLastManualLayout()
    {
        // Ukrainian is the last manual Cyrillic layout. The user then switches to a layout whose language has no pack and
        // to one that is not installed, whose scripts the engine cannot tell, and back to US.
        var noPack = new LayoutInfo(new LayoutId("test:xx"), "xx", Layouts.Russian.Map);
        FakePlatform platform = Armed(
            new KeystrokeScript()
                .SwitchLayout(Layouts.Ukrainian.Id)
                .SwitchLayout(noPack.Id)
                .SwitchLayout(new LayoutId("test:not-installed"))
                .SwitchLayout(Layouts.Us.Id)
                .Type("ghbdsn ", Layouts.Us),
            Layouts.Us,
            [.. _usRussianUkrainian, noPack]);

        Run(platform, SameScript, thresholds: _tieUnder4);

        Assert.Equal("привіт ", platform.Surface.Text);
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
    /// Runs the engine on the platform, on a thread of its own and the platform's clock, until the script has played: with
    /// the lexicons given (the golden ones by default), the user data given (none by default), the languages given enabled
    /// (en, ru and uk by default) and the thresholds given (the lowest by default).
    /// </summary>
    private static void Run(
        FakePlatform platform, TestLexicons? lexicons = null, TestUserData? userData = null, IReadOnlySet<string>? enabled = null, Thresholds? thresholds = null) =>
        EngineThread.RunUntilStopped(
            new Engine(
                platform.Keyboard,
                platform.Layouts,
                platform.Focus,
                platform.Injector,
                platform.Verifier,
                lexicons ?? Golden,
                userData ?? new TestUserData(),
                enabled ?? TestLanguages.Enabled,
                thresholds ?? TestThresholds.Lowest,
                NoDiagnostics.Instance,
                platform.Time));
}
