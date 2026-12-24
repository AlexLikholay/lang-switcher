using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The context prior and the same-script tie-break (ARCHITECTURE §5.4 steps 6 and 8, ADR-0007, ADR-0026, ticket 025;
/// decisions of 2026-12-03). The context history of the focus the token was typed in gives each language a prior, the
/// share of its labels among the history's, and breaks a tie of two texts of one script for the language with more
/// labels; the last manual layout of their script comes next; with neither, at session start, texts that tie stay as
/// typed. A text candidate of several layouts converts, and its layout is switched only where the tie-break tells which.
/// Golden cases run on fixture data with the fixture thresholds; the others author their thresholds, with weights of 1
/// and character models that tell no word from another. The focus is a text field whose text can be read, under the
/// default profile.
/// </summary>
public sealed class DecisionPolicyTieBreakTests
{
    private static readonly Decision.NoAction _ambiguous = new(NoActionReason.Ambiguous);

    /// <summary>Texts that score less than 4 apart tie; any Evidence converts.</summary>
    private static readonly Thresholds _tieUnder4 = TestThresholds.Uniform(new ThresholdSet(double.Epsilon, 4));

    private static readonly LayoutInfo[] _usRussianUkrainian = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    /// <summary>
    /// ghbdsn types привыт in Russian and привіт in Ukrainian, here words of the same class: they tie. Class 2, so that they
    /// score higher than ghbdsn though English labels give it a prior of up to 1.
    /// </summary>
    private static TestLexicons Tied => new(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"])) { FrequencyClass = 2 };

    /// <summary>nfr types так in Russian and in Ukrainian, here a word of both, of class 2: one text candidate of two layouts.</summary>
    private static TestLexicons TakInBoth => new(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"])) { FrequencyClass = 2 };

    // Golden cases with the fixture thresholds.

    [Fact]
    public void GhbdsnTypedOnUs_AtSessionStart_ConvertsToPrivit_WhoseRussianRenderingIsNoWord()
    {
        Decision decision = Decide(ScoringFixtures.Golden(), "ghbdsn", Layouts.Us, _usRussianUkrainian, TestThresholds.Fixture);

        Assert.Equal(new Decision.Convert("uk", new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void TwoTextsOfOneScriptThatScoreAlmostAlike_AtSessionStart_AreAmbiguous()
    {
        // привыт is a made-up Russian word here (class 14), 1.3 under привіт. Labels of another language and the last
        // manual layout of another script tell nothing of Cyrillic: still session start for it.
        TestLexicons lexicons = ScoringFixtures.Golden(("ru", "привыт", 14, -2.3));

        Assert.Equal(_ambiguous, Decide(lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, TestThresholds.Fixture));
        Assert.Equal(
            _ambiguous,
            Decide(lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, TestThresholds.Fixture, "en en", ManualLayouts.Of(Layouts.Us)));
    }

    [Theory]
    [InlineData("00000422", "uk", "привіт")]
    [InlineData("00000419", "ru", "привыт")]
    public void TheSameTexts_AfterTheUserSwitchedToACyrillicLayout_ConvertToThatLayoutsText(string layout, string language, string text)
    {
        // The last manual Cyrillic layout breaks the tie, though привыт scores 1.3 lower.
        TestLexicons lexicons = ScoringFixtures.Golden(("ru", "привыт", 14, -2.3));

        Decision decision = Decide(
            lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, TestThresholds.Fixture, lastManualLayouts: ManualLayouts.Of(LayoutWith(layout)));

        Assert.Equal(new Decision.Convert(language, new ReplacementPlan(6, text, BoundaryKind.Space, new LayoutId(layout), "ghbdsn"), ThresholdSetId.NormalVerified), decision);
    }

    // Step 6: the context prior.

    [Theory]
    [InlineData("", 1.0)]
    [InlineData("ru", 2.0)]
    [InlineData("ru en", 1.0)]
    [InlineData("ru ru ru uk", 1.75)]
    [InlineData("en uk uk uk", 0.75)]
    public void TheContextPrior_IsTheLanguagesShareOfTheLabelsInTheHistory(string history, double evidence)
    {
        // привет (class 1) and ghbdtn (no word) score their language's prior over 1 and 0: the Evidence is 1, plus ru's
        // share of the labels, less en's.
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]));

        Assert.IsType<Decision.Convert>(Decide(lexicons, "ghbdtn", Layouts.Us, installed, ActAt(evidence), history));
        Assert.Equal(
            new Decision.NoAction(NoActionReason.InsufficientEvidence),
            Decide(lexicons, "ghbdtn", Layouts.Us, installed, ActAt(Math.BitIncrement(evidence)), history));
    }

    // Step 8: the same-script tie-break.

    [Theory]
    [InlineData("uk", "uk", "привіт", "00000422")]
    [InlineData("ru", "ru", "привыт", "00000419")]
    [InlineData("ru uk uk", "uk", "привіт", "00000422")]
    [InlineData("uk ru ru en en en", "ru", "привыт", "00000419")]
    public void OfTwoTextsThatTie_TheLanguageWithMoreLabelsInTheHistory_Converts(string history, string language, string text, string layout)
    {
        Decision decision = Decide(Tied, "ghbdsn", Layouts.Us, _usRussianUkrainian, _tieUnder4, history);

        Assert.Equal(new Decision.Convert(language, new ReplacementPlan(6, text, BoundaryKind.Space, new LayoutId(layout), "ghbdsn"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void TheTieBreak_MayConvertTheTextThatScoresLower()
    {
        // привыт is a Russian word of class 4, привіт a Ukrainian one of class 2 with a prior of 1: 4 against 3, a tie.
        TestLexicons lexicons = Tied.WithClass("ru", "привыт", 4);

        Decision decision = Decide(lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, _tieUnder4, "uk");

        Assert.Equal(new Decision.Convert("uk", new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void TheContextHistory_GoesBeforeTheLastManualLayout()
    {
        Decision decision = Decide(Tied, "ghbdsn", Layouts.Us, _usRussianUkrainian, _tieUnder4, "uk", ManualLayouts.Of(Layouts.Russian));

        Assert.Equal(new Decision.Convert("uk", new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn"), ThresholdSetId.NormalVerified), decision);
    }

    [Theory]
    [InlineData("", "00000419", "ru", "привыт")]
    [InlineData("ru uk", "00000419", "ru", "привыт")]
    [InlineData("ru uk", "00000422", "uk", "привіт")]
    [InlineData("en en en", "00000422", "uk", "привіт")]
    public void WithoutMoreLabelsOfEitherLanguage_TheLastManualLayoutOfTheirScriptBreaksTheTie(string history, string manual, string language, string text)
    {
        Decision decision = Decide(Tied, "ghbdsn", Layouts.Us, _usRussianUkrainian, _tieUnder4, history, ManualLayouts.Of(LayoutWith(manual)));

        Assert.Equal(new Decision.Convert(language, new ReplacementPlan(6, text, BoundaryKind.Space, new LayoutId(manual), "ghbdsn"), ThresholdSetId.NormalVerified), decision);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ru uk")]
    [InlineData("en en en")]
    public void WithoutMoreLabelsOfEitherLanguage_OrALastManualLayoutOfTheirScript_TextsThatTieAreAmbiguous(string history) =>
        Assert.Equal(_ambiguous, Decide(Tied, "ghbdsn", Layouts.Us, _usRussianUkrainian, _tieUnder4, history, ManualLayouts.Of(Layouts.Us)));

    [Fact]
    public void TextsOfTwoScripts_AreNotTieBroken()
    {
        // привіт typed in Ukrainian, no word of it here, types ghbdsn on US, here an English word, and привыт in Russian:
        // two texts of two scripts, which neither the labels nor the last manual layouts tell apart.
        var lexicons = new TestLexicons(("en", ["ghbdsn"]), ("ru", ["привыт"]), ("uk", ["дякую"]));

        Decision decision = Decide(
            lexicons, "привіт", Layouts.Ukrainian, _usRussianUkrainian, _tieUnder4, "en en ru", ManualLayouts.Of(Layouts.Us, Layouts.Russian));

        Assert.Equal(_ambiguous, decision);
    }

    [Fact]
    public void ATextWhoseLayoutsAreOfTwoScripts_IsNotTieBroken()
    {
        // привыт typed in Russian types ghbdsn on the US keyboard of the Russian language and on US alike, here a word of
        // both languages: one text of a Cyrillic and a Latin layout. It ties with привіт, which a Ukrainian label would pick
        // over a Cyrillic text.
        var lexicons = new TestLexicons(("en", ["ghbdsn"]), ("ru", ["ghbdsn"]), ("uk", ["привіт"]));
        LayoutInfo[] installed = [Layouts.Russian, Layouts.UsUnderRussian, Layouts.Us, Layouts.Ukrainian];

        Decision decision = Decide(lexicons, "привыт", Layouts.Russian, installed, _tieUnder4, "uk");

        Assert.Equal(_ambiguous, decision);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("00000419", "привыт.")]
    [InlineData("00010419", "привытё")]
    public void TwoTextsOfOneLanguage_AreToldApartByTheLastManualLayoutOnly(string manual, string? text)
    {
        // ghbdsn/ types привыт. in Russian and привытё in Russian (Typewriter), whose slash key types ё: Russian labels
        // cannot tell which.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт", "привытё"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.RussianTypewriter];

        Decision decision = Decide(lexicons, "ghbdsn/", Layouts.Us, installed, _tieUnder4, "ru ru", ManualLayoutsOf(manual, installed));

        Decision expected = text is null
            ? _ambiguous
            : new Decision.Convert("ru", new ReplacementPlan(7, text, BoundaryKind.Space, new LayoutId(manual), "ghbdsn/"), ThresholdSetId.NormalVerified);
        Assert.Equal(expected, decision);
    }

    [Theory]
    [InlineData(3.0, true)]
    [InlineData(3.5, false)]
    public void TheTextTheTieBreakPicks_NeedsEnoughEvidenceOfItsOwn(double act, bool converts)
    {
        // привыт (class 4) scores 4 over ghbdsn, привіт (class 2, prior 1) 3: they tie, and the history picks привіт.
        TestLexicons lexicons = Tied.WithClass("ru", "привыт", 4).WithClass("uk", "привіт", 2);

        Decision decision = Decide(lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, TestThresholds.Uniform(new ThresholdSet(act, 4)), "uk");

        Decision expected = converts
            ? new Decision.Convert("uk", new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn"), ThresholdSetId.NormalVerified)
            : new Decision.NoAction(NoActionReason.InsufficientEvidence);
        Assert.Equal(expected, decision);
    }

    [Fact]
    public void TheTextTheTieBreakPicks_MustStillScoreClearlyHigherThanEveryOtherText()
    {
        // ghbdsn/ types привыт. in Russian, привіт. in Ukrainian and привытё in Russian (Typewriter), whose slash key types
        // ё: three texts within the margin. The history picks привіт. over привыт., but nothing picks it over привытё.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привыт", "привытё"]), ("uk", ["привіт"]));
        LayoutInfo[] installed = [.. _usRussianUkrainian, Layouts.RussianTypewriter];

        Assert.Equal("привытё", Rendering.Render(Typing.Keys(Layouts.Us, "ghbdsn/"), Layouts.RussianTypewriter.Map));
        Assert.Equal(_ambiguous, Decide(lexicons, "ghbdsn/", Layouts.Us, installed, _tieUnder4, "uk"));
        Assert.Equal(
            new Decision.Convert("uk", new ReplacementPlan(7, "привіт.", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn/"), ThresholdSetId.NormalVerified),
            Decide(lexicons, "ghbdsn/", Layouts.Us, _usRussianUkrainian, _tieUnder4, "uk"));
    }

    [Fact]
    public void ATieWithAScoreThatIsNotANumber_IsNotBroken()
    {
        // The Ukrainian model finds привіт impossible: the Margin is unknown, which no label or last manual layout makes up for.
        TestLexicons lexicons = Tied.WithLogProb("uk", "привіт", double.NegativeInfinity);

        Decision decision = Decide(lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, _tieUnder4, "ru ru", ManualLayouts.Of(Layouts.Russian));

        Assert.Equal(_ambiguous, decision);
    }

    // Identical texts (ADR-0026): the text converts; its layout is switched only where the tie-break tells which.

    [Fact]
    public void Nfr_AtSessionStart_BecomesТак_AndTheLayoutIsKept()
    {
        Decision decision = Decide(TakInBoth, "nfr", Layouts.Us, _usRussianUkrainian, TestThresholds.Lowest);

        Assert.Equal(new Decision.Convert(TargetLanguage: null, new ReplacementPlan(3, "так", BoundaryKind.Space, targetLayout: null, "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Theory]
    [InlineData("uk", "", "uk", "00000422")]
    [InlineData("ru ru uk", "", "ru", "00000419")]
    [InlineData("uk", "00000419", "uk", "00000422")]
    [InlineData("", "00000422", "uk", "00000422")]
    [InlineData("ru uk", "00000419", "ru", "00000419")]
    [InlineData("en", "00000422", "uk", "00000422")]
    public void Nfr_BecomesТак_InTheLayoutTheTieBreakTells(string history, string manual, string language, string layout)
    {
        Decision decision = Decide(TakInBoth, "nfr", Layouts.Us, _usRussianUkrainian, TestThresholds.Lowest, history, ManualLayoutsOf(manual));

        Assert.Equal(new Decision.Convert(language, new ReplacementPlan(3, "так", BoundaryKind.Space, new LayoutId(layout), "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Theory]
    [InlineData("ru uk", "")]
    [InlineData("en", "00000409")]
    public void Nfr_BecomesТак_AndTheLayoutIsKept_WhereTheTieBreakCannotTellWhich(string history, string manual)
    {
        Decision decision = Decide(TakInBoth, "nfr", Layouts.Us, _usRussianUkrainian, TestThresholds.Lowest, history, ManualLayoutsOf(manual));

        Assert.Equal(new Decision.Convert(TargetLanguage: null, new ReplacementPlan(3, "так", BoundaryKind.Space, targetLayout: null, "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Theory]
    [InlineData("00020422", "00020422")]
    [InlineData("00000419", null)]
    [InlineData("", null)]
    public void TheHistoryNarrowsATextsLayoutsToItsLanguage_AndTheLastManualLayoutPicksAmongThem(string manual, string? layout)
    {
        // nfr types так in Russian, Ukrainian and Ukrainian (Enhanced): the Ukrainian label leaves the two Ukrainian layouts.
        LayoutInfo[] installed = [.. _usRussianUkrainian, Layouts.UkrainianEnhanced];

        Decision decision = Decide(TakInBoth, "nfr", Layouts.Us, installed, TestThresholds.Lowest, "uk", ManualLayoutsOf(manual, installed));

        Assert.Equal(
            new Decision.Convert("uk", new ReplacementPlan(3, "так", BoundaryKind.Space, layout is null ? null : new LayoutId(layout), "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void TwoLayoutsOfOneLanguage_AreToldApartByTheLastManualLayoutOnly()
    {
        // руддщ typed in Russian types hello on US and on a second English layout alike: English labels cannot tell which.
        LayoutInfo[] installed = [Layouts.Us, Layouts.UsCopy, Layouts.Russian];
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]));

        Assert.Equal(Hello(null), Decide(lexicons, "руддщ", Layouts.Russian, installed, TestThresholds.Lowest, "en en"));
        Assert.Equal(Hello(Layouts.UsCopy.Id), Decide(lexicons, "руддщ", Layouts.Russian, installed, TestThresholds.Lowest, "en en", ManualLayouts.Of(Layouts.UsCopy)));
        Assert.Equal(Hello(Layouts.Us.Id), Decide(lexicons, "руддщ", Layouts.Russian, installed, TestThresholds.Lowest, lastManualLayouts: ManualLayouts.Of(Layouts.Us)));

        // ADR-0062: once the message ended it still picks between layouts of one language.
        Assert.Equal(Hello(Layouts.UsCopy.Id), Decide(lexicons, "руддщ", Layouts.Russian, installed, TestThresholds.Lowest, lastManualLayouts: ManualLayouts.OfAnEndedMessage(Layouts.UsCopy)));

        static Decision.Convert Hello(LayoutId? layout) => new("en", new ReplacementPlan(5, "hello", BoundaryKind.Space, layout, "руддщ"), ThresholdSetId.NormalVerified);
    }

    [Fact]
    public void TheLastManualLayoutOfAnEndedMessage_TellsNoLanguage()
    {
        // ADR-0062: neither between two texts nor of one text of both languages.
        TestLexicons lexicons = ScoringFixtures.Golden(("ru", "привыт", 14, -2.3), ("ru", "так", 12, -2), ("uk", "так", 11, -2));
        IReadOnlyDictionary<string, ManualLayout> ended = ManualLayouts.OfAnEndedMessage(Layouts.Russian);

        Assert.Equal(new Decision.NoAction(NoActionReason.Ambiguous), Decide(lexicons, "ghbdsn", Layouts.Us, _usRussianUkrainian, TestThresholds.Fixture, lastManualLayouts: ended));
        Decision.Convert shared = Assert.IsType<Decision.Convert>(Decide(lexicons, "nfr", Layouts.Us, _usRussianUkrainian, TestThresholds.Lowest, lastManualLayouts: ended));
        Assert.Equal((null, null, "так"), (shared.TargetLanguage, shared.Plan.TargetLayout, shared.Plan.Text));
    }

    /// <summary>
    /// Decides on a text typed in the current layout, ended by Space, with every installed layout's language enabled and no
    /// user data, with the context history given (its labels, oldest first, separated by spaces; none by default) and the
    /// last manual layouts given (none by default).
    /// </summary>
    private static Decision Decide(
        TestLexicons lexicons,
        string typed,
        LayoutInfo current,
        LayoutInfo[] installed,
        Thresholds thresholds,
        string history = "",
        IReadOnlyDictionary<string, ManualLayout>? lastManualLayouts = null) =>
        new DecisionPolicy(lexicons, new TestUserData(), installed.Select(layout => layout.Language).ToHashSet(StringComparer.Ordinal), thresholds)
            .Decide(
                new Token(Typing.Keys(current, typed), BoundaryKind.Space, isIncomplete: false),
                current.Id,
                installed,
                FocusSnapshots.TextField,
                AppProfile.Default,
                history.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                lastManualLayouts ?? ManualLayouts.None);

    /// <summary>Every threshold set with the action threshold given and the smallest margin threshold.</summary>
    private static Thresholds ActAt(double act) => TestThresholds.Uniform(new ThresholdSet(act, double.Epsilon));

    /// <summary>One of US, Russian and Ukrainian, or of the layouts given, by its KLID.</summary>
    private static LayoutInfo LayoutWith(string klid, LayoutInfo[]? installed = null) =>
        (installed ?? _usRussianUkrainian).Single(layout => layout.Id == new LayoutId(klid));

    /// <summary>The layout of the KLID given as the last manual layout of its script; none for an empty KLID.</summary>
    private static IReadOnlyDictionary<string, ManualLayout> ManualLayoutsOf(string klid, LayoutInfo[]? installed = null) =>
        klid.Length == 0 ? ManualLayouts.None : ManualLayouts.Of(LayoutWith(klid, installed));
}
