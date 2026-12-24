using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The scores' terms and the choice of steps 6 to 8 as a content-free function of them (ticket 052): a token that reached
/// the scores is decided again from its terms under any weights, threshold set and context, as the policy decides it.
/// EvalHarness calibrates on that. The terms are a word's frequency class, its log-probability per symbol and whether the
/// user lexicon has it; the context prior and the tie-break come from the context history when the choice is made.
/// </summary>
public sealed class ScoredTokenTests
{
    private static readonly ScoringWeights _ones = new(1, 1, 1, 1);
    private static readonly LayoutId _us = Layouts.Us.Id;
    private static readonly LayoutId _ru = Layouts.Russian.Id;
    private static readonly LayoutId _uk = Layouts.Ukrainian.Id;
    private static readonly IReadOnlyDictionary<string, ManualLayout> _noManual = ManualLayouts.None;

    // The terms.

    [Fact]
    public void TheScore_IsTheWeightedSumOfTheTerms_AndTheContextPrior()
    {
        var terms = new ScoreTerms(FrequencyClass: 12, LogProbPerSymbol: -2, InUserLexicon: true);

        Assert.Equal((2 * 12) + (3 * -2) + (5 * 0.75) + 7, terms.ScoreWith(new ScoringWeights(2, 3, 5, 7), prior: 0.75), 12);
        Assert.Equal((2 * 12) + (3 * -2), (terms with { InUserLexicon = false }).ScoreWith(new ScoringWeights(2, 3, 5, 7), 0), 12);
        Assert.True(double.IsNaN((terms with { LogProbPerSymbol = double.NaN }).ScoreWith(_ones, 0)));
    }

    [Fact]
    public void TheScorersTerms_ScoreAsTheScorerDoes()
    {
        var lexicons = new TestLexicons(("ru", ["привет"])).WithClass("ru", "привет", 12).WithLogProb("ru", "привет", -14).WithLogProb("ru", "кот", -8);
        var userData = new TestUserData().WithWord("ru", "привет");
        var weights = new ScoringWeights(2, 3, 5, 7);
        var scorer = new Scorer(weights, userData);

        ScoreTerms privet = scorer.Terms("привет", "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!);
        ScoreTerms kot = scorer.Terms("кот", "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!);

        Assert.Equal(new ScoreTerms(12, -2, InUserLexicon: true), privet);
        Assert.Equal(new ScoreTerms(0, -2, InUserLexicon: false), kot);
        Assert.Equal(scorer.Score("привет", "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!, 0.75), privet.ScoreWith(weights, 0.75));
    }

    [Fact]
    public void ALogProbabilityOutsideTheModelsContract_IsNoNumber()
    {
        var lexicons = new TestLexicons(("ru", ["кот"])).WithLogProb("ru", "кот", double.NegativeInfinity).WithLogProb("ru", "пёс", 0.5);
        var scorer = new Scorer(_ones, new TestUserData());

        Assert.True(double.IsNaN(scorer.Terms("кот", "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!).LogProbPerSymbol));
        Assert.True(double.IsNaN(scorer.Terms("пёс", "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!).LogProbPerSymbol));
    }

    // The choice: Evidence, then Margin.

    [Theory]
    [InlineData(6.0, true)]
    [InlineData(6.001, false)]
    public void OneText_ConvertsWhenItsEvidenceReachesAct(double act, bool converts)
    {
        // At a class weight of 0.5, привет scores 0.5·10 − 2 = 3 and the as-typed text 0 − 3 = −3: Evidence 6.
        ScoredLayout privet = Layout(_ru, "ru", "Cyrillic", Terms(10, -2));
        ScoredToken token = Token("en", [Terms(0, -3)], [[privet]]);

        ScoreChoice choice = token.Choose(new ScoringWeights(0.5, 1, 1, 1), new ThresholdSet(act, 1), [], _noManual);

        Assert.Equal(
            converts ? new ScoreChoice.Convert(0, [privet], "ru") : new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence),
            choice,
            ChoiceComparer.Instance);
    }

    // A word of the user lexicon (ADR-0043).

    [Fact]
    public void AWordOfTheUserLexicon_ConvertsUnderAct_AsNoOtherWordDoes()
    {
        ScoreTerms word = Terms(0, -3);
        ScoredToken users = Token("en", [Terms(0, -3)], [[Layout(_ru, "ru", "Cyrillic", word with { InUserLexicon = true })]]);
        ScoredToken others = Token("en", [Terms(0, -3)], [[Layout(_ru, "ru", "Cyrillic", word)]]);
        var set = new ThresholdSet(100, 1);

        Assert.IsType<ScoreChoice.Convert>(users.Choose(_ones, set, ["en", "en"], _noManual));
        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence), others.Choose(_ones, set, ["en", "en"], _noManual));
    }

    [Fact]
    public void AWordOfTheUserLexicon_StillNeedsTheMargin_AndAScore()
    {
        // The second text scores as much: the two are ambiguous, whoever chose the first.
        ScoreTerms users = Terms(0, -2) with { InUserLexicon = true };
        ScoredToken tied = Token("uk", [Terms(0, -4)], [[Layout(_us, "en", "Latin", users)], [Layout(_ru, "ru", "Cyrillic", Terms(1, -2))]]);
        ScoredToken noScore = Token("en", [Terms(0, -4)], [[Layout(_ru, "ru", "Cyrillic", users with { LogProbPerSymbol = double.NaN })]]);

        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.Ambiguous), tied.Choose(_ones, new ThresholdSet(100, 2), [], _noManual));
        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence), noScore.Choose(_ones, new ThresholdSet(1, 1), [], _noManual));
    }

    [Fact]
    public void AWordOfTheUserLexiconTheTieBreakPicks_ConvertsUnderAct_ButNotAnotherWordInItsPlace()
    {
        // The two tie under the margin, and the history picks the Ukrainian one.
        ScoredLayout ru = Layout(_ru, "ru", "Cyrillic", Terms(1, -2) with { InUserLexicon = true });
        ScoredLayout uk = Layout(_uk, "uk", "Cyrillic", Terms(1, -2));
        var weights = new ScoringWeights(1, 1, 0.01, 1);
        var set = new ThresholdSet(100, 3);

        ScoredToken usersUk = Token("en", [Terms(0, -4)], [[ru], [uk with { Terms = uk.Terms with { InUserLexicon = true } }]]);
        Assert.Equal("uk", Assert.IsType<ScoreChoice.Convert>(usersUk.Choose(weights, set, ["uk"], _noManual)).TargetLanguage);

        ScoredToken othersUk = Token("en", [Terms(0, -4)], [[ru], [uk]]);
        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence), othersUk.Choose(weights, set, ["uk"], _noManual));
    }

    [Fact]
    public void WithUnavailableThresholds_AWordOfTheUserLexiconDoesNotConvertEither()
    {
        // Ticket 090: an app without its thresholds corrects nothing automatically.
        ScoredToken users = Token("en", [Terms(0, -3)], [[Layout(_ru, "ru", "Cyrillic", Terms(20, -2) with { InUserLexicon = true })]]);

        Assert.Equal(
            new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence),
            users.Choose(Thresholds.Unavailable.Weights, Thresholds.Unavailable.NormalVerified, [], _noManual));
    }

    [Fact]
    public void TheBestReadingOfTheAsTypedText_IsTheOneTheEvidenceIsOver()
    {
        // The second reading is a word of the current language: Evidence 10 − 6 = 4, not 10 − (−3).
        ScoredToken token = Token("en", [Terms(0, -3), Terms(6, -2)], [[Layout(_ru, "ru", "Cyrillic", Terms(10, -2))]]);

        Assert.IsType<ScoreChoice.Convert>(token.Choose(_ones, new ThresholdSet(4, 1), [], _noManual));
        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence), token.Choose(_ones, new ThresholdSet(4.001, 1), [], _noManual));
    }

    [Fact]
    public void TwoTextsOfTwoScripts_UnderTheMargin_AreAmbiguous()
    {
        ScoredToken token = Token("uk", [Terms(0, -4)], [[Layout(_us, "en", "Latin", Terms(10, -2))], [Layout(_ru, "ru", "Cyrillic", Terms(9, -2))]]);

        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.Ambiguous), token.Choose(_ones, new ThresholdSet(1, 2.5), ["en", "en"], _noManual));
        Assert.Equal(0, Assert.IsType<ScoreChoice.Convert>(token.Choose(_ones, new ThresholdSet(1, 1), [], _noManual)).Text);
    }

    [Fact]
    public void TwoTextsOfOneScript_UnderTheMargin_TheContextHistoryPicks_EvenTheSecond()
    {
        // привыт (ru) scores 1 over привіт (uk): a tie under margin 3; a Ukrainian history picks привіт.
        ScoredToken token = Token("en", [Terms(0, -4)], [[Layout(_ru, "ru", "Cyrillic", Terms(11, -2))], [Layout(_uk, "uk", "Cyrillic", Terms(10, -2))]]);

        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.Ambiguous), token.Choose(new ScoringWeights(1, 1, 0.01, 1), new ThresholdSet(1, 3), [], _noManual));
        ScoreChoice.Convert picked = Assert.IsType<ScoreChoice.Convert>(token.Choose(new ScoringWeights(1, 1, 0.01, 1), new ThresholdSet(1, 3), ["uk"], _noManual));
        Assert.Equal((1, "uk"), (picked.Text, picked.TargetLanguage));

        // Without a history, the last manual Cyrillic layout picks.
        ScoreChoice.Convert manual = Assert.IsType<ScoreChoice.Convert>(token.Choose(new ScoringWeights(1, 1, 0.01, 1), new ThresholdSet(1, 3), [], ManualLayouts.Of(Layouts.Ukrainian)));
        Assert.Equal(1, manual.Text);
    }

    [Fact]
    public void TheTextTheTieBreakPicks_MustReachActItself()
    {
        ScoredToken token = Token("en", [Terms(0, -4)], [[Layout(_ru, "ru", "Cyrillic", Terms(11, -2))], [Layout(_uk, "uk", "Cyrillic", Terms(2, -2))]]);

        // A tie under margin 20 that a Ukrainian history breaks for привіт, whose Evidence is about 4: act 12 is reached by
        // привыт (13) only.
        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence), token.Choose(new ScoringWeights(1, 1, 0.01, 1), new ThresholdSet(12, 20), ["uk"], _noManual));
    }

    [Fact]
    public void AScoreThatIsNoNumber_ConvertsNothing()
    {
        ScoredToken asTypedWithout = Token("en", [Terms(0, double.NaN)], [[Layout(_ru, "ru", "Cyrillic", Terms(10, -2))]]);
        ScoredToken secondWithout = Token("en", [Terms(0, -4)], [[Layout(_ru, "ru", "Cyrillic", Terms(10, -2))], [Layout(_uk, "uk", "Cyrillic", Terms(1, double.NaN))]]);

        Assert.IsType<ScoreChoice.NoAction>(asTypedWithout.Choose(_ones, new ThresholdSet(1, 1), [], _noManual));
        Assert.Equal(new ScoreChoice.NoAction(NoActionReason.Ambiguous), secondWithout.Choose(_ones, new ThresholdSet(1, 1), ["ru"], _noManual));
    }

    [Fact]
    public void ATextOfTwoLayouts_KeepsBoth_UnlessTheHistoryOrTheLastManualLayoutTells()
    {
        ScoredLayout ru = Layout(_ru, "ru", "Cyrillic", Terms(10, -2));
        ScoredLayout uk = Layout(_uk, "uk", "Cyrillic", Terms(9, -2));
        ScoredToken token = Token("en", [Terms(0, -4)], [[ru, uk]]);

        Assert.Equal(new ScoreChoice.Convert(0, [ru, uk], null), token.Choose(_ones, new ThresholdSet(1, 1), [], _noManual), ChoiceComparer.Instance);
        Assert.Equal(new ScoreChoice.Convert(0, [uk], "uk"), token.Choose(_ones, new ThresholdSet(1, 1), ["uk", "en"], _noManual), ChoiceComparer.Instance);
        Assert.Equal(new ScoreChoice.Convert(0, [ru], "ru"), token.Choose(_ones, new ThresholdSet(1, 1), [], ManualLayouts.Of(Layouts.Russian)), ChoiceComparer.Instance);
    }

    // The pair.

    [Theory]
    [InlineData(6, 1, true)]
    [InlineData(6.001, 1, false)]
    [InlineData(6, 3, true)]
    [InlineData(6, 3.001, false)]
    public void ThePair_PassesWhenItsEvidenceAndMarginReachTheSet(double act, double margin, bool passes)
    {
        // не scores 5 − 1 = 4 in ru, the as-typed yt −2; another text scores 1: Evidence 6, Margin 3.
        var pair = new ScoredPair("en", "ru", [Terms(0, -2)], [Layout(_ru, "ru", "Cyrillic", Terms(5, -1))], [_ru], [[Layout(_uk, "uk", "Cyrillic", Terms(2, -1))]]);

        Assert.Equal(passes, pair.Passes(_ones, new ThresholdSet(act, margin), []));
    }

    [Fact]
    public void ThePairsScores_TakeTheContextPrior()
    {
        var pair = new ScoredPair("en", "ru", [Terms(0, -2)], [Layout(_ru, "ru", "Cyrillic", Terms(5, -1))], [_ru], []);

        // Evidence 6 at session start; a history of one Russian label adds 1 to it, of one English label takes 1.
        Assert.True(pair.Passes(_ones, new ThresholdSet(7, 1), ["ru"]));
        Assert.False(pair.Passes(_ones, new ThresholdSet(6, 1), ["en"]));
    }

    // The policy reports its decisions with the terms, and the choice decides them again as it did.

    [Theory]
    [InlineData("ghbdtn", "", "")]
    [InlineData("ghbdsn", "", "")]
    [InlineData("ghbdsn", "uk uk", "")]
    [InlineData("ghbdsn", "", "00000419")]
    [InlineData("nfr", "", "")]
    [InlineData("nfr", "uk", "")]
    [InlineData("руддщ", "", "")]
    [InlineData("hello", "", "")]
    [InlineData("oeg", "", "")]
    public void TheChoiceOnTheObservedTerms_IsThePolicysDecision(string typed, string history, string manual)
    {
        TestLexicons lexicons = ScoringFixtures.Golden(("ru", "привыт", 14, -2.3), ("ru", "так", 12, -2), ("uk", "так", 11, -2), ("ru", "щуп", 3, -2.5));
        LayoutInfo current = typed == "руддщ" ? Layouts.Russian : Layouts.Us;
        IReadOnlyDictionary<string, ManualLayout> lastManual = manual.Length == 0 ? _noManual : ManualLayouts.Of(Layouts.Russian);
        string[] labels = history.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (Thresholds thresholds in (Thresholds[])[TestThresholds.Fixture, TestThresholds.Lowest, TestThresholds.Uniform(new ThresholdSet(3, 2))])
        {
            var observer = new RecordingObserver();
            var policy = new DecisionPolicy(lexicons, new TestUserData(), TestLanguages.Enabled, thresholds, NoDiagnostics.Instance, observer: observer);

            Decision decision = policy.Decide(
                new Token(Typing.Keys(current, typed), BoundaryKind.Space, isIncomplete: false),
                current.Id,
                [Layouts.Us, Layouts.Russian, Layouts.Ukrainian],
                FocusSnapshots.TextField,
                AppProfile.Default,
                labels,
                lastManual);

            (Decision observed, ScoredToken? scored, _) = Assert.Single(observer.Decisions);
            Assert.Equal(decision, observed);
            if (decision is Decision.NoAction { Reason: not (NoActionReason.InsufficientEvidence or NoActionReason.Ambiguous) })
            {
                Assert.Null(scored);
                continue;
            }

            Assert.NotNull(scored);
            ScoreChoice choice = scored.Choose(thresholds.Weights, thresholds[scored.Set], labels, lastManual);
            switch (decision)
            {
                case Decision.NoAction noAction:
                    Assert.Equal(new ScoreChoice.NoAction(noAction.Reason), choice);
                    break;
                case Decision.Convert convert:
                    ScoreChoice.Convert converted = Assert.IsType<ScoreChoice.Convert>(choice);
                    Assert.Equal(convert.TargetLanguage, converted.TargetLanguage);
                    Assert.Equal(convert.Plan.TargetLayout, converted.Layouts is [var only] ? only.Layout : null);
                    Assert.Equal(convert.ThresholdSet, scored.Set);
                    break;
            }
        }
    }

    [Fact]
    public void ThePolicyReportsThePair_WhosePassingIsItsDecision()
    {
        TestLexicons lexicons = new(("ru", ["не", "буду"]), ("en", ["hello"]));
        foreach (ThresholdSet pairSet in (ThresholdSet[])[new(double.Epsilon, double.Epsilon), new(1000, 1000)])
        {
            var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
            var thresholds = new Thresholds(_ones, lowest, lowest, lowest, lowest, pairSet, new TypoThresholdSets(pairSet, pairSet, pairSet), new TypoThresholdSets(pairSet, pairSet, pairSet));
            var observer = new RecordingObserver();
            var policy = new DecisionPolicy(lexicons, new TestUserData(), TestLanguages.Enabled, thresholds, NoDiagnostics.Instance, retroactivePair: true, observer);

            Decision decision = policy.Decide(
                new Token(Typing.Keys(Layouts.Us, ",ele"), BoundaryKind.Space, isIncomplete: false),
                Layouts.Us.Id,
                [Layouts.Us, Layouts.Russian],
                FocusSnapshots.TextField,
                AppProfile.Default,
                [],
                _noManual,
                new Token(Typing.Keys(Layouts.Us, "yt"), BoundaryKind.Space, isIncomplete: false));

            ScoredPair pair = Assert.Single(Assert.Single(observer.Decisions).Pairs);
            Assert.Equal(("en", "ru"), (pair.SourceLanguage, pair.TargetLanguage));
            Assert.Equal([Layouts.Russian.Id], pair.PairLayouts);
            Assert.Equal(((Decision.Convert)decision).Pair is not null, pair.Passes(thresholds.Weights, thresholds.Pair, []));
        }
    }

    [Fact]
    public void TheEngine_PassesItsDecisionsToTheObserverOfItsSettings()
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Us.Id, new KeystrokeScript().Type("ghbdtn hello ", Layouts.Us));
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
            ScoringFixtures.Golden(),
            new TestUserData(),
            TestLanguages.Enabled,
            TestThresholds.Fixture,
            NoDiagnostics.Instance,
            platform.Time,
            new EngineSettings { Observer = observer });

        engine.Run(TestContext.Current.CancellationToken);

        // ghbdtn converts, and the layout is switched: hello's keys then type руддщ, which converts back.
        Assert.Equal("привет hello ", platform.Surface.Text);
        Assert.Equal(2, observer.Decisions.Count);
        Assert.All(observer.Decisions, decided => Assert.NotNull(decided.Scored));
        Assert.All(observer.Decisions, decided => Assert.IsType<Decision.Convert>(decided.Decision));
        Assert.Equal([[], ["ru"]], observer.Histories);
    }

    private static ScoreTerms Terms(byte frequencyClass, double perSymbol) => new(frequencyClass, perSymbol, InUserLexicon: false);

    private static ScoredLayout Layout(LayoutId layout, string language, string script, ScoreTerms terms) => new(layout, language, script, terms);

    private static ScoredToken Token(string current, ScoreTerms[] asTyped, ScoredLayout[][] texts) => new(current, asTyped, texts, ThresholdSetId.NormalVerified);

    private sealed class RecordingObserver : IDecisionObserver
    {
        internal List<(Decision Decision, ScoredToken? Scored, IReadOnlyList<ScoredPair> Pairs)> Decisions { get; } = [];

        internal List<IReadOnlyList<string>> Histories { get; } = [];

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
        {
            Decisions.Add((decision, scored, pairs));
            Histories.Add(contextHistory);
        }
    }

    /// <summary>Choices compared by value, their layouts element by element.</summary>
    private sealed class ChoiceComparer : IEqualityComparer<ScoreChoice>
    {
        internal static ChoiceComparer Instance { get; } = new();

        public bool Equals(ScoreChoice? x, ScoreChoice? y) => (x, y) switch
        {
            (ScoreChoice.Convert a, ScoreChoice.Convert b) => a.Text == b.Text && a.TargetLanguage == b.TargetLanguage && a.Layouts.SequenceEqual(b.Layouts),
            _ => object.Equals(x, y),
        };

        public int GetHashCode(ScoreChoice obj) => 0;
    }
}
