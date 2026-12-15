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
    // Evidence c + 2; one text each, so every Margin is +∞. 37,500 clean words: 1 typo correction (80 % of 1 per 30,000),
    // 0 combined ones (80 % of 1 per 100,000: 0.3), 30 hints (80 % of 1 per 1,000); 10,000 typo tokens: 8 wrong fixes.

    [Fact]
    public void TheTypoSets_AreTheHighestActWithTheHighestRecall_UnderTheFalsePositiveTarget()
    {
        // Clean typo corrections of Evidence 13 to 18: one may happen, so act is above 17; correct fixes of Evidence 14, 16,
        // 18, 20: at most 18 keeps the most, and the highest act of equal recall is chosen.
        RecordedTypoCorpus corpus = Synthetic(
            [.. new byte[] { 11, 12, 13, 14, 15, 16 }.Select(c => Clean(c)), .. new byte[] { 12, 14, 16, 18 }.Select(c => Fix(c))]);

        TypoPoint point = TypoCalibrator.AtEditWeight(corpus, ThresholdGrid.Default, _weights, 2);

        Assert.Equal(new ThresholdSet(18, 30), point.TypoUnverified.Set);
        Assert.Equal(new ThresholdSet(18, 30), point.TypoVerified.Set);
        Assert.Equal((true, 0.5), (point.TypoVerified.Score.Feasible, point.TypoVerified.Score.MinimumRecall));
        Assert.Equal(1L, point.Metrics.CleanTypo[0]);
    }

    [Fact]
    public void TheAuthoredSets_HaveCapsOfTheirOwn_AsTheGateChecksThem()
    {
        // 2,600 authored words allow no typo correction (80 % of 1 per 30,000: 0.07), though the corpus allows 1: a clean
        // authored text of Evidence 19 keeps act above 19 (ticket 084, decision of the user of 2026-12-15).
        RecordedTypoCorpus corpus = Synthetic([Clean(17, authored: true), Fix(16), Fix(18)]);

        TypoPoint point = TypoCalibrator.AtEditWeight(corpus, ThresholdGrid.Default, _weights, 2);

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
        // Nine wrong fixes of Evidence 16 against 8 allowed: act above 16; the correct fix of Evidence 20 keeps it at most 20.
        RecordedTypoCorpus corpus = Synthetic([.. Enumerable.Repeat(Wrong(14), 9), Fix(18)]);

        TypoPoint point = TypoCalibrator.AtEditWeight(corpus, ThresholdGrid.Default, _weights, 2);

        Assert.Equal(20, point.TypoVerified.Set.Act);
        Assert.Equal((0L, 1.0), (point.Metrics.TypoWrong[0], point.TypoVerified.Score.MinimumRecall));
    }

    [Fact]
    public void TheCombinedSets_AreAtLeastTheTypoSets()
    {
        // A correct typo fix of Evidence 20 sets the typo sets at 20; a correct combined fix of Evidence 10 would take 10, but
        // each combined set is at least the typo set of its use (ADR-0035).
        RecordedTypoCorpus corpus = Synthetic([Fix(18), Fix(8, combined: true)]);

        TypoPoint point = TypoCalibrator.AtEditWeight(corpus, ThresholdGrid.Default, _weights, 2);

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

        TypoPoint point = TypoCalibrator.AtEditWeight(corpus, ThresholdGrid.Default, _weights, 2);

        Assert.True(point.CombinedAtBounds);
        ThresholdSet bound = ThresholdGrid.Default.SetOf(ThresholdGrid.Default.ActCount - 1, ThresholdGrid.Default.MarginCount - 1);
        Assert.Equal((bound, bound), (point.CombinedVerified.Set, point.CombinedUnverified.Set));
        Assert.False(point.CombinedVerified.Score.Feasible);
    }

    [Fact]
    public void TheHintSet_KeepsCleanHintsUnderItsTarget_AndHintsTheMostCorrectFixes()
    {
        // Nine wrong fixes of Evidence 15 push the auto sets above 15, out of reach of the correct fix of Evidence 15. 40 clean
        // typo texts of Evidence 14 against 30 hints allowed: the hint set's act is above 14, and at most 15 hints the fix.
        RecordedTypoCorpus corpus = Synthetic([.. Enumerable.Repeat(Wrong(13), 9), .. Enumerable.Repeat(Clean(12), 40), Fix(13)]);

        TypoPoint point = TypoCalibrator.AtEditWeight(corpus, ThresholdGrid.Default, _weights, 2);

        Assert.True(point.TypoVerified.Set.Act > 15, point.TypoVerified.Set.ToString());
        Assert.Equal(new ThresholdSet(15, 30), point.TypoHint.Set);
        Assert.Equal((0L, 1.0), (point.Metrics.CleanHints[0], point.TypoHint.Score.MinimumRecall));
    }

    [Fact]
    public void TheEditWeight_ThatCorrectsTheMost_UnderTheTargets_IsChosen()
    {
        // Two clean corrections with a distant key (edit −1), class 16: Evidence 18 − w5; a correct fix of a plausible edit,
        // class 14: Evidence 16. With w5 0.5 the clean ones score above the fix, so no act fixes it under the target; with
        // w5 4 they fall to 14, under it.
        RecordedTypoCorpus corpus = Synthetic([Clean(16, edit: 1), Clean(16, edit: 1), Fix(14)]);

        TypoCalibrationResult result = TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, _weights, [0.5, 4]);

        Assert.Equal([0.5, 4.0], result.Points.Select(point => point.EditWeight));
        Assert.Equal(0.0, result.Points[0].TypoVerified.Score.MinimumRecall);
        Assert.Equal(4, result.Chosen.EditWeight);
        Assert.Equal((true, 1.0), (result.Chosen.TypoVerified.Score.Feasible, result.Chosen.TypoVerified.Score.MinimumRecall));
    }

    [Fact]
    public void TheCalibratedSets_KeepTheirOrders_AndParse()
    {
        RecordedTypoCorpus corpus = Synthetic([Clean(11), Fix(16), Fix(14, combined: true), Wrong(15, combined: true)]);

        TypoCalibrationResult result = TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, _weights);
        string json = result.With(Fixture.Thresholds).ToJson();

        Thresholds parsed = Thresholds.Parse(json); // format 3's orders checked
        Assert.Equal(result.Chosen.EditWeight, parsed.Weights.Edit);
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

    private static RecordedTypo Token(TypoRunKind kind, int group, byte frequencyClass, TypoTextOutcome outcome, bool correctable, bool combined, int edit = 0)
    {
        LayoutId layout = combined ? _us : _ru;
        var scored = new ScoredToken("ru", [new ScoreTerms(0, -4, false)], [], ThresholdSetId.TypoAutoVerified)
        {
            Typos = [[new ScoredTypo(new ScoredLayout(layout, combined ? "en" : "ru", combined ? "Latin" : "Cyrillic", new ScoreTerms(frequencyClass, -2, false)), -edit, combined)]],
        };
        return new RecordedTypo(kind, group, scored, [], [outcome], correctable);
    }

    /// <summary>A typo corpus of ru (37,500 clean words, 2,600 authored words, 10,000 typo tokens) and en→ru (10,000 typo tokens).</summary>
    private static RecordedTypoCorpus Synthetic(RecordedTypo[] tokens) =>
        new(
            ["ru"],
            [("en", "ru")],
            [37_500],
            [2_600],
            [10_000],
            [Math.Max(1, tokens.Count(token => token.Kind == TypoRunKind.Typo && token.Correctable))],
            [0],
            [10_000],
            [Math.Max(1, tokens.Count(token => token.Kind == TypoRunKind.Combined && token.Correctable))],
            [0],
            tokens);
}
