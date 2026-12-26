using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Combined correction (ARCHITECTURE §5.7, ADR-0035, ticket 083): a candidate layout's rendering edited once
/// (<c>gbhdtn</c> on US renders <c>пирвет</c> in Russian → <c>привет</c>), only where no candidate layout types an eligible
/// word without an edit, decided with the <c>combined.*</c> sets, in one Margin with the current language's typo candidates,
/// switching the layout as a conversion does. US and Russian are installed unless a test says otherwise; Russian's lexicon is
/// {привет: class 20}, English's {hello}; the character model tells no word from another; the layout sets are the lowest,
/// typo.hint (5, 1), typo.auto.verified (12, 2), typo.auto.unverified (14, 3), and the combined sets the same unless a test
/// says otherwise; <c>w5</c> 2.
/// </summary>
public sealed class DecisionPolicyCombinedTests
{
    private static readonly TypoThresholdSets _typo = new(new(5, 1), new(12, 2), new(14, 3));

    [Fact]
    public void ACombinedCandidate_IsCorrected_AndTheLayoutSwitched()
    {
        Decided decided = Decide("gbhdtn");

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decided.Decision);
        Assert.Equal(CorrectionKind.Typo, convert.Kind);
        Assert.Equal("ru", convert.TargetLanguage);
        Assert.Equal(ThresholdSetId.CombinedAutoVerified, convert.ThresholdSet);
        Assert.True(convert.NeedsVerification);
        Assert.Equal(new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, expectedText: "gbhdtn"), convert.Plan);
    }

    [Fact]
    public void TheStage_FindsTheCombinedCandidate_InItsLayout()
    {
        TypoStage stage = Assert.IsType<TypoStage>(Decide("gbhdtn", mode: TypoMode.Off).Stage);

        Assert.Null(stage.Reason);
        Assert.Empty(stage.Candidates);
        CombinedTypoCandidate combined = Assert.Single(stage.Combined);
        Assert.Equal((Layouts.Russian.Id, "привет", TypoEdit.Swap), (combined.Layout, combined.Candidate.Word, combined.Candidate.Edit));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void AnExtraLetter_PressedTogetherWithItsNeighbour_IsCorrected_WhereItWasAHint(int apart, bool corrected)
    {
        // ADR-0075: ghbdgtn types привпет in Russian. Evidence 20 − 2 · 2.5 = 15, with the sign's 5 it is 20: between the sets' 18.
        TypoThresholdSets sets = new(new(5, 1), new(18, 2), new(19, 3));
        Decided decided = Decide("ghbdgtn", thresholds: TestThresholds.WithTypo(_typo, editWeight: 2, combined: sets, together: 5), times: [0, 100, 200, 300, 400, 400 + apart, 600]);

        Assert.Equal(corrected, decided.Decision is Decision.Convert { Kind: CorrectionKind.Typo, Plan.Text: "привет" });
        Assert.Equal(!corrected, decided.Decision is Decision.Hint { Suggestion: "привет" });
    }

    [Fact]
    public void WhereACandidateLayoutTypesAnEligibleWord_NoCombinedCandidateIsFound()
    {
        // Ukrainian types the same keys as пирвет too, a word of its lexicon here: an exact conversion, which the layout
        // sets keep from converting. No typo of it is looked for.
        var unreachable = new ThresholdSet(1000, 1000);
        var thresholds = new Thresholds(new ScoringWeights(1, 1, 1, 1, 2), unreachable, unreachable, unreachable, unreachable, unreachable, _typo, _typo);

        Decided decided = Decide(
            "gbhdtn",
            Lexicons(uk: "пирвет"),
            installed: [Layouts.Us, Layouts.Russian, Layouts.Ukrainian],
            thresholds: thresholds);

        Assert.Equal(new Decision.NoAction(NoActionReason.InsufficientEvidence), decided.Decision);
        Assert.Equal(TypoReason.ExactCandidate, decided.Stage!.Reason);
        Assert.Empty(decided.Stage.Combined);
    }

    [Fact]
    public void BetweenTheTypoAndTheCombinedAutoSets_ACombinedCandidateIsOnlyAHint()
    {
        // Evidence 20: typo.auto.verified's 12, not combined.auto.verified's 30.
        TypoThresholdSets combined = new(new(5, 1), new(30, 2), new(32, 3));

        Decided decided = Decide("gbhdtn", combined: combined);

        Assert.Equal(new Decision.Hint(NoActionReason.NotEligible, "gbhdtn", "привет", "ru", Layouts.Russian.Id, new TypoWord("en", "gbhdtn")), decided.Decision);
    }

    [Fact]
    public void BelowTheCombinedHintSet_ACombinedCandidateIsNoHint()
    {
        // Evidence 20: typo.hint's 5, not combined.hint's 25.
        TypoThresholdSets combined = new(new(25, 1), new(30, 2), new(32, 3));

        Decided decided = Decide("gbhdtn", combined: combined);

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decided.Decision);
        Assert.Equal(1, decided.Diagnostics.CountOf(TypoReason.InsufficientEvidence));
    }

    [Fact]
    public void AllCaps_DecidesWithTheUnverifiedCombinedSet()
    {
        Decision.Convert convert = Assert.IsType<Decision.Convert>(Decide("GBHDTN").Decision);

        Assert.Equal(ThresholdSetId.CombinedAutoUnverified, convert.ThresholdSet);
        Assert.Equal("ПРИВЕТ", convert.Plan.Text);
        Assert.False(convert.NeedsVerification);
    }

    [Theory]
    [InlineData("ghndtn", TypoEditTerm.WrongNeighbouringLetter)] // пртвет: т typed for и, keys n and b, neighbours.
    [InlineData("ghzdtn", TypoEditTerm.WrongDistantLetter)] // прявет: я typed for и, keys z and b, far apart.
    public void TheEditTerm_IsJudgedInTheCandidatesLayout(string typed, double edit)
    {
        // On US's map Cyrillic letters have no key: there the edit would be far whatever it is.
        ScoredTypo typo = Assert.Single(Assert.Single(Decide(typed).Scored!.Typos));

        Assert.Equal(edit, typo.Edit);
        Assert.Equal(Layouts.Russian.Id, typo.Layout.Layout);
        Assert.Equal("ru", typo.Layout.Language);
    }

    [Theory]
    [InlineData("ghbdtn/", true)] // привет. in Russian, ghbdtn/ on US.
    [InlineData("ghbdtn.", false)] // приветю in Russian, ghbdtn. on US.
    public void ATitleCaseCombinedCandidate_ReadsTheSentenceStart_InItsLayout(string previous, bool found)
    {
        Decided decided = Decide("Gbhdtn", previous: new Token(Typing.Keys(Layouts.Us, previous), BoundaryKind.Space, isIncomplete: false));

        if (found)
        {
            Assert.Equal("Привет", Assert.IsType<Decision.Convert>(decided.Decision).Plan.Text);
        }
        else
        {
            // On US the token before ends in a dot: English's own typo candidates were looked for (none), the latest reason.
            Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decided.Decision);
            Assert.Equal(TypoReason.NoTypoCandidate, decided.Stage!.Reason);
            Assert.Empty(decided.Stage.Combined);
        }
    }

    [Fact]
    public void ATitleCaseToken_WithNoTokenBefore_HasNoCandidateInAnyLayout()
    {
        Decided decided = Decide("Gbhdtn");

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decided.Decision);
        Assert.Equal(TypoReason.TitleCaseNotAtSentenceStart, decided.Stage!.Reason);
    }

    [Fact]
    public void ACombinedCandidateAndATypoOfTheCurrentLanguage_CompeteInOneMargin()
    {
        // gbhdtm: m typed for n, neighbouring keys: −2 times w5's 2 (ADR-0074), so of class 24 it scores as привет of class 20, letters swapped.
        Decided decided = Decide("gbhdtn", Lexicons(en: "gbhdtm", enClass: 24));

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decided.Decision);
        Assert.Equal(2, decided.Scored!.Typos.Length);
        Assert.Equal(1, decided.Diagnostics.CountOf(TypoReason.Ambiguous));
    }

    [Fact]
    public void EachScoredCandidate_NamesItsCandidateOfTheStage()
    {
        // Ticket 084: calibration tells which typo text is a token's original by the stage's candidate each scored candidate
        // stands for: the current language's in their order, then the combined ones after them.
        Decided decided = Decide("gbhdtn", Lexicons(en: "gbhdtm", enClass: 20));

        Assert.Equal([[(0, false)], [(1, true)]], decided.Scored!.Typos.Select(text => text.Select(typo => (typo.Candidate, typo.Combined)).ToArray()).ToArray());
        Assert.Equal(("gbhdtm", "привет"), (decided.Stage!.Candidates[0].Word, decided.Stage.Combined[0].Candidate.Word));
    }

    [Fact]
    public void ATypoOfTheCurrentLanguage_ThatWins_KeepsTheLayout()
    {
        Decided decided = Decide("gbhdtn", Lexicons(en: "gbhdtm", enClass: 40));

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decided.Decision);
        Assert.Equal(("en", "gbhdtm", ThresholdSetId.TypoAutoVerified), (convert.TargetLanguage, convert.Plan.Text, convert.ThresholdSet));
        Assert.Null(convert.Plan.TargetLayout);
    }

    [Fact]
    public void IdenticalCombinedTexts_AreOneText_AndTheLayoutIsKept_WhereNothingTellsWhich()
    {
        // Russian and Russian (Typewriter) type the same letters: one text with two layouts (ADR-0026).
        Decided decided = Decide("gbhdtn", installed: [Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decided.Decision);
        Assert.Equal(("ru", "привет"), (convert.TargetLanguage, convert.Plan.Text));
        Assert.Null(convert.Plan.TargetLayout);
        Assert.Equal(2, Assert.Single(decided.Scored!.Typos).Length);
    }

    [Fact]
    public void IdenticalCombinedTexts_SwitchToTheLastManualLayoutOfTheirScript()
    {
        Decided decided = Decide(
            "gbhdtn", installed: [Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter], lastManualLayouts: ManualLayouts.Of(Layouts.RussianTypewriter));

        Assert.Equal(Layouts.RussianTypewriter.Id, Assert.IsType<Decision.Convert>(decided.Decision).Plan.TargetLayout);
    }

    [Fact]
    public void AnExceptionForTheKeys_KeepsItsLayoutFromCombinedCandidates()
    {
        var userData = new TestUserData().WithException(Typing.Keys(Layouts.Us, "gbhdtn"), "en", "ru");

        Decided decided = Decide("gbhdtn", userData: userData);

        Assert.Equal(new Decision.NoAction(NoActionReason.Exception), decided.Decision);
        Assert.Equal(TypoReason.NoTypoCandidate, decided.Stage!.Reason);
    }

    [Fact]
    public void ATypoExceptionForTheAsTypedWord_BlocksCombinedCandidates()
    {
        Decided decided = Decide("gbhdtn", userData: new TestUserData().WithTypoException("en", "gbhdtn"));

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decided.Decision);
        Assert.Equal(TypoReason.TypoException, decided.Stage!.Reason);
    }

    [Fact]
    public void TheConversion_CarriesTheLayoutExceptionsItsUndoRecords()
    {
        Decision.Convert convert = Assert.IsType<Decision.Convert>(Decide("gbhdtn").Decision);

        UndoException exception = Assert.Single(convert.CombinedExceptions!);
        Assert.Equal(("en", "ru"), (exception.FromLanguage, exception.ToLanguage));
        Assert.Equal(WithoutTime(Typing.Keys(Layouts.Us, "gbhdtn")), WithoutTime(exception.CoreKeys));

        // Ticket 085: the typo exception "never like this" records, of the as-typed word in the current language.
        Assert.Equal(new TypoWord("en", "gbhdtn"), convert.TypoException);
    }

    // The engine (ARCHITECTURE §5.5, §5.6): a combined correction switches the layout; its undo records the layout exception.

    [Fact]
    public void TheEngine_AppliesACombinedCorrection_AndItsUndoRecordsTheLayoutException()
    {
        var userData = new TestUserData();
        var script = new KeystrokeScript().Type("gbhdtn ", Layouts.Us).Undo().Type(" gbhdtn ", Layouts.Us);
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Us.Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            Lexicons(),
            userData,
            new HashSet<string>(["en", "ru"], StringComparer.Ordinal),
            Thresholds(),
            new RecordingDiagnostics(),
            platform.Time,
            new EngineSettings { TypoMode = TypoMode.Auto, UndosBeforeException = 1 });

        engine.Run(TestContext.Current.CancellationToken);

        // Corrected, undone, then the same keys stay as typed.
        Assert.Equal("gbhdtn gbhdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        (Keystroke[] keys, string from, string to, ExceptionSource source) = Assert.Single(userData.Exceptions);
        Assert.Equal(WithoutTime(Typing.Keys(Layouts.Us, "gbhdtn")), WithoutTime(keys));
        Assert.Equal(("en", "ru", ExceptionSource.Undo), (from, to, source));
        Assert.Empty(userData.TypoExceptions);
        Assert.Equal(
            [(CorrectionKind.Typo, false, "привет"), (CorrectionKind.Typo, true, "gbhdtn")],
            engine.Journal.Entries.Select(entry => (entry.Kind, entry.IsUndo, entry.Text)));
    }

    private static Keystroke[] WithoutTime(IEnumerable<Keystroke> keys) => [.. keys.Select(key => key with { TimestampMs = 0 })];

    /// <summary>The lexicons of the tests, with an English and a Ukrainian word of class 20 or the class given added.</summary>
    // A left-out apostrophe (ADR-0042), judged per layout like the other rules.

    [Fact]
    public void ACandidateLayoutsRendering_WithALeftOutApostrophe_HasNoCombinedCandidate()
    {
        // gfvznm on US renders память in Ukrainian: пам'ять with its apostrophe left out, not a typo of памяті.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["пам'ять", "памяті"])).WithClass("uk", "памяті", 20);

        Decided decided = Decide("gfvznm", lexicons, installed: [Layouts.Us, Layouts.Ukrainian], mode: TypoMode.Off);

        // The Ukrainian layout stops at the left-out apostrophe; the stage's reason is the latest any layout reached, US's.
        Assert.Equal(TypoReason.NoTypoCandidate, decided.Stage!.Reason);
        Assert.Empty(decided.Stage.Combined);
    }

    [Fact]
    public void WithoutTheApostropheForm_TheCandidateLayoutsNeighbourIsACombinedCandidate()
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["памяті"])).WithClass("uk", "памяті", 20);

        Decided decided = Decide("gfvznm", lexicons, installed: [Layouts.Us, Layouts.Ukrainian], mode: TypoMode.Off);

        Assert.Equal("памяті", Assert.Single(decided.Stage!.Combined).Candidate.Word);
    }

    private static TestLexicons Lexicons(string? en = null, byte enClass = 20, string? uk = null)
    {
        var lexicons = new TestLexicons(("en", en is null ? ["hello"] : ["hello", en]), ("ru", ["привет"]), ("uk", uk is null ? ["так"] : ["так", uk]))
            .WithClass("ru", "привет", 20);
        _ = en is null ? lexicons : lexicons.WithClass("en", en, enClass);
        return uk is null ? lexicons : lexicons.WithClass("uk", uk, 20);
    }

    private static Thresholds Thresholds(TypoThresholdSets? combined = null) => TestThresholds.WithTypo(_typo, editWeight: 2, combined: combined ?? _typo);

    private static Decided Decide(
        string typed,
        TestLexicons? lexicons = null,
        TestUserData? userData = null,
        LayoutInfo[]? installed = null,
        TypoThresholdSets? combined = null,
        Thresholds? thresholds = null,
        TypoMode mode = TypoMode.Auto,
        Token previous = default,
        IReadOnlyDictionary<string, ManualLayout>? lastManualLayouts = null,
        int[]? times = null)
    {
        var diagnostics = new RecordingDiagnostics();
        var observer = new RecordingObserver();
        var policy = new DecisionPolicy(
            lexicons ?? Lexicons(),
            userData ?? new TestUserData(),
            new HashSet<string>(["en", "ru", "uk"], StringComparer.Ordinal),
            thresholds ?? Thresholds(combined),
            diagnostics,
            observer: observer,
            typoMode: mode);
        Decision decision = policy.Decide(
            new Token(times is null ? Typing.Keys(Layouts.Us, typed) : Typing.KeysAt(Layouts.Us, typed, times), BoundaryKind.Space, isIncomplete: false),
            Layouts.Us.Id,
            installed ?? [Layouts.Us, Layouts.Russian],
            FocusSnapshots.TextField,
            AppProfile.Default,
            contextHistory: [],
            lastManualLayouts ?? ManualLayouts.None,
            previous);
        (ScoredToken? scored, TypoStage? stage) = Assert.Single(observer.Decisions);
        return new Decided(decision, scored, stage, diagnostics);
    }

    private sealed record Decided(Decision Decision, ScoredToken? Scored, TypoStage? Stage, RecordingDiagnostics Diagnostics);

    private sealed class RecordingObserver : IDecisionObserver
    {
        internal List<(ScoredToken? Scored, TypoStage? Stage)> Decisions { get; } = [];

        public void Decided(
            Decision decision,
            ScoredToken? scored,
            IReadOnlyList<ScoredPair> pairs,
            TypoStage? typo,
            IReadOnlyList<string> contextHistory,
            IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) => Decisions.Add((scored, typo));
    }
}
