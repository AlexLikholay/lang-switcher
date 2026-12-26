using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A typo in a word of the other Cyrillic language is not corrected into a word of the layout's (ADR-0074, decision 8, ticket 117): a fix in a
/// language whose layout types the same letters is a rival, and a history strongly of a language without a fix keeps the word (ADR-0038).
/// US, Russian and Ukrainian installed, Russian current unless a test says otherwise; the mode <c>auto</c>, every threshold the lowest.
/// </summary>
public sealed class TypoOtherLanguageTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    [Theory]
    [InlineData(20, 10, "странка ")] // The Russian fix leads the Ukrainian one.
    [InlineData(10, 20, "странкка ")] // It does not: neither is made.
    [InlineData(20, 20, "странкка ")]
    public void AFixInTheLanguageThatTypesTheSameLetters_IsARival(byte russian, byte ukrainian, string expected)
    {
        // `странкка` is `странка` with a doubled letter, and `стравкка` with в typed as н.
        TestLexicons lexicons = new TestLexicons(("ru", ["странка"]), ("uk", ["стравкка"]), ("en", ["hello"]))
            .WithClass("ru", "странка", russian).WithClass("uk", "стравкка", (byte)(ukrainian + 4)); // −4: far keys (ADR-0074).

        Assert.Equal(expected, Type("странкка ", lexicons));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)] // Labels of Ukrainian, from before its layout was removed.
    public void WithoutTheOtherLayout_ItsLanguageIsNoRival_AndNoTwin(int labels)
    {
        string[] history = [.. Enumerable.Repeat("uk", labels)];

        // One Cyrillic layout installed, though Ukrainian is enabled and has its pack: `привт` can only be the Russian word.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет"]), ("uk", ["привіт"]), ("en", ["hello"]));

        ScoredToken alone = Decide("привт", lexicons, history, out Decision corrected, [Layouts.Us, Layouts.Russian]);
        _ = Decide("привт", lexicons, history, out Decision kept);

        Assert.Empty(alone.TypoRivals);
        Assert.Equal("привет", Assert.IsType<Decision.Convert>(corrected).Plan.Text);
        Assert.IsNotType<Decision.Convert>(kept);
    }

    [Fact]
    public void ARivalIsNeverTheCorrection_AndIsSeenByTheObserver()
    {
        ScoredToken scored = Decide("странкка", new TestLexicons(("ru", ["странка"]), ("uk", ["странка", "стравкка"]), ("en", ["hello"])), [], out Decision decision);

        // The Ukrainian `странка` is the same text as the Russian one: no rival.
        ScoredTypo rival = Assert.Single(scored.TypoRivals);
        Assert.Equal((Layouts.Ukrainian.Id, "uk"), (rival.Layout.Layout, rival.Layout.Language));
        Assert.Single(scored.Typos);
        Assert.Equal("странка", Assert.IsType<Decision.Convert>(decision).Plan.Text);
    }

    [Fact]
    public void ALanguageWhoseLayoutTypesAnotherText_IsNoRival_ButACombinedCandidate()
    {
        // `ы` is `і` in Ukrainian: that rendering's fixes are combined candidates, as before.
        ScoredToken scored = Decide("рыбба", new TestLexicons(("ru", ["рыба"]), ("uk", ["ріба"]), ("en", ["hello"])), [], out _);

        Assert.Empty(scored.TypoRivals);
        Assert.Equal(2, scored.Typos.Length);
    }

    [Theory]
    [InlineData(new[] { "uk", "uk", "uk", "uk" }, false)] // A Ukrainian message whose word the lexicon lacks: the Russian fix is not made.
    [InlineData(new[] { "ru", "uk", "uk", "uk", "uk" }, false)]
    [InlineData(new[] { "uk", "uk", "uk" }, true)] // Too few labels (ADR-0038).
    [InlineData(new[] { "ru", "ru", "uk", "uk", "uk", "uk" }, true)] // Too small a share.
    [InlineData(new[] { "ru", "ru", "ru", "ru" }, true)]
    [InlineData(new[] { "en", "en", "en", "en" }, true)] // Another script.
    public void AHistoryStronglyOfALanguageWithoutAFix_KeepsTheWord(string[] history, bool corrected)
    {
        _ = Decide("странкка", new TestLexicons(("ru", ["странка"]), ("uk", ["весна"]), ("en", ["hello"])).WithClass("ru", "странка", 20), history, out Decision decision);

        Assert.Equal(corrected, decision is Decision.Convert);
    }

    [Fact]
    public void AHistoryOfTheCurrentLanguage_KeepsNoCombinedFix()
    {
        // As for a conversion (ADR-0038): the layout's own language, which has no fix here, is no unseen twin.
        _ = Decide("рыбба", new TestLexicons(("ru", ["весна"]), ("uk", ["ріба"]), ("en", ["hello"])).WithClass("uk", "ріба", 20), ["ru", "ru", "ru", "ru"], out Decision decision);

        Assert.Equal("ріба", Assert.IsType<Decision.Convert>(decision).Plan.Text);
    }

    [Fact]
    public void AMistypedNeighbour_FollowsTheSameRules()
    {
        // `ltym` converts; `gbhdtn` before it has a Russian fix only, in a message strongly Ukrainian.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет", "день"]), ("uk", ["день", "мова"]), ("en", ["hello"])).WithClass("ru", "привет", 20);
        FakePlatform platform = On(new KeystrokeScript().Type("vjdf vjdf vjdf vjdf gbhdtn ltym ", Layouts.Us), Layouts.Us);
        platform.Layouts.RefusesSwitches = true;

        Run(platform, lexicons);

        Assert.Equal("мова мова мова мова gbhdtn день ", platform.Surface.Text);
    }

    private static string Type(string typed, TestLexicons lexicons)
    {
        FakePlatform platform = On(new KeystrokeScript().Type(typed, Layouts.Russian), Layouts.Russian);
        Run(platform, lexicons);
        return platform.Surface.Text;
    }

    private static ScoredToken Decide(string typed, TestLexicons lexicons, string[] history, out Decision decision, LayoutInfo[]? installed = null)
    {
        var observer = new Observer();
        var policy = new DecisionPolicy(lexicons, new TestUserData(), TestLanguages.Enabled, TestThresholds.Lowest, new RecordingDiagnostics(), observer: observer, typoMode: TypoMode.Auto);
        decision = policy.Decide(
            new Token(Typing.Keys(Layouts.Russian, typed), BoundaryKind.Space, isIncomplete: false),
            Layouts.Russian.Id,
            installed ?? _three,
            FocusSnapshots.TextField,
            AppProfile.Default,
            history,
            ManualLayouts.None);
        return observer.Scored!;
    }

    private static FakePlatform On(KeystrokeScript script, LayoutInfo current)
    {
        var platform = new FakePlatform(_three, current.Id, script, string.Empty);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    private static void Run(FakePlatform platform, TestLexicons lexicons) =>
        EngineThread.RunUntilStopped(new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons,
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Lowest,
            new RecordingDiagnostics(),
            platform.Time,
            new EngineSettings { TypoMode = TypoMode.Auto }));

    private sealed class Observer : IDecisionObserver
    {
        internal ScoredToken? Scored { get; private set; }

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) =>
            Scored = scored;
    }
}
