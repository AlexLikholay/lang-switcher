using LangSwitcher.Core;
using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness.Tests;

/// <summary>
/// The calibration of the typo and combined sets and of the edit weight (ticket 084, ADR-0035, ADR-0041): the typo
/// recording of the fixture against the harness's own run, and the search on synthetic distributions whose optimum is known.
/// </summary>
public sealed class TypoCalibrationTests
{
    private static readonly ScoringWeights _weights = new(1, 1, 1, 10);
    private static readonly LayoutId _ru = Layouts.Russian.Id;
    private static readonly LayoutId _us = Layouts.Us.Id;

    /// <summary>The documents of <see cref="TypoModesTests"/>: привет gets typos, typed in Russian and on the other layouts.</summary>
    private static readonly CorpusDocument[] _documents =
    [
        .. Enumerable.Range(0, 12).Select(i => new CorpusDocument("ru", string.Join(' ', Enumerable.Repeat("привет как мир", 6)) + $" Привет {i}")),
        new("ru", "как мир это пирвет"),
    ];

    // The typo recording, on the fixture.

    [Fact]
    public void TheTypoRecording_CountsTheTypoTokens_AsTheHarnessRunDoes_AndReplaysAsTheEngineDecided()
    {
        RecordedTypoCorpus corpus = Record();
        CorpusResult run = Evaluation.Run(_documents, Fixture.Setup());

        Assert.Equal(["ru"], corpus.Languages);
        Assert.Equal([("en", "ru"), ("uk", "ru")], corpus.Directions);
        TypoMetrics typo = run.Typo.Single();
        Assert.Equal((typo.TypoTokens, typo.Correctable), (corpus.TypoTokens[0], corpus.TypoCorrectable[0]));
        Assert.Equal(run.Combined.Select(combined => (long)combined.TypoTokens), corpus.CombinedTokens);
        Assert.Equal(run.Combined.Select(combined => (long)combined.Correctable), corpus.CombinedCorrectable);
        Assert.Equal([(long)run.Clean.Single().Words], corpus.CleanWords);
        Assert.Contains(corpus.Tokens, token => token.Kind == TypoRunKind.Clean); // пирвет in clean text
        Assert.Equal(0, TypoRecording.Mismatches(corpus, TypoRecording.ThresholdsFor(Fixture.Thresholds)));
    }

    [Fact]
    public void TheTypoReplay_MeasuresWhatTheHarnessRunMeasures_UnderTheFixtureSets()
    {
        TypoReplayMetrics metrics = TypoReplay.Measure(Record(), Fixture.Thresholds.Weights, Fixture.Thresholds.Typo, Fixture.Thresholds.Combined);
        CorpusResult run = Evaluation.Run(_documents, Fixture.Setup());

        TypoMetrics typo = run.Typo.Single();
        Assert.Equal((typo.CorrectableCorrected, typo.WrongFixes), ((int)metrics.TypoCorrected[0], (int)metrics.TypoWrong[0]));
        Assert.Equal(run.Combined.Select(combined => (long)combined.CorrectableCorrected), metrics.CombinedCorrected);
        Assert.Equal(run.Combined.Select(combined => (long)combined.WrongFixes), metrics.CombinedWrong);
        CleanMetrics clean = run.Clean.Single();
        Assert.Equal((clean.TypoCorrections, clean.CombinedCorrections), ((int)metrics.CleanTypo[0], (int)metrics.CleanCombined[0]));
        Assert.Equal(1, clean.TypoCorrections); // пирвет
    }

    [Fact]
    public void AListedCorpusMisspelling_IsACorpusTypoFix_InTheReplayToo()
    {
        CorpusTypoList list = CorpusTypoList.Parse(new Dictionary<string, string>(StringComparer.Ordinal) { ["ru"] = "пирвет\tпривет\n" });

        TypoReplayMetrics metrics = TypoReplay.Measure(Record(list), Fixture.Thresholds.Weights, Fixture.Thresholds.Typo, Fixture.Thresholds.Combined);

        Assert.Equal((0L, 1L), (metrics.CleanTypo[0], metrics.CorpusFixes[0]));
    }

    // The search, on synthetic distributions: with weights 1 a typo text of class c scores c − 2 against an as-typed −4,
    // Evidence c + 2; one text each, so every Margin is +∞. 51,000 clean words: 1 typo correction (60 % of 1 per 30,000),
    // 0 combined ones (80 % of 1 per 100,000: 0.4), 40 hints (80 % of 1 per 1,000); 10,000 typo tokens: 4 wrong fixes of a typo correction, 6 of a combined one.

    [Fact]
    public void TheTypoSets_AreTheHighestActWithTheHighestRecall_UnderTheFalsePositiveTarget()
    {
        // Clean typo corrections of Evidence 13 to 18: one may happen, so act is above 17; correct fixes of Evidence 14, 16,
        // 18, 20: at most 18 keeps the most, and the highest act of equal recall is chosen.
        RecordedTypoCorpus corpus = Synthetic(
            [.. new byte[] { 11, 12, 13, 14, 15, 16 }.Select(c => Clean(c)), .. new byte[] { 12, 14, 16, 18 }.Select(c => Fix(c))]);

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights with { Edit = 2 });

        Assert.Equal(new ThresholdSet(18, 30), point.TypoUnverified.Set);
        Assert.Equal(new ThresholdSet(18, 30), point.TypoVerified.Set);
        Assert.Equal((true, 0.5), (point.TypoVerified.Score.Feasible, point.TypoVerified.Score.MinimumRecall));
        Assert.Equal(1L, point.Metrics.CleanTypo[0]);
    }

    [Fact]
    public void TheAuthoredSets_HaveCapsOfTheirOwn_AsTheGateChecksThem()
    {
        // 2,600 authored words allow no typo correction (60 % of 1 per 30,000: 0.05), though the corpus allows 1: a clean
        // authored text of Evidence 19 keeps act above 19 (ticket 084, decision of the user of 2026-12-15).
        RecordedTypoCorpus corpus = Synthetic([Clean(17, authored: true), Fix(16), Fix(18)]);

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights with { Edit = 2 });

        Assert.Equal(20, point.TypoVerified.Set.Act);
        Assert.Equal((0L, 0L), (point.Metrics.AuthoredTypo[0], point.Metrics.CleanTypo[0]));
    }

    [Fact]
    public void TheTypoRecording_CountsTheAuthoredSetsApart()
    {
        CorpusDocument[] authored = [new("ru", "как мир это пирвет")];
        RecordedTypoCorpus corpus = TypoRecording.Record([], authored, Fixture.Setup().Installed, Fixture.Lexicons(), Fixture.Thresholds, CorpusTypoList.Empty);

        Assert.Equal([0L], corpus.CleanWords);
        Assert.Equal([4L], corpus.AuthoredWords);
        Assert.All(corpus.Tokens, token => Assert.True(token.Authored));
        Assert.Equal(1L, TypoReplay.Measure(corpus, Fixture.Thresholds.Weights, Fixture.Thresholds.Typo, Fixture.Thresholds.Combined).AuthoredTypo[0]);
    }

    [Fact]
    public void TheWrongFixTarget_BindsTheTypoSetsToo()
    {
        // Five wrong fixes of Evidence 16 against 4 allowed (40 % of 1 per 1,000, ADR-0074): act above 16; the correct fix of Evidence 20 keeps it at most 20.
        RecordedTypoCorpus corpus = Synthetic([.. Enumerable.Repeat(Wrong(14), 5), Fix(18)]);

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights with { Edit = 2 });

        Assert.Equal(20, point.TypoVerified.Set.Act);
        Assert.Equal((0L, 1.0), (point.Metrics.TypoWrong[0], point.TypoVerified.Score.MinimumRecall));
    }

    [Theory]
    [InlineData(4, 4, 16)] // Four wrong fixes of their own allowed (40 % of 1 per 1,000), eight with the conversions' (80 %).
    [InlineData(5, 4, 20)]
    public void LayoutConversionsOfTypoTokens_CountInTheWholeTarget_NotInTheTypoSetsShare(int conversions, int wrong, double act)
    {
        RecordedTypoCorpus corpus = Synthetic([.. Enumerable.Repeat(Wrong(14), wrong), Fix(14), Fix(18)]) with { TypoBaseWrong = [conversions] };

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights);

        Assert.Equal((true, act), (point.TypoVerified.Score.Feasible, point.TypoVerified.Set.Act));
    }

    [Fact]
    public void TheCombinedSets_AreAtLeastTheTypoSets()
    {
        // A correct typo fix of Evidence 20 sets the typo sets at 20; a correct combined fix of Evidence 10 would take 10, but
        // each combined set is at least the typo set of its use (ADR-0035).
        RecordedTypoCorpus corpus = Synthetic([Fix(18), Fix(8, combined: true)]);

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights with { Edit = 2 });

        Assert.Equal(20, point.TypoVerified.Set.Act);
        Assert.True(point.CombinedVerified.Set.Act >= 20, point.CombinedVerified.Set.ToString());
        Assert.True(point.CombinedVerified.Set.Margin >= point.TypoVerified.Set.Margin, point.CombinedVerified.Set.ToString());
        Assert.False(point.CombinedAtBounds);
    }

    [Fact]
    public void CombinedSetsNoCellMeets_AreSetAtTheirBounds_SoThatCombinedCorrectionsStayHints()
    {
        // Two clean combined corrections above every act of the grid: no combined auto set meets 1 per 100,000.
        RecordedTypoCorpus corpus = Synthetic([Clean(200, combined: true), Clean(200, combined: true), Fix(8, combined: true)]);

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights with { Edit = 2 });

        Assert.True(point.CombinedAtBounds);
        ThresholdSet bound = ThresholdGrid.Default.SetOf(ThresholdGrid.Default.ActCount - 1, ThresholdGrid.Default.MarginCount - 1);
        Assert.Equal((bound, bound), (point.CombinedVerified.Set, point.CombinedUnverified.Set));
        Assert.False(point.CombinedVerified.Score.Feasible);
    }

    [Fact]
    public void TheHintSet_KeepsCleanHintsUnderItsTarget_AndHintsTheMostCorrectFixes()
    {
        // Nine wrong fixes of Evidence 15 push the auto sets above 15, out of reach of the correct fix of Evidence 15. 50 clean
        // typo texts of Evidence 14 against 40 hints allowed: the hint set's act is above 14, and at most 15 hints the fix.
        RecordedTypoCorpus corpus = Synthetic([.. Enumerable.Repeat(Wrong(13), 9), .. Enumerable.Repeat(Clean(12), 50), Fix(13)]);

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights with { Edit = 2 });

        Assert.True(point.TypoVerified.Set.Act > 15, point.TypoVerified.Set.ToString());
        Assert.Equal(new ThresholdSet(15, 30), point.TypoHint.Set);
        Assert.Equal((0L, 1.0), (point.Metrics.CleanHints[0], point.TypoHint.Score.MinimumRecall));
    }

    [Fact]
    public void TheHintSet_HintsAtNoGuessWithACloseRival()
    {
        // ADR-0074: the right fix leads another by 0.5, under the margin of 1 a hint keeps, though no target forbids hinting at it.
        RecordedTypo close = Fix(13);
        ScoredTypo best = close.Scored.Typos[0][0];
        close = close with
        {
            Scored = new ScoredToken("ru", close.Scored.AsTyped, [], close.Scored.Set) { Typos = [[best], [best with { Edit = -0.5 }]] },
            Texts = [TypoTextOutcome.Correct, TypoTextOutcome.Wrong],
        };

        TypoPoint point = TypoCalibrator.At(Synthetic([close]), ThresholdGrid.Default, _weights);

        Assert.True(point.TypoHint.Set.Margin >= 1 && point.CombinedHint.Set.Margin >= 1, $"{point.TypoHint.Set} {point.CombinedHint.Set}");
        Assert.Equal(0.0, point.TypoHint.Score.MinimumRecall);
    }

    [Fact]
    public void TheEditWeight_ThatCorrectsTheMost_UnderTheTargets_IsChosen()
    {
        // Two clean corrections with a distant key (edit −1), class 16: Evidence 18 − w5; a correct fix of a plausible edit,
        // class 14: Evidence 16. With w5 0.5 the clean ones score above the fix, so no act fixes it under the target; with
        // w5 4 they fall to 14, under it.
        RecordedTypoCorpus corpus = Synthetic([Clean(16, edit: 1), Clean(16, edit: 1), Fix(14)]);

        TypoCalibrationResult result = TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, _weights, [_weights with { Edit = 0.5 }, _weights with { Edit = 4 }]);

        Assert.Equal([0.5, 4.0], result.Points.Select(point => point.Weights.Edit));
        Assert.Equal(0.0, result.Points[0].TypoVerified.Score.MinimumRecall);
        Assert.Equal(4, result.Chosen.Weights.Edit);
        Assert.Equal((true, 1.0), (result.Chosen.TypoVerified.Score.Feasible, result.Chosen.TypoVerified.Score.MinimumRecall));
    }

    [Fact]
    public void TheLengthWeight_ThatTellsLongTyposFromShortWords_IsChosen()
    {
        // ADR-0074: two short clean words of Evidence 18 and a long typo of 16: with a length weight of 1 the typo has 20.
        RecordedTypoCorpus corpus = Synthetic([Clean(16), Clean(16), Shaped(Fix(14), letters: 9)]);

        TypoCalibrationResult result = TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, _weights, [_weights, _weights with { Length = 1 }]);

        Assert.Equal(1, result.Chosen.Weights.Length);
        Assert.Equal((20, 1.0), (result.Chosen.TypoVerified.Set.Act, result.Chosen.TypoVerified.Score.MinimumRecall));
        Assert.Equal(1, result.With(Fixture.Thresholds).Weights.Length);
        Assert.Equal(Fixture.Thresholds.SpaceAuto, result.With(Fixture.Thresholds).SpaceAuto); // by hand, so kept (ADR-0076)
    }

    [Fact]
    public void TheCapitalWeight_ThatTellsNamesFromTypos_IsChosen()
    {
        // ADR-0074: two capitalised clean words of Evidence 18, a typo of 16: with a capital weight of 5 the names have 13.
        RecordedTypoCorpus corpus = Synthetic([Shaped(Clean(16), titleCase: true), Shaped(Clean(16), titleCase: true), Fix(14)]);

        TypoCalibrationResult result = TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, _weights, [_weights, _weights with { Capital = 5 }]);

        Assert.Equal(5, result.Chosen.Weights.Capital);
        Assert.Equal((16, 1.0), (result.Chosen.TypoVerified.Set.Act, result.Chosen.TypoVerified.Score.MinimumRecall));
    }

    [Theory]
    [InlineData(5, 7, 20)] // Six wrong fixes allowed (60 % of 1 per 1,000), five made by conversions: seven more of Evidence 16 are not.
    [InlineData(6, 4, 14)] // Conversions alone fill the six: the combined sets may use the rest of the whole ten, four.
    [InlineData(6, 5, 20)] // And no more.
    public void WhereLayoutConversionsFillTheShareOfWrongFixes_TheCombinedSetsUseTheRestOfTheTarget(int conversions, int wrong, double act)
    {
        // Correct combined fixes of Evidence 14 and 20.
        RecordedTypoCorpus corpus = Synthetic([Fix(2), .. Enumerable.Repeat(Wrong(14, combined: true), wrong), Fix(12, combined: true), Fix(18, combined: true)])
            with { CombinedBaseWrong = [conversions] };

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights);

        Assert.True(point.TypoVerified.Score.Feasible);
        Assert.Equal((true, act), (point.CombinedVerified.Score.Feasible, point.CombinedVerified.Set.Act));
    }

    [Theory]
    [InlineData(1, 16)]
    [InlineData(5, 20)]
    public void WhereLayoutConversionsFillTheShareOfWrongFixes_TheTypoSetsUseTheRestToo(int wrong, double act)
    {
        // Conversions fill the six of 60 %; the whole target leaves four. A Russian fix of a Ukrainian word with a typo, typed on the Russian layout.
        RecordedTypo other = Wrong(14, combined: true);
        other = other with { Scored = Wrong(14).Scored };
        RecordedTypoCorpus corpus = Synthetic([Fix(14), Fix(18), .. Enumerable.Repeat(other, wrong)]) with { CombinedBaseWrong = [6] };

        TypoPoint point = TypoCalibrator.At(corpus, ThresholdGrid.Default, _weights);

        Assert.Equal((true, act), (point.TypoVerified.Score.Feasible, point.TypoVerified.Set.Act));
    }

    [Fact]
    public void AWordOfAnotherLanguageInTheDocument_CorrectedIntoItself_IsNoWrongFix()
    {
        // A Ukrainian document quotes `привет`, a word of the Russian lexicon alone: `eval run` compares the texts, and so does the recording.
        CorpusDocument[] documents = [.. Enumerable.Range(0, 12).Select(i => new CorpusDocument("uk", string.Join(' ', Enumerable.Repeat("привет це", 6)) + $" {i}"))];
        RecordedTypoCorpus corpus = TypoRecording.Record(documents, [], Fixture.Setup().Installed, Fixture.Lexicons(), Fixture.Thresholds, CorpusTypoList.Empty);

        RecordedTypo[] combined = [.. corpus.Tokens.Where(token => token.Kind == TypoRunKind.Combined && token.Scored.Typos.Length == 1)];
        Assert.NotEmpty(combined);
        Assert.All(combined, token => Assert.Equal([TypoTextOutcome.Correct], token.Texts));
        CorpusResult run = Evaluation.Run(documents, Fixture.Setup());
        Assert.Equal(
            run.Combined.Select(direction => (long)direction.WrongFixes),
            TypoReplay.Measure(corpus, Fixture.Thresholds.Weights, Fixture.Thresholds.Typo, Fixture.Thresholds.Combined).CombinedWrong);
    }

    [Fact]
    public void TheCalibratedSets_KeepTheirOrders_AndParse()
    {
        RecordedTypoCorpus corpus = Synthetic([Clean(11), Fix(16), Fix(14, combined: true), Wrong(15, combined: true)]);

        TypoCalibrationResult result = TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, _weights);
        string json = result.With(Fixture.Thresholds).ToJson();

        Thresholds parsed = Thresholds.Parse(json); // format 3's orders checked
        Assert.Equal(result.Chosen.Weights.Edit, parsed.Weights.Edit);
        Assert.Equal(result.Chosen.TypoVerified.Set, parsed.Typo.AutoVerified);
        Assert.Equal(result.Chosen.CombinedUnverified.Set, parsed.Combined.AutoUnverified);
    }

    private static RecordedTypoCorpus Record(CorpusTypoList? list = null) =>
        TypoRecording.Record(_documents, [], Fixture.Setup().Installed, Fixture.Lexicons(), Fixture.Thresholds, list ?? CorpusTypoList.Empty);

    private static RecordedTypo Clean(byte frequencyClass, bool combined = false, int edit = 0, bool authored = false) =>
        Token(TypoRunKind.Clean, 0, frequencyClass, TypoTextOutcome.FalsePositive, correctable: false, combined, edit) with { Authored = authored };

    private static RecordedTypo Fix(byte frequencyClass, bool combined = false, int edit = 0) =>
        Token(combined ? TypoRunKind.Combined : TypoRunKind.Typo, 0, frequencyClass, TypoTextOutcome.Correct, correctable: true, combined, edit);

    private static RecordedTypo Wrong(byte frequencyClass, bool combined = false) =>
        Token(combined ? TypoRunKind.Combined : TypoRunKind.Typo, 0, frequencyClass, TypoTextOutcome.Wrong, correctable: false, combined);

    private static RecordedTypo Shaped(RecordedTypo token, int letters = 5, bool titleCase = false) =>
        token with
        {
            Scored = new ScoredToken("ru", token.Scored.AsTyped, [], token.Scored.Set)
            {
                Typos = [[token.Scored.Typos[0][0] with { Letters = letters, TitleCase = titleCase }]],
            },
        };

    private static RecordedTypo Token(TypoRunKind kind, int group, byte frequencyClass, TypoTextOutcome outcome, bool correctable, bool combined, int edit = 0)
    {
        LayoutId layout = combined ? _us : _ru;
        var scored = new ScoredToken("ru", [new ScoreTerms(0, -4, false)], [], ThresholdSetId.TypoAutoVerified)
        {
            Typos = [[new ScoredTypo(new ScoredLayout(layout, combined ? "en" : "ru", combined ? "Latin" : "Cyrillic", new ScoreTerms(frequencyClass, -2, false)), -edit, combined)]],
        };
        return new RecordedTypo(kind, group, scored, [], [outcome], correctable);
    }

    /// <summary>A typo corpus of ru (51,000 clean words, 2,600 authored words, 10,000 typo tokens) and en→ru (10,000 typo tokens).</summary>
    private static RecordedTypoCorpus Synthetic(RecordedTypo[] tokens) =>
        new(
            ["ru"],
            [("en", "ru")],
            [51_000],
            [2_600],
            [10_000],
            [Math.Max(1, tokens.Count(token => token.Kind == TypoRunKind.Typo && token.Correctable))],
            [0],
            [10_000],
            [Math.Max(1, tokens.Count(token => token.Kind == TypoRunKind.Combined && token.Correctable))],
            [0],
            tokens);
}
