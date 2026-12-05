using EvalHarness.Tests.Support;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness.Tests;

/// <summary>
/// The calibration of ticket 052: the threshold grid and its counts, the replay of a recorded corpus (it decides every
/// token as the engine did), and the search on synthetic score distributions whose optimum is known.
/// </summary>
public sealed class CalibrationTests
{
    private static readonly ScoringWeights _weights = new(1, 1, 1, 10);
    private static readonly LayoutId _us = Layouts.Us.Id;
    private static readonly LayoutId _ru = Layouts.Russian.Id;

    // The grid.

    [Theory]
    [InlineData(0.24, -1)]
    [InlineData(0.25, 0)]
    [InlineData(0.49, 0)]
    [InlineData(0.5, 1)]
    [InlineData(2.75, 10)]
    [InlineData(1000, 239)]
    [InlineData(double.PositiveInfinity, 239)]
    [InlineData(double.NaN, -1)]
    [InlineData(double.NegativeInfinity, -1)]
    public void AValueReaches_TheHighestThresholdAtOrBelowIt(double value, int index)
    {
        ThresholdGrid grid = ThresholdGrid.Default;

        Assert.Equal(index, grid.ActIndex(value));
        Assert.True(index < 0 || value >= grid.Act(index));
        Assert.True(index + 1 >= grid.ActCount || !(value >= grid.Act(index + 1)));
    }

    [Fact]
    public void GridCounts_AreWhatEachCellCountsByItself()
    {
        var grid = new ThresholdGrid(1, 12, 1, 9);
        var counts = new GridCounts(grid, metrics: 2);
        var random = new Random(52);
        var marks = new List<(int Metric, int Act, int Above, int UpTo)>();
        for (int k = 0; k < 300; k++)
        {
            int metric = random.Next(2);
            int act = random.Next(-1, grid.ActCount);
            int above = random.Next(-1, grid.MarginCount);
            int upTo = random.Next(-1, grid.MarginCount);
            if (random.Next(2) == 0)
            {
                counts.Add(metric, act, upTo);
                marks.Add((metric, act, -1, upTo));
            }
            else
            {
                counts.AddBand(metric, act, above, upTo);
                marks.Add((metric, act, above, upTo));
            }
        }

        counts.AddEverywhere(1);
        for (int metric = 0; metric < 2; metric++)
        {
            for (int i = 0; i < grid.ActCount; i++)
            {
                for (int j = 0; j < grid.MarginCount; j++)
                {
                    long expected = marks.Count(mark => mark.Metric == metric && i <= mark.Act && j > mark.Above && j <= mark.UpTo) + metric;
                    Assert.Equal(expected, counts.At(metric, i, j));
                }
            }
        }
    }

    // The replay decides as the engine.

    [Fact]
    public void TheReplay_DecidesEveryFixtureTokenAsTheEngine_UnderTheRecordingsThresholdsOrOthers()
    {
        Thresholds[] thresholds = [Recording.Thresholds, Fixture.Thresholds, Uniform(new ThresholdSet(2, 1))];
        foreach (Thresholds recordedWith in thresholds)
        {
            RecordedCorpus corpus = Record(recordedWith);

            Assert.Equal(0, Replay.Mismatches(corpus, recordedWith));
            Assert.True(corpus.ScoredDecisions > 0);
        }
    }

    [Fact]
    public void TheReplaysMetrics_AreTheHarnesssOnTheFixture()
    {
        // Recorded with the lowest thresholds, replayed with the committed ones: what the engine measures with them.
        RecordedCorpus corpus = Record(Recording.Thresholds);
        Thresholds committed = Fixture.Thresholds;
        CorpusResult measured = Evaluation.Run(Fixture.Documents, Fixture.Setup());

        ReplayMetrics replayed = Replay.Run(corpus, new ReplayParams(committed.Weights, committed.NormalVerified, committed.NormalUnverified));

        Assert.Equal(measured.Clean.Select(clean => (long)clean.FalsePositives), replayed.FalsePositives);
        Assert.Equal(measured.Clean.Select(clean => (long)clean.Words), corpus.CleanWords);
        foreach (BrokenMetrics broken in measured.Broken)
        {
            int direction = Array.IndexOf(corpus.Directions, (broken.From, broken.To));
            Assert.Equal((broken.Words, broken.Correctable), ((int)corpus.BrokenWords[direction], (int)corpus.Correctable[direction]));
            Assert.Equal((broken.CorrectableCorrected, broken.Wrong), ((int)replayed.Corrected[direction], (int)replayed.Wrong[direction]));
        }
    }

    [Fact]
    public void AConversionToTheTokensOwnText_InAnotherLayout_IsNoWrongLanguage()
    {
        // мост is no word of the ru lexicon here but one of the uk lexicon, and the US keys of Russian мост type мост in
        // Ukrainian too: the engine converts it with the Ukrainian layout, to its own text (ticket 050's Санкт-Петербург).
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["мост"])) { FrequencyClass = 10 };
        CorpusDocument[] documents = [new("ru", "мост привет")];
        var setup = new EvalSetup(Fixture.Setup().Installed, lexicons, Recording.Thresholds);
        BrokenMetrics measured = Evaluation.Run(documents, setup).Broken.Single(broken => broken.From == "en");
        RecordedCorpus corpus = Recording.Record(documents, [], setup.Installed, lexicons);

        ReplayMetrics replayed = Replay.Run(corpus, new ReplayParams(Recording.Thresholds.Weights, Recording.Thresholds.NormalVerified, Recording.Thresholds.NormalUnverified));

        int direction = Array.IndexOf(corpus.Directions, ("en", "ru"));
        Assert.Equal((2, 0), (measured.Corrected, measured.Wrong));
        Assert.Equal(0, replayed.Wrong[direction]);
        Assert.Equal(measured.CorrectableCorrected, (int)replayed.Corrected[direction]);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    public void TheReplay_RebuildsTheContextHistory_FromVetoes_AsTheEngineKeepsIt(int russianVetoes, bool converts)
    {
        // A Russian text of class 2 against an as-typed −4, weights 1 but the prior's 10: Evidence 2 − 2 + 4 + 10·prior(ru).
        // Act 5.1 needs a Russian label among the last 8 (one of 10 would give 5): nine English vetoes come first.
        RecordedDecision[] decisions =
        [
            .. Enumerable.Repeat(Veto("en"), 9),
            .. Enumerable.Repeat(Veto("ru"), russianVetoes),
            Decision(2, _ru, correctable: true, own: true),
        ];
        var corpus = new RecordedCorpus(["en"], [("en", "ru")], [1], [1], [1], [new RecordedRun(false, 0, decisions)]);

        ReplayMetrics metrics = Replay.Run(corpus, new ReplayParams(new ScoringWeights(1, 1, 10, 10), new ThresholdSet(5.1, 1), new ThresholdSet(5.1, 1)));

        Assert.Equal(converts ? 1 : 0, metrics.Corrected[0]);
    }

    [Fact]
    public void ACorrectionOfATokenThatIsNotCorrectable_CountsNowhere()
    {
        var corpus = new RecordedCorpus(["en"], [("ru", "en")], [1], [1], [0], [new RecordedRun(false, 0, [Decision(10, _us, correctable: false)])]);

        ReplayMetrics metrics = Replay.Run(corpus, new ReplayParams(_weights, new ThresholdSet(1, 1), new ThresholdSet(1, 1)));

        Assert.Equal((0L, 0L), (metrics.Corrected[0], metrics.Wrong[0]));
    }

    // The search, on synthetic distributions.

    [Fact]
    public void TheSearch_FindsTheKnownOptimum_OfEachSet()
    {
        // 30,000 clean words: the stricter set may keep 1 false positive, normal.verified 3. With weights 1, a token of
        // class c scores c − 2 against an as-typed −4: Evidence c + 2. Clean tokens of Evidence 3 to 8; correctable broken
        // tokens of Evidence 6, 8, 10, 12; one text each, so every Margin is +∞.
        RecordedCorpus corpus = Synthetic(clean: [1, 2, 3, 4, 5, 6], correctable: [4, 6, 8, 10], wrong: []);

        WeightResult result = Calibrator.AtWeights(corpus, ThresholdGrid.Default, _weights);

        // Stricter: only Evidence 8 may convert in clean text, so act is above 7 and at most 8: the highest of equal recall.
        Assert.Equal(new ThresholdSet(8, 30), result.Stricter.Set);
        Assert.Equal((true, 0.75), (result.Stricter.Score.Feasible, result.Stricter.Score.MinimumRecall));

        // normal.verified: 3 false positives allowed, so act above 5 and at most 6, which corrects all four.
        Assert.Equal(new ThresholdSet(6, 30), result.NormalVerified.Set);
        Assert.Equal((true, 1.0), (result.NormalVerified.Score.Feasible, result.NormalVerified.Score.MinimumRecall));
        Assert.Equal([3L], result.NormalVerified.Metrics.FalsePositives);
    }

    [Fact]
    public void TheWrongLanguageTarget_BindsTheSearchToo()
    {
        // 30,000 broken words allow 3 wrong-language conversions: four of Evidence 9 push act above 9, and the correctable
        // tokens of Evidence 10 and 12 keep it at most 10.
        RecordedCorpus corpus = Synthetic(clean: [], correctable: [8, 10], wrong: [7, 7, 7, 7]);

        WeightResult result = Calibrator.AtWeights(corpus, ThresholdGrid.Default, _weights);

        Assert.Equal(10, result.Stricter.Set.Act);
        Assert.Equal(1.0, result.Stricter.Score.MinimumRecall);
        Assert.Equal([0L], result.Stricter.Metrics.Wrong);
    }

    [Fact]
    public void ATargetNoSetMeets_IsReported_AsNotMet()
    {
        // Two clean tokens score above every act of the grid: no set keeps the stricter target.
        RecordedCorpus corpus = Synthetic(clean: [200, 200], correctable: [4], wrong: []);

        WeightResult result = Calibrator.AtWeights(corpus, ThresholdGrid.Default, _weights);

        Assert.False(result.Feasible);
        Assert.False(result.Stricter.Score.Feasible);
    }

    [Fact]
    public void Calibration_IsDeterministic()
    {
        RecordedCorpus corpus = Record(Recording.Thresholds);
        ScoringWeights[] weights = [new(1, 1, 1, 10), new(1, 2, 4, 10), new(1, 0.5, 8, 10)];

        string first = Calibrator.Calibrate(corpus, ThresholdGrid.Default, weights).ThresholdsWith(Provenance()).ToJson();
        string second = Calibrator.Calibrate(Record(Recording.Thresholds), ThresholdGrid.Default, weights).ThresholdsWith(Provenance()).ToJson();

        Assert.Equal(first, second);
        Assert.NotNull(Thresholds.Parse(first).Provenance);
    }

    private static RecordedCorpus Record(Thresholds thresholds) =>
        Recording.Record(Fixture.Documents, [], Fixture.Setup().Installed, Fixture.Lexicons(), thresholds);

    private static Thresholds Uniform(ThresholdSet set) => new(new ScoringWeights(1, 1, 1, 1), set, set, set, set, set);

    private static ThresholdsProvenance Provenance()
    {
        string hash = new('a', 64);
        return new ThresholdsProvenance("test", "calibration", new Dictionary<string, string> { ["en"] = hash }, new Dictionary<string, string> { ["corpus"] = hash });
    }

    /// <summary>
    /// A recorded corpus of en (30,000 clean words) and ru→en (30,000 broken words), each token a run of its own: clean
    /// tokens, correctable broken ones converting to their own text, and broken ones whose only text is not their own.
    /// Each token's one text has the class given and −2 per symbol; its as-typed text −4.
    /// </summary>
    private static RecordedCorpus Synthetic(byte[] clean, byte[] correctable, byte[] wrong)
    {
        List<RecordedRun> runs = [];
        foreach (byte c in clean)
        {
            runs.Add(new RecordedRun(true, 0, [Decision(c, _ru, correctable: false)]));
        }

        foreach (byte c in correctable)
        {
            runs.Add(new RecordedRun(false, 0, [Decision(c, _us, correctable: true)]));
        }

        foreach (byte c in wrong)
        {
            runs.Add(new RecordedRun(false, 0, [Decision(c, _ru, correctable: false)]));
        }

        return new RecordedCorpus(["en"], [("ru", "en")], [30_000], [30_000], [correctable.Length], runs);
    }

    private static RecordedDecision Veto(string language) =>
        new(language, null, null, false, 0, false, new Dictionary<string, LayoutId>(), new RecordedChoice(false, NoActionReason.Veto, null, null, false));

    private static RecordedDecision Decision(byte frequencyClass, LayoutId layout, bool correctable, bool? own = null)
    {
        string language = layout == _us ? "en" : "ru";
        string script = layout == _us ? "Latin" : "Cyrillic";
        var scored = new ScoredToken(
            "uk",
            [new ScoreTerms(0, -4, false)],
            [[new ScoredLayout(layout, language, script, new ScoreTerms(frequencyClass, -2, false))]],
            ThresholdSetId.NormalVerified);
        return new RecordedDecision(null, scored, null, correctable, OwnTexts: own ?? layout == _us ? 1UL : 0, PairOwn: false, new Dictionary<string, LayoutId>(), default);
    }
}
