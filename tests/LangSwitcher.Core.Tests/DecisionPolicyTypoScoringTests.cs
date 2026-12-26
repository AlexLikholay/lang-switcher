using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The scores and sets of typo correction in the decision policy (ARCHITECTURE §5.7 steps 3–5, ADR-0035, ticket 082): the
/// typo candidates of the stage (ticket 081) are scored against the as-typed text, and the typo mode picks what the best one
/// becomes: <c>Auto</c> converts where the auto set is met (a typo correction), <c>Hint</c> and <c>Auto</c> hint where the
/// hint set is, <c>Hotkey</c> and <c>Off</c> leave the token as §5.4 decided. Russian alone is installed, its lexicon
/// {привет: class 20}, the character model tells no word from another; typo.hint is (5, 1), typo.auto.verified (12, 2),
/// typo.auto.unverified (14, 3) and <c>w5</c> 2, <c>weights.together</c> 5, every layout set the lowest.
/// </summary>
public sealed class DecisionPolicyTypoScoringTests
{
    private static readonly Thresholds _thresholds = TestThresholds.WithTypo(new(new(5, 1), new(12, 2), new(14, 3)), editWeight: 2, together: 5);

    [Fact]
    public void InAuto_ATypoAboveTheAutoSet_IsCorrected()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Auto);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decided.Decision);
        Assert.Equal(CorrectionKind.Typo, convert.Kind);
        Assert.Equal("ru", convert.TargetLanguage);
        Assert.Equal(ThresholdSetId.TypoAutoVerified, convert.ThresholdSet);
        Assert.Equal(new ReplacementPlan(6, "привет", BoundaryKind.Space, targetLayout: null, expectedText: "пирвет"), convert.Plan);
        Assert.True(convert.NeedsVerification);
        Assert.Equal(new TypoWord("ru", "пирвет"), convert.TypoException);
    }

    [Fact]
    public void InHint_ATypoAboveTheAutoSet_IsAHint()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Hint);

        Assert.Equal(new Decision.Hint(NoActionReason.NoCandidate, "пирвет", "привет", "ru", null, new TypoWord("ru", "пирвет")), decided.Decision);
    }

    [Fact]
    public void InAuto_ATypoBetweenTheSets_IsAHint()
    {
        // Evidence 8: typo.hint's 5, not typo.auto.verified's 12.
        Assert.Equal(new Decision.Hint(NoActionReason.NoCandidate, "пирвет", "привет", "ru", null, new TypoWord("ru", "пирвет")), Decide(Privet(8), "пирвет", TypoMode.Auto).Decision);
    }

    [Fact]
    public void ATypoBelowTheHintSet_IsNoHint_AndItsReasonIsCounted()
    {
        Decided decided = Decide(Privet(3), "пирвет", TypoMode.Auto);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        Assert.Equal(1, decided.Diagnostics.CountOf(TypoReason.InsufficientEvidence));
    }

    [Fact]
    public void TwoTyposWithEqualScores_AreAmbiguous()
    {
        // пирвет is привет with и and р swapped, and пирует with у typed as в (neighbouring keys: −2 times w5's 2, ADR-0074), which class 24 makes up for.
        var lexicons = new TestLexicons(("ru", ["привет", "пирует"])) { UnlistedPerSymbol = 0 }.WithClass("ru", "привет", 20).WithClass("ru", "пирует", 24);

        Decided decided = Decide(lexicons, "пирвет", TypoMode.Auto);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        Assert.Equal(1, decided.Diagnostics.CountOf(TypoReason.Ambiguous));
    }

    [Theory]
    [InlineData(TypoMode.Off)]
    [InlineData(TypoMode.Hotkey)]
    public void InOffAndHotkey_NothingIsShownOrCorrected(TypoMode mode)
    {
        Decided decided = Decide(Privet(20), "пирвет", mode);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        Assert.Null(decided.Scored);
    }

    [Fact]
    public void AllCaps_DecidesWithTheUnverifiedSet()
    {
        // Evidence 13: typo.auto.verified's 12, not typo.auto.unverified's 14.
        Decided decided = Decide(Privet(13), "ПИРВЕТ", TypoMode.Auto);

        Assert.Equal(new Decision.Hint(NoActionReason.NoCandidate, "ПИРВЕТ", "ПРИВЕТ", "ru", null, new TypoWord("ru", "ПИРВЕТ")), decided.Decision);
        Assert.Equal(ThresholdSetId.TypoAutoUnverified, decided.Scored!.Set);
    }

    [Fact]
    public void AFieldWhoseTextCannotBeRead_DecidesWithTheUnverifiedSet()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Auto, FocusSnapshots.UnreadableTextField);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decided.Decision);
        Assert.Equal(ThresholdSetId.TypoAutoUnverified, convert.ThresholdSet);
        Assert.False(convert.NeedsVerification);
    }

    [Fact]
    public void TheTokensEdges_AreKept()
    {
        // The dot key types . at the end of the token in Russian: the core is пирвет.
        Decision.Convert convert = Assert.IsType<Decision.Convert>(Decide(Privet(20), "пирвет.", TypoMode.Auto).Decision);

        Assert.Equal("привет.", convert.Plan.Text);
        Assert.Equal("пирвет.", convert.Plan.ExpectedText);
    }

    [Fact]
    public void TheObserver_SeesTheTyposTerms_AndTheirEditTerms()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Hint);

        ScoredToken scored = Assert.IsType<ScoredToken>(decided.Scored);
        Assert.Empty(scored.Texts);
        ScoredTypo typo = Assert.Single(Assert.Single(scored.Typos));
        Assert.Equal(new ScoredTypo(new ScoredLayout(Layouts.Russian.Id, "ru", "Cyrillic", new ScoreTerms(20, 0, false)), TypoEditTerm.Plausible, Letters: 6), typo);
        Assert.Equal(new ScoreTerms(0, 0, false), Assert.Single(scored.AsTyped));
    }

    [Theory]
    [InlineData("пирвет.", 6, false)] // The core's letters, not the token's.
    [InlineData("ПИРВЕТ", 6, false)]
    [InlineData("Пирвет", 6, true)]
    public void TheObserver_SeesTheLengthAndCaseOfTheCore(string typed, int letters, bool titleCase)
    {
        // ADR-0074: after Enter, so that a capitalised word is looked at.
        var previous = new Token(Typing.Keys(Layouts.Russian, "мир"), BoundaryKind.Enter, isIncomplete: false);

        ScoredTypo typo = Assert.Single(Assert.Single(Decide(Privet(20), typed, TypoMode.Hint, previous: previous).Scored!.Typos));

        Assert.Equal((letters, titleCase), (typo.Letters, typo.TitleCase));
    }

    [Fact]
    public void AStageReason_IsNoHint()
    {
        // A Title-case core mid-sentence has no typo candidates (ticket 081): nothing is scored.
        Decided decided = Decide(Privet(20), "Пирвет", TypoMode.Auto);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        Assert.Null(decided.Scored);
    }

    // The app profile caps the mode (ticket 085, ADR-0035).

    [Fact]
    public void AProfileWithTypoOff_StopsHintsAndCorrections()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Auto, profile: AppProfile.Default with { Typo = TypoLimit.Off });

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        Assert.Null(decided.Scored);
    }

    [Fact]
    public void AProfileWithTypoHint_GivesAHint_WhereAutoWouldCorrect()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Auto, profile: AppProfile.Default with { Typo = TypoLimit.Hint });

        Assert.Equal(new Decision.Hint(NoActionReason.NoCandidate, "пирвет", "привет", "ru", null, new TypoWord("ru", "пирвет")), decided.Decision);
    }

    [Fact]
    public void AStrictProfile_GivesHintsOnly()
    {
        Decided decided = Decide(Privet(20), "пирвет", TypoMode.Auto, profile: AppProfile.Default with { Mode = ProfileMode.Strict });

        Assert.Equal(new Decision.Hint(NoActionReason.NoCandidate, "пирвет", "привет", "ru", null, new TypoWord("ru", "пирвет")), decided.Decision);
    }

    // The engine (ARCHITECTURE §5.5): a typo correction goes through the correction flow; a hint is counted, the text kept.

    [Fact]
    public void TheEngine_InAuto_AppliesATypoCorrection_AndJournalsItsKind()
    {
        (FakePlatform platform, Engine engine, RecordingDiagnostics diagnostics) = Run("пирвет ", TypoMode.Auto);

        Assert.Equal("привет ", platform.Surface.Text);
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal((CorrectionKind.Typo, "пирвет", "привет", "ru"), (entry.Kind, entry.AsTyped, entry.Text, entry.TargetLanguage));
        Assert.Equal(1, diagnostics.CountOf(CorrectionOutcome.Applied));
        Assert.Equal(0, diagnostics.CountOf(TypoDiagnostic.Hint));
    }

    [Fact]
    public void TheEngine_InHint_CountsTheHint_AndKeepsTheText()
    {
        (FakePlatform platform, Engine engine, RecordingDiagnostics diagnostics) = Run("пирвет ", TypoMode.Hint);

        Assert.Equal("пирвет ", platform.Surface.Text);
        Assert.Empty(engine.Journal.Entries);
        Assert.Equal(1, diagnostics.CountOf(TypoDiagnostic.Hint));
        Assert.Equal(1, diagnostics.CountOf(NoActionReason.NoCandidate));
    }

    [Fact]
    public void TheEngine_ByDefault_Hints()
    {
        Assert.Equal(TypoMode.Hint, EngineSettings.Default.TypoMode);
    }

    private static (FakePlatform Platform, Engine Engine, RecordingDiagnostics Diagnostics) Run(string typed, TypoMode mode)
    {
        var platform = new FakePlatform([Layouts.Russian], Layouts.Russian.Id, new KeystrokeScript().Type(typed, Layouts.Russian));
        platform.Focus.Publish(FocusSnapshots.TextField);
        var diagnostics = new RecordingDiagnostics();
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            Privet(20),
            new TestUserData(),
            new HashSet<string>(["ru"], StringComparer.Ordinal),
            _thresholds,
            diagnostics,
            platform.Time,
            new EngineSettings { TypoMode = mode });

        engine.Run(TestContext.Current.CancellationToken);
        return (platform, engine, diagnostics);
    }

    // ADR-0075 (ticket 129): two neighbouring keys pressed together. привпет: п, whose key neighbours е's, typed right before it.

    [Theory]
    [InlineData(0, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void AnExtraLetter_PressedTogetherWithItsNeighbour_IsCorrected_WhereItWasAHint(int apart, bool corrected)
    {
        // Evidence 15, less 2 times the 2.5 of an extra neighbouring letter: 10, typo.hint's 5; with the sign's 5 it is 15, typo.auto.verified's 12.
        Decision decision = Decide(Privet(15), "привпет", TypoMode.Auto, times: [0, 100, 200, 300, 400, 400 + apart, 600]).Decision;

        Assert.Equal(corrected, decision is Decision.Convert { Kind: CorrectionKind.Typo, Plan.Text: "привет" });
        Assert.Equal(!corrected, decision is Decision.Hint { Suggestion: "привет" });
    }

    [Theory]
    [InlineData("привпет", new[] { 0, 100, 200, 300, 400, 410, 420 })] // Another pair as fast: no finger.
    [InlineData("привпет", new[] { 0, 1, 2, 3, 4, 5, 6 })] // Typed by a program.
    [InlineData("привпет", new[] { 0, 100, 200, 300, 310, 500, 600 })] // в and п together: no neighbours.
    [InlineData("приввет", new[] { 0, 100, 200, 300, 310, 500, 600 })] // A doubled letter.
    [InlineData("пирвет", new[] { 0, 100, 110, 300, 400, 500 })] // A swap.
    [InlineData("привкт", new[] { 0, 100, 200, 300, 400, 500 })] // A wrong letter.
    public void AnyOtherTypo_HasNoSign(string typed, int[] times)
    {
        ScoredToken scored = Assert.IsType<ScoredToken>(Decide(Privet(15), typed, TypoMode.Hint, times: times).Scored);

        Assert.False(Assert.Single(Assert.Single(scored.Typos)).Together);
    }

    [Fact]
    public void TheKeysOfTheEdges_AreNotTheWords()
    {
        // The dot after the word, as fast as the pair: the word's keys alone count.
        ScoredToken scored = Assert.IsType<ScoredToken>(Decide(Privet(15), "привпет.", TypoMode.Hint, times: [0, 100, 200, 300, 400, 410, 600, 605]).Scored);

        Assert.True(Assert.Single(Assert.Single(scored.Typos)).Together);
    }

    private static TestLexicons Privet(byte frequencyClass) => new TestLexicons(("ru", ["привет"])).WithClass("ru", "привет", frequencyClass);

    private static Decided Decide(TestLexicons lexicons, string typed, TypoMode mode, FocusSnapshot? focus = null, AppProfile? profile = null, Token previous = default, int[]? times = null)
    {
        var diagnostics = new RecordingDiagnostics();
        var observer = new RecordingObserver();
        var policy = new DecisionPolicy(
            lexicons,
            new TestUserData(),
            new HashSet<string>(["ru"], StringComparer.Ordinal),
            _thresholds,
            diagnostics,
            observer: observer,
            typoMode: mode);
        Decision decision = policy.Decide(
            new Token(times is null ? Typing.Keys(Layouts.Russian, typed) : Typing.KeysAt(Layouts.Russian, typed, times), BoundaryKind.Space, isIncomplete: false),
            Layouts.Russian.Id,
            [Layouts.Russian],
            focus ?? FocusSnapshots.TextField,
            profile ?? AppProfile.Default,
            contextHistory: [],
            ManualLayouts.None,
            previous);
        return new Decided(decision, Assert.Single(observer.Scored), diagnostics);
    }

    private sealed record Decided(Decision Decision, ScoredToken? Scored, RecordingDiagnostics Diagnostics);

    private sealed class RecordingObserver : IDecisionObserver
    {
        internal List<ScoredToken?> Scored { get; } = [];

        public void Decided(
            Decision decision,
            ScoredToken? scored,
            IReadOnlyList<ScoredPair> pairs,
            TypoStage? typo,
            IReadOnlyList<string> contextHistory,
            IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) => Scored.Add(scored);
    }
}
