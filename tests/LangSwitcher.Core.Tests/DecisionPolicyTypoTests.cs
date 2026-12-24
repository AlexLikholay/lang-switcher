using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The typo stage of the decision policy (ARCHITECTURE §5.7 steps 1–2, ticket 081): after §5.4 left a token alone, the
/// typo candidates of the current layout's language under every hard rule of ADR-0035, or the first rule that rules them
/// out, counted content-free (<see cref="TypoReason"/>). Nothing is scored or converted yet: the decision stays §5.4's, and
/// the observer sees the stage. Russian alone is installed, the lexicon is {ru: привет}, the user has no data, the focus is
/// a text field with no password under the default profile, and the token follows none, unless a test says otherwise.
/// </summary>
public sealed class DecisionPolicyTypoTests
{
    private static readonly TestLexicons _privet = new(("ru", ["привет"]));

    // Candidates.

    [Fact]
    public void AMisspellingInTheCurrentLayout_HasItsTypoCandidates_AndStaysAsTyped()
    {
        Decided decided = Decide(_privet, "пирвет");

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        TypoStage typo = Assert.IsType<TypoStage>(decided.Typo);
        Assert.Null(typo.Reason);
        Assert.Equal([new TypoCandidate("привет", TypoEdit.Swap, 1)], typo.Candidates);
        Assert.DoesNotContain(decided.Diagnostics.Counts.Keys, counted => counted is TypoReason);
    }

    [Fact]
    public void AllCaps_IsATarget_ItsCaseKept()
    {
        Decided decided = Decide(_privet, "ПИРВЕТ");

        Assert.Equal(["ПРИВЕТ"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void AMisspellingBesideOtherLayouts_HasItsTypoCandidates()
    {
        // In US, the keys type gbhdtn, no English word: §5.4 finds no eligible candidate.
        var lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"]));

        Decided decided = Decide(lexicons, "пирвет", installed: [Layouts.Us, Layouts.Russian]);

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decided.Decision);
        Assert.Equal(["привет"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    // The sentence start (ADR-0035): Title case is a target only there.

    [Fact]
    public void TitleCase_FollowingNoToken_IsNoTarget()
    {
        AssertReason(TypoReason.TitleCaseNotAtSentenceStart, Decide(_privet, "Пирвет"));
    }

    [Fact]
    public void TitleCase_MidSentence_IsNoTarget()
    {
        AssertReason(TypoReason.TitleCaseNotAtSentenceStart, Decide(_privet, "Пирвет", previous: Previous("дела", BoundaryKind.Space)));
    }

    [Theory]
    [InlineData("дела.")]
    [InlineData("дела!")]
    [InlineData("дела?")]
    public void TitleCase_AfterATokenThatEndsASentence_FindsTheWordInTitleCase(string previous)
    {
        Decided decided = Decide(_privet, "Пирвет", previous: Previous(previous, BoundaryKind.Space));

        Assert.Equal(["Привет"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void TitleCase_AfterEnter_FindsTheWordInTitleCase()
    {
        Decided decided = Decide(_privet, "Пирвет", previous: Previous("дела", BoundaryKind.Enter));

        Assert.Equal(["Привет"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void TitleCase_AfterAnIncompleteToken_EndedBySpace_IsNoTarget()
    {
        Token previous = new(Typing.Keys(Layouts.Russian, "дела."), BoundaryKind.Space, isIncomplete: true);

        AssertReason(TypoReason.TitleCaseNotAtSentenceStart, Decide(_privet, "Пирвет", previous: previous));
    }

    // The hard rules, each failing one condition only.

    [Fact]
    public void FourLetters_AreTooShort()
    {
        AssertReason(TypoReason.TooShort, Decide(new TestLexicons(("ru", ["стол"])), "сотл"));
    }

    [Fact]
    public void ATokenTheFilterBlocks_HasNone()
    {
        AssertReason(TypoReason.Filtered, Decide(_privet, "пир1вет"));
    }

    [Fact]
    public void AWordOfTheCurrentLanguage_BelowTheVetoFrequency_HasNone()
    {
        // §5.4 vetoes no word under the minimum veto frequency; typo correction leaves a word of any frequency alone.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет", "пирвет"])) { MinVetoFreq = 5 }.WithClass("ru", "пирвет", 1);

        AssertReason(TypoReason.WordOfEnabledLanguage, Decide(lexicons, "пирвет"));
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguageOfTheSameScript_HasNone()
    {
        // Ukrainian робота typed on the Russian layout is one edit from Russian работа.
        var lexicons = new TestLexicons(("ru", ["работа"]), ("uk", ["робота"]));

        AssertReason(TypoReason.WordOfEnabledLanguage, Decide(lexicons, "робота", installed: [Layouts.Russian, Layouts.Ukrainian]));
    }

    [Fact]
    public void AWordOfTheUserLexicon_HasNone()
    {
        AssertReason(TypoReason.WordOfEnabledLanguage, Decide(_privet, "пирвет", new TestUserData().WithWord("ru", "Пирвет")));
    }

    // A left-out apostrophe (ADR-0042): a word whose apostrophe was left out is no typo of another word.

    [Theory]
    [InlineData("thats", "that's", "that")]
    [InlineData("theres", "there's", "there")]
    [InlineData("havent", "haven't", "haven")]
    public void AContractionWithoutItsApostrophe_HasNone(string typed, string contraction, string neighbour)
    {
        var lexicons = new TestLexicons(("en", [contraction, neighbour]));

        AssertReason(TypoReason.LeftOutApostrophe, Decide(lexicons, typed, installed: [Layouts.Us], current: Layouts.Us));
    }

    [Fact]
    public void WithoutTheContractionInTheLexicon_TheNeighbourIsACandidate()
    {
        Decided decided = Decide(new TestLexicons(("en", ["that"])), "thats", installed: [Layouts.Us], current: Layouts.Us);

        Assert.Equal(["that"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void ALeftOutApostrophe_InTitleCase_IsFoundThroughTheLookupForms()
    {
        var lexicons = new TestLexicons(("en", ["they're", "there"]));

        AssertReason(
            TypoReason.LeftOutApostrophe,
            Decide(lexicons, "Theyre", installed: [Layouts.Us], current: Layouts.Us, previous: new Token(Typing.Keys(Layouts.Us, "so."), BoundaryKind.Space, isIncomplete: false)));
    }

    [Fact]
    public void ALeftOutApostrophe_OfAUserLexiconWord_HasNone()
    {
        AssertReason(
            TypoReason.LeftOutApostrophe,
            Decide(new TestLexicons(("en", ["there"])), "theyre", new TestUserData().WithWord("en", "They're"), installed: [Layouts.Us], current: Layouts.Us));
    }

    [Fact]
    public void ALeftOutApostrophe_InUkrainian_HasNone()
    {
        var lexicons = new TestLexicons(("uk", ["пам'ять", "памяті"]));

        AssertReason(TypoReason.LeftOutApostrophe, Decide(lexicons, "память", installed: [Layouts.Ukrainian], current: Layouts.Ukrainian));
    }

    [Fact]
    public void ALeftOutHyphen_IsNoRule_OnlyTheApostropheIs()
    {
        // re-sign is a word, but the rule inserts only an apostrophe (decision of the user, 2026-12-16).
        Decided decided = Decide(new TestLexicons(("en", ["re-sign", "resigns"])), "resign", installed: [Layouts.Us], current: Layouts.Us);

        Assert.Equal(["resigns"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void AnApostropheAtAnEdge_IsNoLeftOutApostrophe()
    {
        // 'thats and thats' are no inner insertions: in-word characters never stand at an edge.
        Decided decided = Decide(new TestLexicons(("en", ["'thats", "thats'", "that"])), "thats", installed: [Layouts.Us], current: Layouts.Us);

        Assert.Equal(["that"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void ALanguageWithoutAnApostrophe_IsNotAffected()
    {
        // Russian's in-word characters have no apostrophe: no form is looked up with one.
        var lexicons = new TestLexicons(("ru", ["привет", "пир'вет"]));

        Assert.Equal(["привет"], Decide(lexicons, "пирвет").Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void AnExactEligibleCandidate_ThatDoesNotConvert_HasNone()
    {
        // ghbdsn on US types привыт in Russian and привіт in Ukrainian: ambiguous, and no typo replaces an exact conversion.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Decided decided = Decide(lexicons, "ghbdsn", installed: installed, current: Layouts.Us);

        Assert.Equal(new Decision.NoAction(NoActionReason.Ambiguous), decided.Decision);
        AssertReason(TypoReason.ExactCandidate, decided);
    }

    [Theory]
    [InlineData("зривет")]
    [InlineData("рпивет")]
    public void AnEditOfTheFirstLetter_FindsNoCandidate(string typed)
    {
        AssertReason(TypoReason.NoTypoCandidate, Decide(_privet, typed));
    }

    [Fact]
    public void ASpellingVariantOnlyEdit_FindsNoCandidate_InRussian()
    {
        AssertReason(TypoReason.NoTypoCandidate, Decide(new TestLexicons(("ru", ["зелёный"])), "зеленый"));
    }

    [Fact]
    public void ASpellingVariantOnlyEdit_FindsNoCandidate_InUkrainian()
    {
        AssertReason(
            TypoReason.NoTypoCandidate,
            Decide(new TestLexicons(("uk", ["аґрус"])), "агрус", installed: [Layouts.Ukrainian], current: Layouts.Ukrainian));
    }

    [Fact]
    public void ATypoException_ForTheWord_InAnyCase_HasNone()
    {
        AssertReason(TypoReason.TypoException, Decide(_privet, "пирвет", new TestUserData().WithTypoException("ru", "ПИРВЕТ")));
    }

    [Fact]
    public void ATypoException_OfAnotherLanguage_BlocksNothing()
    {
        Decided decided = Decide(_privet, "пирвет", new TestUserData().WithTypoException("uk", "пирвет"));

        Assert.Equal(["привет"], decided.Typo!.Candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void AnUnknownPasswordStatus_ThatTheProfileAllows_HasNone()
    {
        // The privacy rule (ADR-0035): positive evidence of no password field, whatever the profile allows.
        AppProfile allowing = AppProfile.Default with { PasswordUnknown = PasswordUnknownPolicy.Allow };

        Decided decided = Decide(_privet, "пирвет", focus: FocusSnapshots.UnknownField, profile: allowing);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decided.Decision);
        AssertReason(TypoReason.NotNotPassword, decided);
    }

    // Where the stage does not run.

    [Fact]
    public void AConversion_HasNoTypoStage()
    {
        var lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"]));

        Decided decided = Decide(lexicons, "ghbdtn", installed: [Layouts.Us, Layouts.Russian], current: Layouts.Us);

        Assert.IsType<Decision.Convert>(decided.Decision);
        Assert.Null(decided.Typo);
    }

    [Fact]
    public void AnIncompleteToken_HasNoTypoStage()
    {
        Decided decided = Decide(_privet, "пирвет", incomplete: true);

        Assert.Equal(new Decision.NoAction(NoActionReason.Incomplete), decided.Decision);
        Assert.Null(decided.Typo);
        Assert.DoesNotContain(decided.Diagnostics.Counts.Keys, counted => counted is TypoReason);
    }

    // The engine.

    [Fact]
    public void TheEngine_GivesTheTokenBefore_SoThatTitleCaseAtASentenceStartIsATarget()
    {
        var platform = new FakePlatform([Layouts.Russian], Layouts.Russian.Id, new KeystrokeScript().Type("Как дела. Пирвет ", Layouts.Russian));
        platform.Focus.Publish(FocusSnapshots.TextField);
        var observer = new RecordingObserver();
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            new TestLexicons(("ru", ["привет", "как", "дела"])),
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Fixture,
            NoDiagnostics.Instance,
            platform.Time,
            new EngineSettings { Observer = observer });

        engine.Run(TestContext.Current.CancellationToken);

        Assert.Equal("Как дела. Пирвет ", platform.Surface.Text);
        Assert.Equal(["Привет"], observer.Typos[^1]!.Candidates.Select(candidate => candidate.Word));
    }

    private static void AssertReason(TypoReason reason, Decided decided)
    {
        Assert.Equal(new TypoStage(reason, []), decided.Typo, TypoStageComparer.Instance);
        Assert.Equal(1, decided.Diagnostics.CountOf(reason));
        Assert.Single(decided.Diagnostics.Counts.Keys, counted => counted is TypoReason);
    }

    private static Decided Decide(
        TestLexicons lexicons,
        string typed,
        TestUserData? userData = null,
        LayoutInfo[]? installed = null,
        LayoutInfo? current = null,
        FocusSnapshot? focus = null,
        AppProfile? profile = null,
        Token previous = default,
        bool incomplete = false)
    {
        installed ??= [Layouts.Russian];
        current ??= Layouts.Russian;
        var diagnostics = new RecordingDiagnostics();
        var observer = new RecordingObserver();
        var policy = new DecisionPolicy(
            lexicons,
            userData ?? new TestUserData(),
            installed.Select(layout => layout.Language).ToHashSet(StringComparer.Ordinal),
            TestThresholds.Lowest,
            diagnostics,
            observer: observer);
        Decision decision = policy.Decide(
            new Token(Typing.Keys(current, typed), BoundaryKind.Space, incomplete),
            current.Id,
            installed,
            focus ?? FocusSnapshots.TextField,
            profile ?? AppProfile.Default,
            contextHistory: [],
            ManualLayouts.None,
            previous);
        return new Decided(decision, Assert.Single(observer.Typos), diagnostics);
    }

    /// <summary>A token typed on the Russian layout before the one decided, ended by a boundary.</summary>
    private static Token Previous(string typed, BoundaryKind boundary) => new(Typing.Keys(Layouts.Russian, typed), boundary, isIncomplete: false);

    private sealed record Decided(Decision Decision, TypoStage? Typo, RecordingDiagnostics Diagnostics);

    private sealed class RecordingObserver : IDecisionObserver
    {
        internal List<TypoStage?> Typos { get; } = [];

        public void Decided(
            Decision decision,
            ScoredToken? scored,
            IReadOnlyList<ScoredPair> pairs,
            TypoStage? typo,
            IReadOnlyList<string> contextHistory,
            IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) => Typos.Add(typo);
    }

    /// <summary>Stages compared by value, their candidates element by element.</summary>
    private sealed class TypoStageComparer : IEqualityComparer<TypoStage?>
    {
        internal static TypoStageComparer Instance { get; } = new();

        public bool Equals(TypoStage? x, TypoStage? y) =>
            x is null ? y is null : y is not null && x.Reason == y.Reason && x.Candidates.SequenceEqual(y.Candidates);

        public int GetHashCode(TypoStage? obj) => 0;
    }
}
