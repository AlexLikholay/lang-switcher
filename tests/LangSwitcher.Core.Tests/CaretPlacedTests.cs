using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A token is converted only where it is known to stand alone (ADR-0045, ticket 035): by reading white space or the start of
/// the text right before it, or, where the text cannot be read, by the word boundary typed before it. On the fake platform,
/// with the lexicon {ru: привет, не, буду, делать, en: config, hello} and the lowest thresholds; привет is of class 20, so that no
/// label keeps it as typed.
/// </summary>
public sealed class CaretPlacedTests
{
    private readonly RecordingDiagnostics _diagnostics = new();

    public static TheoryData<string> Triggers =>
        ["click", "navigation key", "Delete", "Escape", "function key", "other key", "Ctrl shortcut", "Alt shortcut", "Win shortcut", "foreign input", "focus change"];

    [Theory]
    [MemberData(nameof(Triggers))]
    public void KeysJoinedToTextTheBufferNeverSaw_StayAsTyped(string trigger)
    {
        FakePlatform platform = On(FocusSnapshots.TextField, After(trigger).Type("ghbdtn ", Layouts.Us), "config");

        Run(platform);

        Assert.Equal("configghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Theory]
    [MemberData(nameof(Triggers))]
    public void AWordThatStandsAlone_IsConverted(string trigger)
    {
        FakePlatform platform = On(FocusSnapshots.TextField, After(trigger).Type("ghbdtn ", Layouts.Us), "config ");

        Run(platform);

        Assert.Equal("config привет ", platform.Surface.Text);
    }

    [Fact]
    public void ATokenAtTheStartOfTheText_IsConverted()
    {
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Click().Type("ghbdtn ", Layouts.Us), string.Empty);

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("\t")]
    [InlineData("\n")]
    public void KeysJoinedToAWordTheApplicationCompleted_StayAsTyped(string accepts)
    {
        // The application takes Tab or Enter as "accept the completion" and completes hel to hello: no reset trigger comes.
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Type("hel" + accepts + "ghbdtn ", Layouts.Us), string.Empty);
        platform.Surface.AutoCorrect = text => text == "hel" + accepts ? "hello" : text;

        Run(platform);

        Assert.Equal("helloghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Theory]
    [InlineData("(", "ghbdtn ", "(ghbdtn ")] // Punctuation already there is no proof.
    [InlineData("", "(ghbdtn ", "(привет ")] // Typed with the word it is part of the token.
    public void ABracket_IsNoProof_UnlessItWasTypedWithTheWord(string surface, string typed, string expected)
    {
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Click().Type(typed, Layouts.Us), surface);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    // Where the text cannot be read, or the verifier gives no answer.

    [Theory]
    [MemberData(nameof(Triggers))]
    public void WhereTheTextCannotBeRead_TheFirstWordStaysAsTyped_AndTheNextIsConverted(string trigger)
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField,
            After(trigger, FocusSnapshots.Field("other unreadable editor", PasswordStatus.NotPassword) with { CanReadText = false }).Type("ghbdtn ghbdtn ", Layouts.Us),
            "config");

        Run(platform);

        Assert.Equal("configghbdtn привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
    }

    [Theory]
    [InlineData(false, "ghbdtn ")]
    [InlineData(true, "привет ")]
    public void WhereTheTextCannotBeRead_ATriggerAfterABoundary_LeavesTheNextTokenUnproved_ButTheUsersLayoutSwitchDoesNot(bool layoutSwitch, string expected)
    {
        KeystrokeScript script = new KeystrokeScript().Type("hello ", Layouts.Us);
        script = layoutSwitch ? script.SwitchLayout(Layouts.Russian.Id).SwitchLayout(Layouts.Us.Id) : script.Click();
        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, script.Type("ghbdtn ", Layouts.Us), string.Empty);

        Run(platform);

        Assert.Equal("hello " + expected, platform.Surface.Text);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_TheLayoutSwitchAfterAClick_ProvesNothing()
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField, new KeystrokeScript().Click().SwitchLayout(Layouts.Russian.Id).SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us), "config");

        Run(platform);

        Assert.Equal("configghbdtn ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_AWordTypedInPlaceOfAnUnprovedOne_IsUnprovedToo()
    {
        // hello joins config; the count tells that all of hello is gone, not what stands before it.
        KeystrokeScript script = new KeystrokeScript().Click().Type("hello ", Layouts.Us);
        for (int i = 0; i < 6; i++)
        {
            script = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, script.Type("ghbdtn ", Layouts.Us), "config");

        Run(platform);

        Assert.Equal("configghbdtn ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Theory]
    [InlineData("GHBDTN ", "GHBDTN ")]
    [InlineData("hello GHBDTN ", "hello ПРИВЕТ ")]
    public void WhereVerificationGivesNoAnswer_TheUnverifiedSetConvertsAProvedTokenOnly(string typed, string expected)
    {
        // ALL CAPS is decided by the unverified set, which needs no answer (ARCHITECTURE §5.4 step 10).
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Click().Type(typed, Layouts.Us), string.Empty);
        platform.Verifier.CanReadText = false;

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    // A retroactive pair.

    [Fact]
    public void APairWhoseShortWordJoinsOtherText_ChangesNothing()
    {
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Click().Type("yt ,ele ", Layouts.Us), "config");

        Run(platform, pairOn: true);

        Assert.Equal("configyt ,ele ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyMismatch));
    }

    [Fact]
    public void WhereTheTextCannotBeRead_AnUnprovedShortWord_IsNoPartOfAPair()
    {
        FakePlatform platform = On(FocusSnapshots.UnreadableTextField, new KeystrokeScript().Click().Type("yt ,ele ", Layouts.Us), "config");

        Run(platform, pairOn: true);

        Assert.Equal("configyt буду ", platform.Surface.Text);
    }

    [Fact]
    public void WhereVerificationGivesNoAnswer_APairWithAProvedShortWord_IsConverted()
    {
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Click().Type(" yt LTKFNM ", Layouts.Us), "config");
        platform.Verifier.CanReadText = false;

        Run(platform, pairOn: true);

        Assert.Equal("config не ДЕЛАТЬ ", platform.Surface.Text);
    }

    [Fact]
    public void WhereVerificationGivesNoAnswer_APairWithAnUnprovedShortWord_ChangesNothing()
    {
        FakePlatform platform = On(FocusSnapshots.TextField, new KeystrokeScript().Click().Type("yt LTKFNM ", Layouts.Us), "config");
        platform.Verifier.CanReadText = false;

        Run(platform, pairOn: true);

        Assert.Equal("configyt LTKFNM ", platform.Surface.Text);
    }

    // An unproved token is no incomplete one.

    [Fact]
    public void AnUnprovedToken_CanBeConvertedManually()
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField,
            new KeystrokeScript().Click().Type("ghbdtn ", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl),
            string.Empty);

        Run(platform);

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    [Fact]
    public void AnUnprovedToken_GivesHintsAndLabels()
    {
        FakePlatform platform = On(
            FocusSnapshots.UnreadableTextField, new KeystrokeScript().Click().Type("hello ", Layouts.Us).Click().Type("gbhdtn ", Layouts.Us), string.Empty);
        List<TypoHint?> hints = [];

        Engine engine = Run(platform, beforeRun: engine => engine.TypoHintChanged += (_, hint) => hints.Add(hint));

        Assert.Equal("привет", Assert.Single(hints.OfType<TypoHint>()).Suggestion);
        Assert.Equal(["en"], engine.ContextHistories.LanguagesOf(FocusSnapshots.UnreadableTextField.Id));
    }

    private static KeystrokeScript After(string trigger, FocusSnapshot? other = null)
    {
        var script = new KeystrokeScript();
        return trigger switch
        {
            "click" => script.Click(),
            "navigation key" => script.Press(KeyKind.Navigation),
            "Delete" => script.Press(KeyKind.Delete),
            "Escape" => script.Press(KeyKind.Escape),
            "function key" => script.Press(KeyKind.Function),
            "other key" => script.Press(KeyKind.Other),
            "Ctrl shortcut" => script.Press(KeyKind.Navigation, ModifierState.Ctrl),
            "Alt shortcut" => script.Press(KeyKind.Navigation, ModifierState.Alt),
            "Win shortcut" => script.Press(KeyKind.Navigation, ModifierState.Win),
            "foreign input" => script.ForeignInput(),
            "focus change" => script.Focus(other ?? FocusSnapshots.OtherTextField),
            _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "Not a trigger of this test."),
        };
    }

    private static FakePlatform On(FocusSnapshot focus, KeystrokeScript script, string surface)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Us.Id, script, surface);
        platform.Focus.Publish(focus);
        return platform;
    }

    private Engine Run(FakePlatform platform, bool pairOn = false, Action<Engine>? beforeRun = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            new TestLexicons(("ru", ["привет", "не", "буду", "делать"]), ("en", ["config", "hello"])).WithClass("ru", "привет", 20),
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            new EngineSettings { RetroactivePairCorrection = pairOn });
        beforeRun?.Invoke(engine);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
