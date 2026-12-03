using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The decision policy's scoring and thresholds (ARCHITECTURE §5.4 steps 6, 7 and 10, ADR-0005, ADR-0023, ADR-0024,
/// ticket 024). The eligible text candidates and the as-typed text are scored: the best text converts when its Evidence
/// over the as-typed text reaches the threshold set's <c>T_act</c> and its Margin over the second text <c>T_margin</c>
/// (+∞ with one text). The as-typed text scores as the best of its readings in the current language, its own core and
/// each eligible candidate's core keys rendered there; a text candidate as the best of its layouts. The threshold set is
/// the app profile's for the focus (verified where the text before the caret can be read) and for the case of the
/// as-typed core (ALL CAPS: unverified). Golden cases run on fixture data with the committed thresholds; the others author
/// their thresholds, with weights of 1 and character models that tell no word from another unless a test says otherwise.
/// </summary>
public sealed class DecisionPolicyScoringTests
{
    private static readonly TestLexicons _golden = new(("ru", ["привет"]), ("en", ["hello"]));

    /// <summary>Enough for an Evidence of 1 on the verified path of the normal profile, too little elsewhere.</summary>
    private static readonly Thresholds _verifiedOnly = TestThresholds.With(
        normalVerified: new ThresholdSet(1, double.Epsilon),
        normalUnverified: new ThresholdSet(2, double.Epsilon),
        strictVerified: new ThresholdSet(2, double.Epsilon),
        strictUnverified: new ThresholdSet(2, double.Epsilon));

    // Golden cases with the committed thresholds.

    [Theory]
    [InlineData("Normal", true)]
    [InlineData("Normal", false)]
    [InlineData("Strict", true)]
    [InlineData("Strict", false)]
    public void GhbdtnTypedOnUs_ConvertsToPrivet_WithTheCommittedThresholds_InEverySet(string mode, bool canReadText)
    {
        Decision decision = Decide(Fixture(), "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], TestThresholds.Committed, Focus(canReadText), Profile(mode));

        Assert.Equal(new Decision.Convert(new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn")), decision);
    }

    [Fact]
    public void RuddshchTypedOnRussian_ConvertsToHello_WithTheCommittedThresholds()
    {
        Decision decision = Decide(Fixture(), "руддщ", Layouts.Russian, [Layouts.Us, Layouts.Russian], TestThresholds.Committed);

        Assert.Equal(new Decision.Convert(new ReplacementPlan(5, "hello", BoundaryKind.Space, Layouts.Us.Id, "руддщ")), decision);
    }

    [Fact]
    public void TwoTextsThatScoreAlmostAlike_AreAmbiguous_WithTheCommittedThresholds()
    {
        // ghbdsn types привыт in Russian (a made-up word here, class 14) and привіт in Ukrainian (class 15): their scores
        // are 1.3 apart, under the margin threshold.
        Decision decision = Decide(
            Fixture(("ru", "привыт", 14, -2.3)), "ghbdsn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], TestThresholds.Committed);

        Assert.Equal(new Decision.NoAction(NoActionReason.Ambiguous), decision);
    }

    [Fact]
    public void OfTwoTexts_TheOneThatScoresClearlyHigher_Converts_WithTheCommittedThresholds()
    {
        // привыт is a rare word here (class 2): привіт scores 13.3 higher.
        Decision decision = Decide(
            Fixture(("ru", "привыт", 2, -2.3)), "ghbdsn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], TestThresholds.Committed);

        Assert.Equal(new Decision.Convert(new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn")), decision);
    }

    [Theory]
    [InlineData(10, false)]
    [InlineData(14, true)]
    public void AWordOfTheCurrentLanguageUnderTheVeto_StaysAsTyped_UnlessTheCandidateScoresClearlyHigher(byte candidateClass, bool converts)
    {
        // her is an English word of class 4, under the veto's frequency 6: as likely as рук under the character models,
        // so Evidence is the difference of their classes, 6 or 10, against 8 in the committed set.
        TestLexicons lexicons = Words(minVetoFreq: 6, ("en", "her", 4, -2), ("ru", "рук", candidateClass, -2));

        Decision decision = Decide(lexicons, "her", Layouts.Us, [Layouts.Us, Layouts.Russian], TestThresholds.Committed);

        Decision expected = converts
            ? new Decision.Convert(new ReplacementPlan(3, "рук", BoundaryKind.Space, Layouts.Russian.Id, "her"))
            : new Decision.NoAction(NoActionReason.InsufficientEvidence);
        Assert.Equal(expected, decision);
    }

    // What is scored.

    [Theory]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void TheAsTypedText_ScoresAsTheBestOfItsReadings(double act, bool converts)
    {
        // бкот typed in Russian is ,rjn on US, whose core rjn is an English word here (class 9). The keys of that core type
        // кот in Russian, a Russian word under the veto's frequency (class 3): the as-typed text scores 3, its own core бкот
        // none, so Evidence is 6, not 9.
        TestLexicons lexicons = new TestLexicons(("en", ["rjn"]), ("ru", ["кот"])) { MinVetoFreq = 5 }.WithClass("en", "rjn", 9).WithClass("ru", "кот", 3);

        Decision decision = Decide(lexicons, "бкот", Layouts.Russian, [Layouts.Us, Layouts.Russian], TestThresholds.Uniform(new ThresholdSet(act, double.Epsilon)));

        Decision expected = converts
            ? new Decision.Convert(new ReplacementPlan(4, ",rjn", BoundaryKind.Space, Layouts.Us.Id, "бкот"))
            : new Decision.NoAction(NoActionReason.InsufficientEvidence);
        Assert.Equal(expected, decision);
    }

    [Theory]
    [InlineData(2, 12)]
    [InlineData(12, 2)]
    public void ATextCandidateOfSeveralLayouts_ScoresAsItsBestLayout(byte russianClass, byte ukrainianClass)
    {
        // nfr types так in Russian and in Ukrainian; one of the two lexicons has it at class 12, the other at class 2.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"]))
            .WithClass("ru", "так", russianClass)
            .WithClass("uk", "так", ukrainianClass);

        Decision decision = Decide(
            lexicons, "nfr", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], TestThresholds.Uniform(new ThresholdSet(10, double.Epsilon)));

        Assert.Equal(new Decision.Convert(new ReplacementPlan(3, "так", BoundaryKind.Space, targetLayout: null, "nfr")), decision);
    }

    [Theory]
    [InlineData(1, 3, "привіт", "00000422")]
    [InlineData(3, 1, "привыт", "00000419")]
    public void TheBestTextConverts_WhereverItsLayoutIsInstalled(byte russianClass, byte ukrainianClass, string text, string layout)
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"]))
            .WithClass("ru", "привыт", russianClass)
            .WithClass("uk", "привіт", ukrainianClass);

        Decision decision = Decide(lexicons, "ghbdsn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], TestThresholds.Lowest);

        Assert.Equal(new Decision.Convert(new ReplacementPlan(6, text, BoundaryKind.Space, new LayoutId(layout), "ghbdsn")), decision);
    }

    // The thresholds: Evidence ≥ T_act and Margin ≥ T_margin.

    [Fact]
    public void EvidenceAtTheActionThreshold_Converts_AndBelowIt_IsInsufficientEvidence()
    {
        // привет scores 1 (class 1), ghbdtn 0 (no word): Evidence 1.
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.IsType<Decision.Convert>(Decide(_golden, "ghbdtn", Layouts.Us, installed, TestThresholds.Uniform(new ThresholdSet(1, double.Epsilon))));
        Assert.Equal(
            new Decision.NoAction(NoActionReason.InsufficientEvidence),
            Decide(_golden, "ghbdtn", Layouts.Us, installed, TestThresholds.Uniform(new ThresholdSet(Math.BitIncrement(1.0), double.Epsilon))));
    }

    [Fact]
    public void AMarginAtTheMarginThreshold_Converts_AndBelowIt_IsAmbiguous()
    {
        // привіт scores 3, привыт 1: Margin 2.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"])).WithClass("uk", "привіт", 3);
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.IsType<Decision.Convert>(Decide(lexicons, "ghbdsn", Layouts.Us, installed, TestThresholds.Uniform(new ThresholdSet(double.Epsilon, 2))));
        Assert.Equal(
            new Decision.NoAction(NoActionReason.Ambiguous),
            Decide(lexicons, "ghbdsn", Layouts.Us, installed, TestThresholds.Uniform(new ThresholdSet(double.Epsilon, Math.BitIncrement(2.0)))));
    }

    [Fact]
    public void TooLittleEvidence_IsTheReason_ThoughTheMarginIsTooSmallToo()
    {
        // привіт scores 3, привыт 1, ghbdsn none: Evidence 3 and Margin 2, both under thresholds of 4. Evidence is judged
        // first: no tie-break of the two texts (ticket 025) could make up for it.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"])).WithClass("uk", "привіт", 3);

        Decision decision = Decide(
            lexicons, "ghbdsn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], TestThresholds.Uniform(new ThresholdSet(4, 4)));

        Assert.Equal(new Decision.NoAction(NoActionReason.InsufficientEvidence), decision);
    }

    [Fact]
    public void OneTextCandidate_HasAnInfiniteMargin()
    {
        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], TestThresholds.Uniform(new ThresholdSet(double.Epsilon, double.MaxValue)));

        Assert.IsType<Decision.Convert>(decision);
    }

    [Fact]
    public void ScoresThatCannotBeCompared_ConvertNothing()
    {
        // Both character models find their text impossible: neither text has a score, so the Evidence is not a number,
        // which reaches no threshold.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"]))
            .WithLogProb("en", "ghbdtn", double.NegativeInfinity)
            .WithLogProb("ru", "привет", double.NegativeInfinity);

        Decision decision = Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], TestThresholds.Lowest);

        Assert.Equal(new Decision.NoAction(NoActionReason.InsufficientEvidence), decision);
    }

    [Theory]
    [InlineData("en", "ghbdtn", double.NegativeInfinity)]
    [InlineData("ru", "привет", double.NegativeInfinity)]
    [InlineData("ru", "привет", 0.5)]
    public void AReadingWhoseLogProbabilityIsOutsideTheModelsContract_HasNoScore_SoNothingConverts(string language, string word, double logProb)
    {
        // An as-typed text that the model finds impossible would otherwise give the candidate an infinite Evidence, which
        // passes every threshold; a candidate likelier than certain would score higher than any other.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"])).WithLogProb(language, word, logProb);

        Decision decision = Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], TestThresholds.Lowest);

        Assert.Equal(new Decision.NoAction(NoActionReason.InsufficientEvidence), decision);
    }

    [Fact]
    public void ASecondTextWithoutAScore_LeavesTheMarginUnknown_SoNothingConverts()
    {
        // ghbdsn types привыт in Russian and привіт in Ukrainian, which the Ukrainian model finds impossible.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"]))
            .WithLogProb("uk", "привіт", double.NegativeInfinity);

        Decision decision = Decide(lexicons, "ghbdsn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], TestThresholds.Lowest);

        Assert.Equal(new Decision.NoAction(NoActionReason.Ambiguous), decision);
    }

    // The threshold set: the profile's mode, the verification path and the case.

    [Fact]
    public void WhereTheTextCannotBeRead_TheUnverifiedSetDecides()
    {
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.IsType<Decision.Convert>(Decide(_golden, "ghbdtn", Layouts.Us, installed, _verifiedOnly, FocusSnapshots.TextField));
        Assert.Equal(
            new Decision.NoAction(NoActionReason.InsufficientEvidence),
            Decide(_golden, "ghbdtn", Layouts.Us, installed, _verifiedOnly, FocusSnapshots.UnreadableTextField));
    }

    [Fact]
    public void AStrictProfile_DecidesWithItsStrictSets()
    {
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.IsType<Decision.Convert>(Decide(_golden, "ghbdtn", Layouts.Us, installed, _verifiedOnly, profile: Profile("Normal")));
        Assert.Equal(
            new Decision.NoAction(NoActionReason.InsufficientEvidence),
            Decide(_golden, "ghbdtn", Layouts.Us, installed, _verifiedOnly, profile: Profile("Strict")));
    }

    [Theory]
    [InlineData("GHBDTN", false)]
    [InlineData("Ghbdtn", true)]
    [InlineData("ghbdtn", true)]
    public void AWordInAllCaps_IsDecidedWithTheUnverifiedSet_ThoughItsTextCanBeRead(string typed, bool converts)
    {
        // ADR-0023: ALL CAPS of 5 characters or more takes the profile's unverified set; Title case is no ALL CAPS.
        var lexicons = new TestLexicons(("ru", ["привет", "Привет", "ПРИВЕТ"]), ("en", ["hello"]));

        Decision decision = Decide(lexicons, typed, Layouts.Us, [Layouts.Us, Layouts.Russian], _verifiedOnly, FocusSnapshots.TextField);

        Assert.Equal(converts, decision is Decision.Convert);
        Assert.Equal(converts ? null : new Decision.NoAction(NoActionReason.InsufficientEvidence), decision as Decision.NoAction);
    }

    // A profile that requires verification (ADR-0024).

    [Fact]
    public void AProfileThatRequiresVerification_ConvertsNothing_WhereTheTextCannotBeRead()
    {
        var required = new AppProfile(ProfileMode.Normal, VerificationRequirement.Required);
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(
            new Decision.NoAction(NoActionReason.VerificationRequired),
            Decide(_golden, "ghbdtn", Layouts.Us, installed, TestThresholds.Lowest, FocusSnapshots.UnreadableTextField, required));
        Assert.IsType<Decision.Convert>(Decide(_golden, "ghbdtn", Layouts.Us, installed, TestThresholds.Lowest, FocusSnapshots.TextField, required));
    }

    [Fact]
    public void VerificationRequired_ComesAfterTheHardRules_AndBeforeTheScores()
    {
        var required = new AppProfile(ProfileMode.Normal, VerificationRequirement.Required);
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];
        FocusSnapshot unreadable = FocusSnapshots.UnreadableTextField;
        var noPrivet = new TestLexicons(("ru", ["мир"]), ("en", ["hello"]));
        Thresholds unreachable = TestThresholds.Uniform(new ThresholdSet(double.MaxValue, double.MaxValue));

        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(_golden, "hello", Layouts.Us, installed, TestThresholds.Lowest, unreadable, required));
        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), Decide(noPrivet, "ghbdtn", Layouts.Us, installed, TestThresholds.Lowest, unreadable, required));
        Assert.Equal(new Decision.NoAction(NoActionReason.VerificationRequired), Decide(_golden, "ghbdtn", Layouts.Us, installed, unreachable, unreadable, required));
    }

    /// <summary>
    /// Decides on a text typed in the current layout, ended by Space, with every installed layout's language enabled and no
    /// user data: in a text field whose text can be read, under the default profile, unless the test says otherwise.
    /// </summary>
    private static Decision Decide(
        TestLexicons lexicons,
        string typed,
        LayoutInfo current,
        LayoutInfo[] installed,
        Thresholds thresholds,
        FocusSnapshot? focus = null,
        AppProfile? profile = null) =>
        new DecisionPolicy(lexicons, new TestUserData(), installed.Select(layout => layout.Language).ToHashSet(StringComparer.Ordinal), thresholds)
            .Decide(
                new Token(Typing.Keys(current, typed), BoundaryKind.Space, isIncomplete: false),
                current.Id,
                installed,
                focus ?? FocusSnapshots.TextField,
                profile ?? AppProfile.Default);

    /// <summary>
    /// The fixture data of the golden cases, with the words given: frequent words (classes 15 to 17) that their language's
    /// character model finds likely (−2 per character and word end); the wrong-layout texts typed here are no words, and
    /// their language's model finds them unlikely (−4.5).
    /// </summary>
    private static TestLexicons Fixture(params (string Language, string Word, byte Class, double PerSymbol)[] words) =>
        Words(minVetoFreq: 1, [("en", "hello", 17, -2), ("ru", "привет", 16, -2), ("uk", "привіт", 15, -2), .. words])
            .WithLogProb("en", "ghbdtn", LogProb("ghbdtn", -4.5))
            .WithLogProb("en", "ghbdsn", LogProb("ghbdsn", -4.5))
            .WithLogProb("ru", "руддщ", LogProb("руддщ", -4.5));

    /// <summary>The lexicons of the words given, each with its class and its log-probability per character and word end.</summary>
    private static TestLexicons Words(byte minVetoFreq, params (string Language, string Word, byte Class, double PerSymbol)[] words)
    {
        var lexicons = new TestLexicons([.. words.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
        {
            MinVetoFreq = minVetoFreq,
        };
        foreach ((string language, string word, byte frequencyClass, double perSymbol) in words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, LogProb(word, perSymbol));
        }

        return lexicons;
    }

    /// <summary>The log-probability of a word whose characters and end each have the log-probability given.</summary>
    private static double LogProb(string word, double perSymbol) => perSymbol * (word.Length + 1);

    private static FocusSnapshot Focus(bool canReadText) => canReadText ? FocusSnapshots.TextField : FocusSnapshots.UnreadableTextField;

    private static AppProfile Profile(string mode) => new(Enum.Parse<ProfileMode>(mode), VerificationRequirement.Preferred);
}
