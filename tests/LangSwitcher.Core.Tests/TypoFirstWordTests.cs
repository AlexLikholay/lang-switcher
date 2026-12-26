using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The first word of a field as a known sentence start of typo correction (ADR-0074, ticket 117): a capitalised word with a typo is
/// corrected there in the mode <c>auto</c>, where the text read shows nothing or a line break before it (ADR-0064). Replayed keystroke
/// streams on the fake platform; US and Russian installed, a text field whose text can be read, unless a test says otherwise.
/// <c>Пирвет</c> is <c>Привет</c> with two letters swapped, <c>Gbhdtn</c> the same keys on US.
/// </summary>
public sealed class TypoFirstWordTests
{
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly List<TypoHint?> _hints = [];

    private static TestLexicons Words => new TestLexicons(("ru", ["привет", "мир", "дела"]), ("en", ["hello"]))
        .WithClass("ru", "привет", 20).WithClass("ru", "мир", 10);

    [Theory]
    [InlineData("", "Пирвет ", "Привет ")] // Nothing before it.
    [InlineData("", "Пирвет, мир ", "Привет, мир ")]
    [InlineData("дела\n", "Пирвет ", "дела\nПривет ")] // A line whose start the buffer never saw.
    [InlineData("дела ", "Пирвет ", "дела Пирвет ")] // In the middle of a text the buffer never saw: it may be a name.
    [InlineData("дела. ", "Пирвет ", "дела. Пирвет ")]
    [InlineData(" ", "Пирвет ", " Пирвет ")]
    [InlineData("", "мир Пирвет ", "мир Пирвет ")] // Not the first word.
    [InlineData("", "мир. Пирвет ", "мир. Привет ")] // As before ADR-0074.
    public void ACapitalisedWordWithATypo_IsCorrected_FirstInAFieldOrALine(string surface, string typed, string expected)
    {
        FakePlatform platform = On(surface, new KeystrokeScript().Type(typed, Layouts.Russian), Layouts.Russian);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData("", "Gbhdtn ", "Привет ", true)]
    [InlineData("hello ", "Gbhdtn ", "hello Gbhdtn ", false)]
    public void ACombinedCorrection_FollowsTheSameRule(string surface, string typed, string expected, bool switched)
    {
        FakePlatform platform = On(surface, new KeystrokeScript().Type(typed, Layouts.Us), Layouts.Us);

        Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(switched ? Layouts.Russian.Id : Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_TheWordStays()
    {
        FakePlatform platform = On("", new KeystrokeScript().Type("Пирвет ", Layouts.Russian), Layouts.Russian, FocusSnapshots.UnreadableTextField);

        Run(platform);

        Assert.Equal("Пирвет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(TypoReason.TitleCaseNotAtSentenceStart));
    }

    [Theory]
    [InlineData("Боддин ")] // No word is one letter from it.
    [InlineData("Мир ")]
    public void ANameWithoutANeighbour_AndAWord_Stay(string typed)
    {
        FakePlatform platform = On("", new KeystrokeScript().Type(typed, Layouts.Russian), Layouts.Russian);

        Run(platform);

        Assert.Equal(typed, platform.Surface.Text);
    }

    [Fact]
    public void InTheModeHint_NoHintIsShown()
    {
        // Showing a hint reads nothing, so nothing tells that the word is first.
        FakePlatform platform = On("", new KeystrokeScript().Type("Пирвет ", Layouts.Russian), Layouts.Russian);

        Run(platform, TypoMode.Hint);

        Assert.Equal("Пирвет ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    [Fact]
    public void InAuto_AWordThatMeetsTheHintSetAlone_StaysWithoutAHint()
    {
        var never = new ThresholdSet(1_000, 1_000);
        var hintOnly = new TypoThresholdSets(new ThresholdSet(double.Epsilon, double.Epsilon), never, never);
        FakePlatform platform = On("", new KeystrokeScript().Type("Пирвет ", Layouts.Russian), Layouts.Russian);

        Run(platform, thresholds: TestThresholds.WithTypo(hintOnly));

        Assert.Equal("Пирвет ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    [Fact]
    public void AnExactConversion_ComesFirst_AndNeedsNoPlace()
    {
        // `Ghbdtn` is `Привет` itself: §5.4 converts it anywhere, as before ADR-0074.
        FakePlatform platform = On("hello ", new KeystrokeScript().Type("Ghbdtn ", Layouts.Us), Layouts.Us);

        Engine engine = Run(platform);

        Assert.Equal("hello Привет ", platform.Surface.Text);
        Assert.Equal(CorrectionKind.Layout, Assert.Single(engine.Journal.Entries).Kind);
    }

    [Fact]
    public void TheCorrection_LabelsTheHistoryOnce_AndUndoRestoresTheWord()
    {
        FakePlatform platform = On(
            "", new KeystrokeScript().Type("Пирвет ", Layouts.Russian).Press(KeyKind.Backspace).Press(KeyKind.Backspace), Layouts.Russian);

        Engine engine = Run(platform);

        Assert.Equal("Пирвет", platform.Surface.Text);
        Assert.Equal([false, true], engine.Journal.Entries.Select(entry => entry.IsUndo).Order());
    }

    [Theory]
    [InlineData("", "Привет дома ", "ru", "ru")] // The corrected word tells the language, as any conversion does.
    [InlineData("hello ", "hello Gbhdtn дома ", "")] // The word that stayed tells none.
    public void TheNextWord_IsJudgedByWhatTheFirstTold(string surface, string expected, params string[] labels)
    {
        // `ljvf` is `дома` in Russian and in Ukrainian: only the history tells which. The layout stays US, as switches are refused.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет", "дома"]), ("uk", ["дома"]), ("en", ["hello"])).WithClass("ru", "привет", 20);
        FakePlatform platform = On(surface, new KeystrokeScript().Type("Gbhdtn ljvf ", Layouts.Us), Layouts.Us, installed: [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);
        platform.Layouts.RefusesSwitches = true;

        Engine engine = Run(platform, lexicons: lexicons);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(labels.Where(label => label.Length > 0), engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    private static FakePlatform On(string surface, KeystrokeScript script, LayoutInfo current, FocusSnapshot? focus = null, LayoutInfo[]? installed = null)
    {
        var platform = new FakePlatform(installed ?? [Layouts.Us, Layouts.Russian], current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, TypoMode mode = TypoMode.Auto, Thresholds? thresholds = null, TestLexicons? lexicons = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Words,
            new TestUserData(),
            TestLanguages.Enabled,
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            new EngineSettings { TypoMode = mode });
        engine.TypoHintChanged += (_, hint) => _hints.Add(hint);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
