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
    public void TheReplay_DecidesABlockedWord_AsTheEngine_AndLeavesItWithoutTheShortSet()
    {
        // ADR-0066: `the` is `еру` on both Cyrillic layouts, and `if` is `ша`; typed after a word that labels the history English.
        var lexicons = new TestLexicons(("en", ["hello", "if", "the"]), ("ru", ["еру", "ша"]), ("uk", ["еру"])) { FrequencyClass = 2 }
            .WithClass("en", "the", 26).WithClass("en", "if", 26);
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Fixture.Thresholds.WithShortVerified(new ThresholdSet(1_000, 1_000)) })
        {
            RecordedCorpus corpus = Recording.Record([new("en", "hello if the")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);

            Assert.Equal(0, Replay.Mismatches(corpus, recordedWith));
        }

        RecordedCorpus lowest = Recording.Record([new("en", "hello if the")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons);
        RecordedDecision[] fromRussian = [.. lowest.Runs.Single(run => !run.Clean && lowest.Directions[run.Group].From == "ru").Decisions];
        Assert.Equal((true, 1), (fromRussian[^1].Recorded.Converted, fromRussian[^1].Recorded.PairWords));
        var parameters = new ReplayParams(Recording.Thresholds.Weights, Recording.Thresholds.NormalVerified, Recording.Thresholds.NormalUnverified, Recording.Thresholds.Pair);
        long[] without = Replay.Run(lowest, parameters).PairCorrected;
        long[] with = Replay.Run(lowest, parameters with { Short = Recording.Thresholds.ShortVerified }).PairCorrected;
        Assert.All(without, count => Assert.Equal(0, count));
        Assert.All(with, count => Assert.Equal(1, count));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(2, false)]
    public void TheReplay_DecidesALeadingLetterKey_AsTheEngine_WithTheMainSet(byte frequencyClass, bool converts)
    {
        // ADR-0067: `,elm` is `будь`, and `elm` an English word whose veto labels the history where it stays.
        TestLexicons lexicons = new TestLexicons(("en", ["elm"]), ("ru", ["был"]), ("uk", ["будь"])) { FrequencyClass = 2 }.WithClass("uk", "будь", frequencyClass);
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Uniform(new ThresholdSet(2, 1)) })
        {
            RecordedCorpus corpus = Recording.Record([new("uk", "будь будь")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);

            Assert.Equal(0, Replay.Mismatches(corpus, recordedWith));
        }

        RecordedCorpus lowest = Recording.Record([new("uk", "будь")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons);
        RecordedDecision fromUs = lowest.Runs.Single(run => !run.Clean && lowest.Directions[run.Group].From == "en").Decisions.Single();
        Assert.Equal(converts, fromUs.Recorded.Converted);
        Assert.Equal(ThresholdSetId.LeadingLetterKey, fromUs.Scored!.Set);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(5)]
    public void TheReplay_DecidesTheListedWordsOfAdr0069_AsTheEngine(byte frequencyClass)
    {
        // `the` over `еру` first in a message, and `був` over the `ed` after its comma key.
        TestLexicons lexicons = new TestLexicons(("en", ["the", "ed"]), ("ru", ["еру"]), ("uk", ["еру", "був"])) { FrequencyClass = 2 }
            .WithClass("en", "the", frequencyClass).WithClass("uk", "був", frequencyClass)
            .WithSentenceStartWord("en", "the", "ru", "uk").WithPreferredTwin("uk", "був", "en");
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Fixture.Thresholds.WithShortVerified(new ThresholdSet(1_000, 1_000)), Uniform(new ThresholdSet(1_000, 1)) })
        {
            RecordedCorpus corpus = Recording.Record([new("en", "the the"), new("uk", "був був")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);

            Assert.Equal(0, Replay.Mismatches(corpus, recordedWith));
        }

        // The margin alone decides: no act is in reach.
        RecordedCorpus byMargin = Recording.Record(
            [new("en", "the"), new("uk", "був")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, Uniform(new ThresholdSet(1_000, 1)).WithShortVerified(new ThresholdSet(1_000, 1_000)));
        Assert.Equal(3, byMargin.Runs.Where(run => !run.Clean).SelectMany(run => run.Decisions).Count(decision => decision.Recorded.Converted));
    }

    /// <summary>ADR-0070: `букві`, a Ukrainian word, is `буквы` in Russian; `мысль` typed on the Ukrainian layout converts and labels the history Russian.</summary>
    private static RecordedCorpus RecordedTwin(Thresholds recordedWith, byte frequencyClass, string text = "мысль мысль мысль мысль буквы")
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["мысль", "буквы"]), ("uk", ["букві"])) { FrequencyClass = 9 }.WithClass("ru", "буквы", frequencyClass);
        return Recording.Record([new("ru", text)], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);
    }

    [Theory]
    [InlineData(20, "мысль мысль мысль мысль буквы", true)]
    [InlineData(2, "мысль мысль мысль мысль буквы", false)]
    [InlineData(20, "мысль мысль мысль буквы буквы", false)] // Three labels; then the newest is the veto's.
    public void TheReplay_DecidesATwin_AsTheEngine_WithTheMainSet(byte frequencyClass, string text, bool converts)
    {
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Uniform(new ThresholdSet(2, 1)) })
        {
            Assert.Equal(0, Replay.Mismatches(RecordedTwin(recordedWith, frequencyClass, text), recordedWith));
        }

        RecordedCorpus lowest = RecordedTwin(Recording.Thresholds, frequencyClass, text);
        RecordedDecision last = lowest.Runs.Single(run => !run.Clean && lowest.Directions[run.Group].From == "uk").Decisions[^1];
        Assert.Equal((ThresholdSetId.TwinWord, converts), (last.Scored!.Set, last.Recorded.Converted));
    }

    [Theory]
    [InlineData("там было там было", 2)]
    [InlineData("там мы выбрал там", 2)] // `мы` joins `выбрал`.
    [InlineData("мысль мысль мысль мысль мы", 5)] // Two letters in a Russian message.
    [InlineData("был было", 0)] // `біл` is a word that labels the history Ukrainian.
    public void TheReplay_DecidesTheTwinsOfAdr0078_AsTheEngine(string text, int converted)
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["там", "было", "был", "мы", "выбрал", "мысль"]), ("uk", ["там", "біло", "біл", "мі"])) { FrequencyClass = 9 }
            .WithClass("ru", "было", 30).WithClass("ru", "мы", 21).WithDominantTwin("ru", "было", "uk");
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Uniform(new ThresholdSet(2, 1)), Uniform(new ThresholdSet(1_000, 1)), Uniform(new ThresholdSet(2, 14)) })
        {
            Assert.Equal(0, Replay.Mismatches(Recording.Record([new("ru", text)], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith), recordedWith));
        }

        RecordedCorpus corpus = Recording.Record([new("ru", text)], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, Uniform(new ThresholdSet(2, 1)));
        RecordedRun fromUk = corpus.Runs.Single(run => !run.Clean && corpus.Directions[run.Group].From == "uk");
        Assert.Equal(converted, fromUk.Decisions.Sum(decision => decision.Recorded.Converted ? 1 + decision.Recorded.PairWords : 0));
    }

    private static RecordedCorpus RecordedTelling(string language, string text, Thresholds recordedWith)
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["там", "она", "была"]), ("uk", ["там", "он", "біла"])) { FrequencyClass = 9 }.WithClass("ru", "была", 20);
        return Recording.Record([new(language, text)], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);
    }

    [Theory]
    [InlineData("была она", 1)] // The telling word takes the word before it along (ADR-0080).
    [InlineData("там была там она", 1)]
    [InlineData("была она была", 2)]
    [InlineData("она была", 1)] // One telling word (ADR-0079).
    [InlineData("там она была", 1)]
    [InlineData("была была она была", 0)] // The first `біла` stays and labels the history Ukrainian.
    [InlineData("она была она была", 2)]
    [InlineData("там была", 0)]
    public void TheReplay_DecidesATwinAfterATellingWord_AsTheEngine(string text, int converted)
    {
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Uniform(new ThresholdSet(2, 1)), Uniform(new ThresholdSet(1_000, 1)) })
        {
            Assert.Equal(0, Replay.Mismatches(RecordedTelling("ru", text, recordedWith), recordedWith));
        }

        RecordedCorpus corpus = RecordedTelling("ru", text, Recording.Thresholds);
        int fromUkrainian = Array.IndexOf(corpus.Directions, ("uk", "ru"));
        Assert.Equal(converted, corpus.Runs.Single(run => !run.Clean && run.Group == fromUkrainian).Decisions.Count(decision => decision.Recorded.Converted));
    }

    [Theory]
    [InlineData("был там", 0, 0)]
    [InlineData("был она", 1, 1)]
    [InlineData("мы там был она", 2, 1)] // Past a shared word.
    [InlineData("мы был выбрал", 3, 1)] // Before a converted word: `вібрал` with its two words.
    [InlineData("была была она", 0, 0)] // Each keeps the other.
    public void TheReplay_DecidesTheWordsBeforeATellingOrConvertedWord_AsTheEngine(string text, int right, int conversions)
    {
        // ADR-0080. Every word taken must count as its own text, however far before the token it stands.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["там", "она", "была", "был", "мы", "выбрал"]), ("uk", ["там", "біла", "біл", "мі"])) { FrequencyClass = 9 }
            .WithClass("ru", "был", 20).WithClass("ru", "мы", 20).WithClass("ru", "выбрал", 30);
        RecordedCorpus Record(Thresholds recordedWith) => Recording.Record([new("ru", text)], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);
        foreach (Thresholds recordedWith in new[] { Recording.Thresholds, Fixture.Thresholds, Uniform(new ThresholdSet(2, 1)), Uniform(new ThresholdSet(12, 1)), Uniform(new ThresholdSet(1_000, 1)) })
        {
            Assert.Equal(0, Replay.Mismatches(Record(recordedWith), recordedWith));
        }

        Thresholds set = Uniform(new ThresholdSet(5, 1));
        RecordedCorpus corpus = Record(set);
        int fromUkrainian = Array.IndexOf(corpus.Directions, ("uk", "ru"));
        var parameters = new ReplayParams(set.Weights, set.NormalVerified, set.NormalUnverified, set.Pair, set.ShortVerified);
        ReplayMetrics replayed = Replay.Run(corpus, parameters);
        Assert.Equal((right, 0), (replayed.PairCorrected[fromUkrainian] + replayed.Corrected[fromUkrainian], replayed.PairWrong[fromUkrainian]));
        Assert.Equal(conversions, corpus.Runs.Single(run => !run.Clean && run.Group == fromUkrainian).Decisions.Count(decision => decision.Recorded.Converted));
    }

    [Theory]
    [InlineData("она hallo біла", 0)]
    [InlineData("hallo она біла", 1)]
    public void TheReplay_ForgetsTheTellingWordsBeforeTheUsersSwitch_AsTheEngine(string text, int changed)
    {
        // Clean Ukrainian text; `hallo` is typed on US after the user's own switch, and is no word, so that it labels nothing.
        RecordedCorpus corpus = RecordedTelling("uk", text, Recording.Thresholds);

        Assert.Equal(0, Replay.Mismatches(corpus, Recording.Thresholds));
        Assert.Equal(changed, corpus.Runs.Single(run => run.Clean).Decisions.Count(decision => decision.Recorded.Converted));

        // The search counts what the replay decides: here false positives.
        int ukrainian = Array.IndexOf(corpus.Languages, "uk");
        var probe = new Calibrator.MainProbe(corpus, new ThresholdGrid(1, 14, 1, 3), Recording.Thresholds.Weights, fixedCaps: null);
        ReplayMetrics replayed = Replay.Run(corpus, new ReplayParams(Recording.Thresholds.Weights, Recording.Thresholds.NormalVerified, Recording.Thresholds.NormalUnverified), probe);
        Assert.Equal((changed, changed), (replayed.FalsePositives[ukrainian], probe.Counts.At(ukrainian, 0, 0)));
    }

    [Fact]
    public void ATellingWordThatConvertedInTheRecording_TellsWhereAReplayKeepsIt()
    {
        // `она` is `jyf` on US, a word here: a blocked word (ADR-0066), which the lowest thresholds convert and higher ones leave.
        TestLexicons lexicons = new TestLexicons(("en", ["jyf"]), ("ru", ["она", "была"]), ("uk", ["біла"])) { FrequencyClass = 9 }.WithClass("en", "jyf", 30).WithClass("ru", "была", 20);
        Thresholds keeps = Recording.Thresholds.WithShortVerified(new ThresholdSet(1_000, 1_000));
        RecordedCorpus Record(Thresholds recordedWith) => Recording.Record([new("uk", "она біла")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, recordedWith);

        RecordedCorpus converted = Record(Recording.Thresholds);
        RecordedCorpus kept = Record(keeps);

        Assert.Equal([true, false], converted.Runs.Single(run => run.Clean).Decisions.Select(decision => decision.Recorded.Converted));
        Assert.Equal([false, true], kept.Runs.Single(run => run.Clean).Decisions.Select(decision => decision.Recorded.Converted));
        Assert.Equal((0, 0), (Replay.Mismatches(converted, Recording.Thresholds), Replay.Mismatches(kept, keeps)));

        // The first recording replayed under the other thresholds decides as the second, and the search counts the same.
        int ukrainian = Array.IndexOf(converted.Languages, "uk");
        var probe = new Calibrator.MainProbe(converted, new ThresholdGrid(1, 14, 1, 3), keeps.Weights, fixedCaps: null);
        ReplayMetrics replayed = Replay.Run(converted, new ReplayParams(keeps.Weights, keeps.NormalVerified, keeps.NormalUnverified, Short: keeps.ShortVerified), probe);
        Assert.Equal((1, 1), (replayed.FalsePositives[ukrainian], probe.Counts.At(ukrainian, 0, 0)));
    }

    [Fact]
    public void TheSearchForTheMainSets_CountsATwin_AsTheReplayDecidesIt()
    {
        // Evidence of the twin 20 − 9 + 1 of the context, whatever the margin: the act alone decides.
        RecordedCorpus corpus = RecordedTwin(Recording.Thresholds, 20);
        int fromUkrainian = Array.IndexOf(corpus.Directions, ("uk", "ru"));
        var grid = new ThresholdGrid(1, 14, 1, 3);
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var parameters = new ReplayParams(Recording.Thresholds.Weights, lowest, lowest);
        var probe = new Calibrator.MainProbe(corpus, grid, parameters.Weights, fixedCaps: null);

        _ = Replay.Run(corpus, parameters, probe);

        // `буквы` is no correctable token (the veto keeps its as-typed form): a twin of another language than the token's own counts as wrong.
        RecordedDecision twin = corpus.Runs.Single(run => !run.Clean && run.Group == fromUkrainian).Decisions[^1];
        var asWrong = new RecordedCorpus(corpus.Languages, corpus.Directions, corpus.CleanWords, corpus.BrokenWords, corpus.Correctable, [new RecordedRun(false, fromUkrainian, [twin with { OwnTexts = 0 }])]);
        var wrong = new Calibrator.MainProbe(asWrong, grid, parameters.Weights, fixedCaps: null);
        wrong.Scored(asWrong.Runs[0], asWrong.Runs[0].Decisions[0], caps: false, ["ru", "ru", "ru", "ru"]);
        int metric = corpus.Languages.Length + corpus.Directions.Length + fromUkrainian;
        Assert.Equal([1L, 1L, 0L], new[] { (0, 0), (11, 2), (12, 0) }.Select(cell => wrong.Counts.At(metric, cell.Item1, cell.Item2)));
        Assert.Equal(0, probe.Counts.At(metric, 0, 0));

        var stays = new Calibrator.MainProbe(asWrong, grid, parameters.Weights, fixedCaps: null);
        stays.Scored(asWrong.Runs[0], asWrong.Runs[0].Decisions[0], caps: false, ["ru", "ru", "ru", "ru", "uk"]);
        Assert.Equal(0, stays.Counts.At(metric, 0, 0));
    }

    [Fact]
    public void AWordAfterALeadingLetterKey_ThatNoRuleKept_IsRecordedWithTheMainSet()
    {
        // `,skj` is `было`: `skj` is long and no word, so the token is decided as any other, here for too little Evidence.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["было"])) { FrequencyClass = 2 };

        RecordedCorpus corpus = Recording.Record([new("ru", "было")], [], [Layouts.Us, Layouts.Russian], lexicons, Uniform(new ThresholdSet(1_000, 1)));

        RecordedDecision decision = corpus.Runs.Single(run => !run.Clean).Decisions.Single();
        Assert.Equal((ThresholdSetId.NormalVerified, NoActionReason.InsufficientEvidence), (decision.Scored!.Set, decision.Recorded.Reason));
    }

    [Theory]
    [InlineData("ru", "и мама так")]
    [InlineData("uk", "і мама так")]
    [InlineData("ru", "я мама так")]
    public void TheReplay_DecidesAPairWhoseShortWordTellsTheLanguage_AsTheEngine(string language, string text)
    {
        // ADR-0055: мама and так are typed alike in Russian and Ukrainian; the language и or і tells labels the history that так
        // is decided in, and я, a word of both, leaves it open.
        var lexicons = new TestLexicons(("ru", ["и", "я", "мама", "так"]), ("uk", ["і", "я", "мама", "так"]), ("en", ["hello"])) { FrequencyClass = 10 };

        RecordedCorpus corpus = Recording.Record([new(language, text)], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons);

        Assert.Equal(0, Replay.Mismatches(corpus, Recording.Thresholds));
        RecordedRun fromUs = corpus.Runs.Single(run => !run.Clean && corpus.Directions[run.Group].From == "en");
        Assert.Equal(1U, fromUs.Decisions.Single(decision => decision.Pairs.Count > 0).OwnPairs);
        Assert.Equal(text.StartsWith('я') ? null : language, fromUs.Decisions[^1].Recorded.TargetLanguage);
    }

    /// <summary>
    /// ADR-0057: the short words of a run typed on US, from the farthest: в of class 2, и and я of class 9, before дома of class 9.
    /// Each has the Evidence of its class (the character models weigh no word against another).
    /// </summary>
    private static RecordedCorpus RecordedRunOf(Thresholds recordedWith)
    {
        TestLexicons lexicons = new TestLexicons(("ru", ["я", "и", "в", "дома"]), ("en", ["hello"])) { FrequencyClass = 9 }.WithClass("ru", "в", 2);
        return Recording.Record([new("ru", "в и я дома")], [], [Layouts.Us, Layouts.Russian], lexicons, recordedWith);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(5, 2)]
    [InlineData(20, 0)]
    public void TheReplay_JudgesARunOfShortWords_AsTheEngine_UpToTheFirstThatDoesNotConvert(double pairAct, int converted)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        Thresholds thresholds = WithPair(new ThresholdSet(pairAct, double.Epsilon));

        RecordedCorpus corpus = RecordedRunOf(thresholds);
        ReplayMetrics fromLowest = Replay.Run(RecordedRunOf(Recording.Thresholds), new ReplayParams(thresholds.Weights, lowest, lowest, thresholds.Pair));

        Assert.Equal(0, Replay.Mismatches(corpus, thresholds));
        Assert.Equal(converted, Assert.Single(corpus.Runs, run => !run.Clean).Decisions[^1].Recorded.PairWords);
        Assert.Equal([(long)converted], fromLowest.PairCorrected);
        Assert.Equal([0L], fromLowest.PairWrong);
    }

    [Fact]
    public void ARunsShortWordsThatHaveAnotherText_AreCountedWrong_EachByItself()
    {
        // ы is no word here, but its key types the Ukrainian word і on the US layout: the farther word of the run becomes another
        // text than its own, the nearer one, я, its own.
        var lexicons = new TestLexicons(("ru", ["я", "дома"]), ("uk", ["і", "я", "дома"]), ("en", ["hello"])) { FrequencyClass = 9 };
        RecordedCorpus corpus = Recording.Record([new("ru", "ы я дома")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons);
        int fromUs = Array.IndexOf(corpus.Directions, ("en", "ru"));
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);

        ReplayMetrics metrics = Replay.Run(corpus, new ReplayParams(Recording.Thresholds.Weights, lowest, lowest, lowest));

        Assert.Equal(0b01U, corpus.Runs.Single(run => !run.Clean && run.Group == fromUs).Decisions[^1].OwnPairs);
        Assert.Equal((1L, 1L), (metrics.PairCorrected[fromUs], metrics.PairWrong[fromUs]));
    }

    [Fact]
    public void ThePairsSearch_CountsAShortWord_OnlyWhereEveryNearerOneOfItsRunConverts()
    {
        // The nearest is the weakest here: в (class 2) before дома; и and я (class 9) before it convert only where it does.
        TestLexicons lexicons = new TestLexicons(("ru", ["я", "и", "в", "дома"]), ("en", ["hello"])) { FrequencyClass = 9 }.WithClass("ru", "в", 2);
        RecordedCorpus corpus = Recording.Record([new("ru", "и я в дома")], [], [Layouts.Us, Layouts.Russian], lexicons);
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var parameters = new ReplayParams(Recording.Thresholds.Weights, lowest, lowest, lowest);
        var grid = new ThresholdGrid(1, 12, 1, 3);
        var probe = new Calibrator.PairProbe(corpus, grid, parameters.Weights, parameters.Main);

        _ = Replay.Run(corpus, parameters, probe);

        const int corrected = 1; // After the false positives of the one clean language.
        long[] replayed = [.. Enumerable.Range(0, grid.ActCount).Select(i => Replay.Run(corpus, parameters with { Pair = grid.SetOf(i, 0) }).PairCorrected[0])];
        Assert.Equal(replayed, Enumerable.Range(0, grid.ActCount).Select(i => probe.Counts.At(corrected, i, 0)));
        Assert.Equal([0L, 3L], replayed.Distinct().Order());
    }

    [Theory]
    [InlineData(5, 1)] // `мы` leads `мі` by 5, and by 6 with the label of `выбрал`.
    [InlineData(7, 0)]
    public void ThePairsSearch_CountsAShortTwin_InEveryCellAlike(double mainMargin, long expected)
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["там", "мы", "выбрал"]), ("uk", ["там", "мі"])) { FrequencyClass = 9 }.WithClass("ru", "мы", 14);
        LayoutInfo[] installed = [Layouts.Russian, Layouts.Ukrainian];
        RecordedCorpus corpus = Recording.Record([new("ru", "там мы выбрал")], [], installed, lexicons);
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var parameters = new ReplayParams(Recording.Thresholds.Weights, new ThresholdSet(double.Epsilon, mainMargin), lowest, lowest);
        var grid = new ThresholdGrid(1, 12, 1, 3);
        var probe = new Calibrator.PairProbe(corpus, grid, parameters.Weights, parameters.Main);

        _ = Replay.Run(corpus, parameters, probe);

        const int corrected = 1; // After the false positives of the one clean language.
        Assert.Equal(
            Enumerable.Range(0, grid.ActCount).Select(i => Replay.Run(corpus, parameters with { Pair = grid.SetOf(i, 0) }).PairCorrected[0]),
            Enumerable.Range(0, grid.ActCount).Select(i => probe.Counts.At(corrected, i, 0)));
        Assert.Equal(expected, probe.Counts.At(corrected, grid.ActCount - 1, 0));
    }

    [Theory]
    [InlineData(5, 1)] // `была` leads `біла` by 5, and by 6 with the label of `она`.
    [InlineData(7, 0)]
    public void ThePairsSearch_CountsALongerTwin_InEveryCellAlike_ByTheMainAct(double mainAct, long expected)
    {
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["она", "была"]), ("uk", ["біла"])) { FrequencyClass = 9 }.WithClass("ru", "была", 14);
        RecordedCorpus corpus = Recording.Record([new("ru", "была она")], [], [Layouts.Russian, Layouts.Ukrainian], lexicons);
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var parameters = new ReplayParams(Recording.Thresholds.Weights, new ThresholdSet(mainAct, 1), lowest, lowest);
        var grid = new ThresholdGrid(1, 12, 1, 3);
        var probe = new Calibrator.PairProbe(corpus, grid, parameters.Weights, parameters.Main);

        ReplayMetrics replayed = Replay.Run(corpus, parameters, probe);

        const int corrected = 1; // After the false positives of the one clean language.
        Assert.Equal((expected, expected), (replayed.PairCorrected[0], probe.Counts.At(corrected, grid.ActCount - 1, 0)));
    }

    [Fact]
    public void ATellingWordTheScoresSaw_StillTakesTheWordsBeforeIt_InTheReplay()
    {
        // `она` is `jyf` on US, a word here that does not lead it far enough (ADR-0066): it stays, and `біла` goes with it (ADR-0080).
        TestLexicons lexicons = new TestLexicons(("en", ["jyf"]), ("ru", ["она", "была"]), ("uk", ["біла"])) { FrequencyClass = 9 }.WithClass("ru", "была", 20);
        Thresholds keeps = Recording.Thresholds.WithShortVerified(new ThresholdSet(1_000, 1_000));

        RecordedCorpus corpus = Recording.Record([new("ru", "была она")], [], [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], lexicons, keeps);

        RecordedDecision last = corpus.Runs.Single(run => !run.Clean && corpus.Directions[run.Group].From == "uk").Decisions[^1];
        Assert.Equal((ThresholdSetId.BlockedWord, 1), (last.Scored!.Set, last.Recorded.PairWords));
        Assert.Equal(0, Replay.Mismatches(corpus, keeps));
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
        // 37,500 clean words: the stricter set may keep 1 false positive, normal.verified 3 (80 % of their caps). With weights 1, a token of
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
    public void TheSearch_TakesALeadingLetterKeysToken_AsAnyOther()
    {
        // ADR-0067: it converts by the act and the margin of normal.verified, not by the margin alone as a preferred twin.
        RecordedCorpus plain = Synthetic(clean: [1, 2, 3, 4, 5, 6], correctable: [4, 6, 8, 10], wrong: []);
        RecordedCorpus leading = plain with
        {
            Runs = [.. plain.Runs.Select(run => run with
            {
                Decisions = [.. run.Decisions.Select(decision => decision with { Scored = decision.Scored! with { Set = ThresholdSetId.LeadingLetterKey, Vetoed = NoActionReason.ShortWord } })],
            })],
        };

        WeightResult expected = Calibrator.AtWeights(plain, ThresholdGrid.Default, _weights);
        WeightResult result = Calibrator.AtWeights(leading, ThresholdGrid.Default, _weights);

        Assert.Equal((expected.Stricter.Set, expected.NormalVerified.Set), (result.Stricter.Set, result.NormalVerified.Set));
    }

    [Fact]
    public void TheSearch_TakesAPreferredWordAfterALeadingLetterKey_ByTheMarginAlone()
    {
        // ADR-0069: like a word that gives way to its preferred twin.
        RecordedCorpus plain = Synthetic(clean: [1, 2, 3, 4, 5, 6], correctable: [4, 6, 8, 10], wrong: []);
        WeightResult twin = Calibrator.AtWeights(With(ThresholdSetId.NormalVerified), ThresholdGrid.Default, _weights);
        WeightResult preferred = Calibrator.AtWeights(With(ThresholdSetId.LeadingLetterKey), ThresholdGrid.Default, _weights);

        Assert.Equal((twin.Stricter.Set, twin.NormalVerified.Set), (preferred.Stricter.Set, preferred.NormalVerified.Set));
        Assert.NotEqual(Calibrator.AtWeights(plain, ThresholdGrid.Default, _weights).NormalVerified.Set, preferred.NormalVerified.Set);

        RecordedCorpus With(ThresholdSetId set) => plain with
        {
            Runs = [.. plain.Runs.Select(run => run with
            {
                Decisions = [.. run.Decisions.Select(decision => decision with { Scored = decision.Scored! with { Set = set, Vetoed = NoActionReason.Veto, Preferred = 0 } })],
            })],
        };
    }

    [Fact]
    public void TheWrongLanguageTarget_BindsTheSearchToo()
    {
        // 37,500 broken words allow 3 wrong-language conversions (80 % of the cap): four of Evidence 9 push act above 9, and the correctable
        // tokens of Evidence 10 and 12 keep it at most 10.
        RecordedCorpus corpus = Synthetic(clean: [], correctable: [8, 10], wrong: [7, 7, 7, 7]);

        WeightResult result = Calibrator.AtWeights(corpus, ThresholdGrid.Default, _weights);

        Assert.Equal(10, result.Stricter.Set.Act);
        Assert.Equal(1.0, result.Stricter.Score.MinimumRecall);
        Assert.Equal([0L], result.Stricter.Metrics.Wrong);
    }

    [Fact]
    public void TheSearch_KeepsEachRateAtEightyPercentOfItsTarget()
    {
        // 30,000 words (ADR-0038): normal.verified's target, 3 false positives, is searched under 2.4, the stricter set's 1
        // under 0.8, the wrong-language target's 3 under 2.4. Clean Evidence 3 to 8 and three wrong conversions of
        // Evidence 9: the stricter set must convert no clean token (act above 8) and at most two wrong ones (above 9 then);
        // normal.verified at most two clean tokens. One text each: every Margin is +∞, so any margin does.
        RecordedCorpus corpus = Synthetic(clean: [1, 2, 3, 4, 5, 6], correctable: [4, 6, 8, 10], wrong: [7, 7, 7], words: 30_000);

        WeightResult result = Calibrator.AtWeights(corpus, ThresholdGrid.Default, _weights);

        Assert.Equal(10, result.Stricter.Set.Act);
        Assert.Equal((0L, 0L), (result.Stricter.Metrics.FalsePositives[0], result.Stricter.Metrics.Wrong[0]));
        Assert.Equal((10.0, 0L), (result.NormalVerified.Set.Act, result.NormalVerified.Metrics.Wrong[0]));
        Assert.Equal(0.8, CalibrationTargets.Headroom);
        Assert.Equal((0.8 / 10_000, 0.8 / 30_000, 0.8 / 100_000, 0.8 / 10_000), (CalibrationTargets.NormalVerified, CalibrationTargets.Stricter, CalibrationTargets.Pair, CalibrationTargets.WrongLanguage));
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

    [Fact]
    public void TheCommittedTypoValues_AreCalibrated()
    {
        // Ticket 084 replaces ticket 082's and 083's provisional typo values by calibrated ones, which the provenance says; ticket 117 calibrated them alone, on
        // the layout sets of 084's calibration, so each part names its calibrator.
        Thresholds committed = Thresholds.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json")));

        Assert.Equal(TypoCalibrationResult.Provenance, committed.Provenance!.Typo);
        Assert.Contains(CalibrationCommand.Version, committed.Provenance.Typo, StringComparison.Ordinal);
        Assert.Equal("084.1", committed.Provenance.Harness);
    }

    private static RecordedCorpus Record(Thresholds thresholds) =>
        Recording.Record(Fixture.Documents, [], Fixture.Setup().Installed, Fixture.Lexicons(), thresholds);

    /// <summary>The recording's thresholds with the pair set given.</summary>
    private static Thresholds WithPair(ThresholdSet pair)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var typo = new TypoThresholdSets(lowest, lowest, lowest);
        return new Thresholds(Recording.Thresholds.Weights, lowest, lowest, lowest, lowest, pair, typo, typo);
    }

    private static Thresholds Uniform(ThresholdSet set) => new(new ScoringWeights(1, 1, 1, 1, 1), set, set, set, set, set, new TypoThresholdSets(set, set, set), new TypoThresholdSets(set, set, set));

    private static ThresholdsProvenance Provenance()
    {
        string hash = new('a', 64);
        return new ThresholdsProvenance("test", "calibration", new Dictionary<string, string> { ["en"] = hash }, new Dictionary<string, string> { ["corpus"] = hash }, "test");
    }

    /// <summary>
    /// A recorded corpus of en and ru→en of as many clean and broken words as given (37,500 by default: with the search's
    /// headroom of 80 %, a cap of 1 false positive of the stricter set, 3 of <c>normal.verified</c> and 3 wrong-language
    /// conversions, ADR-0038), each token a run of its own: clean
    /// tokens, correctable broken ones converting to their own text, and broken ones whose only text is not their own.
    /// Each token's one text has the class given and −2 per symbol; its as-typed text −4.
    /// </summary>
    private static RecordedCorpus Synthetic(byte[] clean, byte[] correctable, byte[] wrong, long words = 37_500)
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

        return new RecordedCorpus(["en"], [("ru", "en")], [words], [words], [correctable.Length], runs);
    }

    private static RecordedDecision Veto(string language) =>
        new(language, null, [], false, 0, 0, new Dictionary<string, ManualLayout>(), new RecordedChoice(false, NoActionReason.Veto, null, null, 0));

    private static RecordedDecision Decision(byte frequencyClass, LayoutId layout, bool correctable, bool? own = null)
    {
        string language = layout == _us ? "en" : "ru";
        string script = layout == _us ? "Latin" : "Cyrillic";
        var scored = new ScoredToken(
            "uk",
            [new ScoreTerms(0, -4, false)],
            [[new ScoredLayout(layout, language, script, new ScoreTerms(frequencyClass, -2, false))]],
            ThresholdSetId.NormalVerified);
        return new RecordedDecision(null, scored, [], correctable, OwnTexts: own ?? layout == _us ? 1UL : 0, OwnPairs: 0, new Dictionary<string, ManualLayout>(), default);
    }
}
