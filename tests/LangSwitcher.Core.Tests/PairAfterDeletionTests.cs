using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A short word typed right after a deletion in the retroactive pair (ADR-0058, ticket 114): it goes with the corrected word
/// where the text read proves that the whole of what is replaced stands alone, and stays where it may join other text, the long
/// word converting alone. Replayed keystroke streams on the fake platform with the lowest thresholds; US and Russian are
/// installed, the pair is on, and the text of the focus can be read, unless a test says otherwise. Each script starts by
/// deleting a character the buffer never saw, so that the count of the Backspaces proves nothing.
/// </summary>
public sealed class PairAfterDeletionTests
{
    private readonly RecordingDiagnostics _diagnostics = new();

    [Theory]
    [InlineData("x", "z ,ele ", "я буду ")] // The start of the text.
    [InlineData("team x", "z ,ele ", "team я буду ")] // White space before it.
    [InlineData("team x", "z yt ,ele ", "team я не буду ")] // The first word of a run.
    [InlineData("x", "z ,ele\n", "я буду\n")]
    public void AShortWordThatStandsAlone_GoesWithTheLongOne(string surface, string typed, string expected)
    {
        FakePlatform platform = On(AfterADeletion(typed), surface);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Theory]
    [InlineData("teamx", "z ,ele ", "teamz буду ")]
    [InlineData("teamx", "z yt ,ele ", "teamz не буду ")] // The nearer word of the run still converts.
    [InlineData("(x", "z ,ele ", "(z буду ")] // Punctuation is no proof (ADR-0045).
    public void AShortWordJoinedToOtherText_Stays_AndTheRestConverts(string surface, string typed, string expected)
    {
        FakePlatform platform = On(AfterADeletion(typed), surface);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
    }

    [Fact]
    public void WhereTheTextCannotBeRead_TheShortWordStays()
    {
        FakePlatform platform = On(AfterADeletion("z ,ele "), "x", FocusSnapshots.UnreadableTextField);

        Run(platform);

        Assert.Equal("z буду ", platform.Surface.Text);
    }

    [Fact]
    public void WhereVerificationGivesNoAnswer_NothingConverts()
    {
        FakePlatform platform = On(AfterADeletion("z ,ele "), "x");
        platform.Verifier.CanReadText = false;

        Run(platform);

        Assert.Equal("z ,ele ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
    }

    [Fact]
    public void WithThePairOff_TheShortWordStays()
    {
        FakePlatform platform = On(AfterADeletion("z ,ele "), "x");

        Run(platform, new EngineSettings { RetroactivePairCorrection = false });

        Assert.Equal("z буду ", platform.Surface.Text);
    }

    [Fact]
    public void AnEnglishWordAfterADeletion_Stays()
    {
        FakePlatform platform = On(AfterADeletion("I ,ele "), "x");

        Run(platform);

        Assert.Equal("I буду ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("x", "мы буду ")]
    [InlineData("team x", "team vs буду ")]
    public void AnEnglishShortWord_GivesWay_OnlyWhereNothingIsBeforeIt(string surface, string expected)
    {
        // ADR-0056: standing alone is not enough for a word of the current language; it must be the first of its field.
        FakePlatform platform = On(AfterADeletion("vs ,ele "), surface);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void AShortWordTheUserSwitchedTheLayoutIn_Stays()
    {
        // The rest of a token with a layout switch in it is incomplete whatever the text is (ticket 073).
        // Here the text does stand alone: x was typed before the switch and deleted after it.
        FakePlatform platform = On(
            new KeystrokeScript().Press(KeyKind.Backspace).Type("x", Layouts.Us).SwitchLayout(Layouts.Russian.Id).SwitchLayout(Layouts.Us.Id).Press(KeyKind.Backspace).Type("z ,ele ", Layouts.Us), "x");

        Run(platform);

        Assert.Equal("z буду ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndo_RestoresBothWords()
    {
        FakePlatform platform = On(AfterADeletion("z ,ele ").Undo(), "team x");

        Engine engine = Run(platform);

        Assert.Equal("team z ,ele", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal(["z ,ele", "я буду"], engine.Journal.Entries.Select(entry => entry.AsTyped));
    }

    private static KeystrokeScript AfterADeletion(string typed) => new KeystrokeScript().Press(KeyKind.Backspace).Type(typed, Layouts.Us);

    private static FakePlatform On(KeystrokeScript script, string surface, FocusSnapshot? focus = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Us.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, EngineSettings? settings = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            new TestLexicons(("ru", ["я", "не", "мы", "буду"]), ("en", ["team", "I", "vs"])).WithClass("ru", "мы", 9).WithClass("ru", "буду", 9),
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings ?? new EngineSettings { RetroactivePairCorrection = true });
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
