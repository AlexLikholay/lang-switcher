using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// What a replay decides with (ticket 052): the weights; the set of tokens the recording decided with
/// <c>normal.verified</c> (<see cref="Main"/>) and of those in ALL CAPS, which it decided with <c>normal.unverified</c>
/// (<see cref="Caps"/>); and the <c>pair</c> set, none where the retroactive pair correction is off.
/// </summary>
/// <param name="Weights">The weights of the terms.</param>
/// <param name="Main">The set of every token but those in ALL CAPS.</param>
/// <param name="Caps">The set of the tokens in ALL CAPS.</param>
/// <param name="Pair">The <c>pair</c> set; none where the retroactive pair correction is off.</param>
/// <param name="Short">
/// The <c>short.verified</c> set of the listed short words (ADR-0049); none: they convert nothing, as before ADR-0049, so that
/// the main sets' search is not changed by them. The blocked words (ADR-0066) take its act, and convert nothing without it either.
/// </param>
internal sealed record ReplayParams(ScoringWeights Weights, ThresholdSet Main, ThresholdSet Caps, ThresholdSet? Pair = null, ThresholdSet? Short = null);

/// <summary>What a replay counted, by the recorded corpus's languages and directions (ticket 052).</summary>
internal sealed class ReplayMetrics(RecordedCorpus corpus)
{
    /// <summary>The corpus counted.</summary>
    internal RecordedCorpus Corpus { get; } = corpus;

    /// <summary>The conversions in the clean text of each language: false positives.</summary>
    internal long[] FalsePositives { get; } = new long[corpus.Languages.Length];

    /// <summary>The short words the retroactive pair converted in the clean text of each language: false positives of <c>pair</c>.</summary>
    internal long[] PairFalsePositives { get; } = new long[corpus.Languages.Length];

    /// <summary>The correctable tokens of each direction converted to their own text.</summary>
    internal long[] Corrected { get; } = new long[corpus.Directions.Length];

    /// <summary>The conversions of each direction to a text that is not the token's own: the wrong language.</summary>
    internal long[] Wrong { get; } = new long[corpus.Directions.Length];

    /// <summary>The short words of each direction the retroactive pair converted to their own text.</summary>
    internal long[] PairCorrected { get; } = new long[corpus.Directions.Length];

    /// <summary>The short words of each direction the retroactive pair converted to another text.</summary>
    internal long[] PairWrong { get; } = new long[corpus.Directions.Length];

    /// <summary>The listed short words converted in the clean text of each language (ADR-0049): false positives of <c>short.verified</c>, among <see cref="FalsePositives"/>.</summary>
    internal long[] ShortFalsePositives { get; } = new long[corpus.Languages.Length];

    /// <summary>The listed short words of each direction converted to their own text (ADR-0049).</summary>
    internal long[] ShortCorrected { get; } = new long[corpus.Directions.Length];

    /// <summary>The listed short words of each direction converted to another text, among <see cref="Wrong"/> (ADR-0049).</summary>
    internal long[] ShortWrong { get; } = new long[corpus.Directions.Length];

    /// <summary>Recall over the correctable tokens of a direction, from 0 to 1; 1 where it has none.</summary>
    internal double Recall(int direction) => Corpus.Correctable[direction] == 0 ? 1 : (double)Corrected[direction] / Corpus.Correctable[direction];

    /// <summary>The lowest recall of the directions.</summary>
    internal double MinimumRecall => Enumerable.Range(0, Corpus.Directions.Length).Select(Recall).DefaultIfEmpty(1).Min();
}

/// <summary>
/// Sees each scored decision of a replay before it is made, with the context it is made in (ticket 052): the search reads
/// what every threshold set would decide of it.
/// </summary>
internal interface IReplayProbe
{
    /// <summary>A token that reached the scores.</summary>
    /// <param name="run">Its run.</param>
    /// <param name="decision">The recorded decision.</param>
    /// <param name="caps">Whether it was decided with the set of tokens in ALL CAPS.</param>
    /// <param name="history">The context history it is decided in.</param>
    void Scored(RecordedRun run, in RecordedDecision decision, bool caps, IReadOnlyList<string> history);

    /// <summary>
    /// A short word the retroactive pair judged after a conversion of the replay (ADR-0057): the nearest first, each other one only
    /// after the one before it converted.
    /// </summary>
    /// <param name="run">Its run.</param>
    /// <param name="decision">The recorded decision of the token it was judged after.</param>
    /// <param name="word">Its index among the decision's <see cref="RecordedDecision.Pairs"/>.</param>
    /// <param name="history">The context history it is judged in.</param>
    void Pair(RecordedRun run, in RecordedDecision decision, int word, IReadOnlyList<string> history);
}

/// <summary>
/// Decides a recorded corpus again under other weights and thresholds (ticket 052), as the engine would: each run from
/// session start, its context history rebuilt as the engine builds it (a veto labels it with the language typed in, a telling word with its own (ADR-0079), a
/// conversion that names its language with that language; the last <see cref="ContextHistories.Capacity"/> labels), each
/// scored token decided by <see cref="ScoredToken.Choose"/>, and the retroactive pair's short words judged after each conversion to the
/// language they were recorded for, the nearest first, up to the first that does not convert (ADR-0057). Exact for the scores, thresholds and tie-break: the engine runs the same code.
/// </summary>
internal static class Replay
{
    /// <summary>Replays a corpus.</summary>
    /// <param name="corpus">The corpus.</param>
    /// <param name="parameters">The weights and sets.</param>
    /// <param name="probe">Sees each scored decision and pair; none by default.</param>
    /// <returns>What it counted.</returns>
    internal static ReplayMetrics Run(RecordedCorpus corpus, ReplayParams parameters, IReplayProbe? probe = null)
    {
        var metrics = new ReplayMetrics(corpus);
        foreach (RecordedRun run in corpus.Runs)
        {
            Run(run, parameters, metrics, probe, mismatches: null);
        }

        return metrics;
    }

    /// <summary>
    /// The decisions a replay under the thresholds the corpus was recorded with makes otherwise than the engine made them:
    /// none, unless the replay and the engine differ.
    /// </summary>
    /// <param name="corpus">The corpus.</param>
    /// <param name="recordedWith">The thresholds it was recorded with.</param>
    /// <returns>The number of decisions that differ.</returns>
    internal static long Mismatches(RecordedCorpus corpus, Thresholds recordedWith)
    {
        var parameters = new ReplayParams(recordedWith.Weights, recordedWith.NormalVerified, recordedWith.NormalUnverified, recordedWith.Pair, recordedWith.ShortVerified);
        var metrics = new ReplayMetrics(corpus);
        long[] mismatches = [0];
        foreach (RecordedRun run in corpus.Runs)
        {
            Run(run, parameters, metrics, probe: null, mismatches);
        }

        return mismatches[0];
    }

    private static void Run(RecordedRun run, ReplayParams parameters, ReplayMetrics metrics, IReplayProbe? probe, long[]? mismatches)
    {
        List<string> history = new(ContextHistories.Capacity);

        // Which of the labels are those of telling words typed since the user's last switch (ADR-0079).
        List<bool> telling = new(ContextHistories.Capacity);
        foreach (ref readonly RecordedDecision decision in run.Decisions.AsSpan())
        {
            if (decision.AfterSwitch)
            {
                telling = [.. telling.Select(_ => false)];
            }

            // A veto the scores had no part in; one that kept a word from its preferred twin or a listed short word (ADR-0063), or a blocked word (ADR-0066), is decided again below.
            if (decision.VetoLanguage is { } vetoLanguage && decision.Scored is not { Vetoed: not null })
            {
                Label(history, telling, vetoLanguage);
                continue;
            }

            if (decision.Scored is not { } recorded)
            {
                if (decision.ToldLanguage is not null)
                {
                    DecideTellingWord(run, decision, parameters, metrics, probe, mismatches, history, telling);
                }

                continue;
            }

            ScoredToken scored = recorded.Set == ThresholdSetId.TwinWord ? recorded with { HasTellingWord = telling.Contains(true) } : recorded;

            bool caps = scored.Set == ThresholdSetId.NormalUnverified;
            bool listed = scored.Set == ThresholdSetId.ShortVerified;
            probe?.Scored(run, decision with { Scored = scored }, caps, history);
            bool blocked = scored.Set == ThresholdSetId.BlockedWord;
            ScoreChoice choice = (listed || blocked) && parameters.Short is null
                ? new ScoreChoice.NoAction(blocked ? scored.Vetoed!.Value : NoActionReason.InsufficientEvidence)
                : scored.Choose(parameters.Weights, blocked ? Thresholds.BlockedOf(parameters.Short!.Value, parameters.Main) : listed ? parameters.Short!.Value : caps ? parameters.Caps : parameters.Main, history, decision.LastManualLayouts);
            int pairWords = 0;
            if (choice is ScoreChoice.Convert convert)
            {
                bool own = ((decision.OwnTexts >> convert.Text) & 1) != 0;
                Count(metrics, run, decision, own);
                if (listed)
                {
                    CountShort(metrics, run, own);
                }

                (convert, pairWords) = WithWordsBefore(convert, run, decision, parameters, metrics, probe, history);
                choice = convert;
                if (convert.TargetLanguage is { } target)
                {
                    LabelConversion(history, telling, target, decision, pairWords);
                }
            }

            else if (choice is ScoreChoice.NoAction { Reason: NoActionReason.Veto })
            {
                Label(history, telling, scored.CurrentLanguage);
            }
            else if (choice is ScoreChoice.NoAction { Reason: NoActionReason.OtherLanguageWord } && decision.ToldLanguage is not null)
            {
                DecideTellingWord(run, decision, parameters, metrics, probe, mismatches, history, telling);
                continue;
            }

            if (mismatches is not null && !Matches(decision.Recorded, choice, pairWords))
            {
                mismatches[0]++;
            }
        }
    }

    /// <summary>The words before a conversion that go with it, the nearest first, up to the first that does not convert (ADR-0057, ADR-0080).</summary>
    /// <returns>The conversion, narrowed where a word tells its language, and how many words it takes.</returns>
    private static (ScoreChoice.Convert Convert, int Words) WithWordsBefore(
        ScoreChoice.Convert convert, RecordedRun run, in RecordedDecision decision, ReplayParams parameters, ReplayMetrics metrics, IReplayProbe? probe, List<string> history)
    {
        int words = 0;
        while (parameters.Pair is { } pairSet && words < decision.Pairs.Count
            && decision.Pairs[words] is var pair && pair.TargetLanguage == convert.TargetLanguage
            && !(pair.IsBlocked && parameters.Short is null))
        {
            probe?.Pair(run, decision, words, history);
            if (!pair.Passes(parameters.Weights, pair.IsTwin ? pair.TwinSetOf(parameters.Main) : pair.IsBlocked ? Thresholds.BlockedOf(parameters.Short!.Value, pairSet) : pairSet, history))
            {
                break;
            }

            convert = pair.Narrow(convert);
            CountPair(metrics, run, ((decision.OwnPairs >> words) & 1) != 0);
            words++;
        }

        return (convert, words);
    }

    /// <summary>A telling word that stays (ADR-0079): it takes the words before it along as a conversion does (ADR-0080), itself no conversion that counts, and labels the history.</summary>
    private static void DecideTellingWord(
        RecordedRun run, in RecordedDecision decision, ReplayParams parameters, ReplayMetrics metrics, IReplayProbe? probe, long[]? mismatches, List<string> history, List<bool> telling)
    {
        ScoreChoice choice = new ScoreChoice.NoAction(NoActionReason.OtherLanguageWord);
        int words = 0;
        if (decision.Told is { } told && WithWordsBefore(told, run, decision, parameters, metrics, probe, history) is { Words: > 0 } taken)
        {
            (choice, words) = taken;
        }

        LabelConversion(history, telling, decision.ToldLanguage!, decision, words, ofTellingWord: true);
        if (mismatches is not null && !Matches(decision.Recorded, choice, words))
        {
            mismatches[0]++;
        }
    }

    private static void Count(ReplayMetrics metrics, RecordedRun run, in RecordedDecision decision, bool ownText)
    {
        if (run.Clean)
        {
            metrics.FalsePositives[run.Group]++;
        }
        else if (!ownText)
        {
            metrics.Wrong[run.Group]++;
        }
        else if (decision.Correctable)
        {
            metrics.Corrected[run.Group]++;
        }
    }

    private static void CountShort(ReplayMetrics metrics, RecordedRun run, bool ownText)
    {
        if (run.Clean)
        {
            metrics.ShortFalsePositives[run.Group]++;
        }
        else if (ownText)
        {
            metrics.ShortCorrected[run.Group]++;
        }
        else
        {
            metrics.ShortWrong[run.Group]++;
        }
    }

    private static void CountPair(ReplayMetrics metrics, RecordedRun run, bool ownText)
    {
        if (run.Clean)
        {
            metrics.PairFalsePositives[run.Group]++;
        }
        else if (ownText)
        {
            metrics.PairCorrected[run.Group]++;
        }
        else
        {
            metrics.PairWrong[run.Group]++;
        }
    }

    private static bool Matches(RecordedChoice recorded, ScoreChoice choice, int pairWords) => choice switch
    {
        ScoreChoice.Convert convert => recorded.Converted
            && recorded.TargetLanguage == convert.TargetLanguage
            && recorded.TargetLayout == (convert.Layouts is [var only] ? only.Layout : null)
            && recorded.PairWords == pairWords,
        ScoreChoice.NoAction noAction => !recorded.Converted && recorded.Reason == noAction.Reason,
        _ => false,
    };

    /// <summary>Records a conversion's label, in place of those of the words it takes (ADR-0080).</summary>
    private static void LabelConversion(List<string> history, List<bool> telling, string language, in RecordedDecision decision, int words, bool ofTellingWord = false)
    {
        int replaced = words == 0 ? 0 : Math.Min(decision.Pairs[words - 1].OwnLabels, history.Count);
        history.RemoveRange(history.Count - replaced, replaced);
        telling.RemoveRange(telling.Count - replaced, replaced);
        Label(history, telling, language, ofTellingWord);
    }

    /// <summary>Records a label as the engine's context history does: the newest of at most <see cref="ContextHistories.Capacity"/>.</summary>
    private static void Label(List<string> history, List<bool> telling, string language, bool ofTellingWord = false)
    {
        if (history.Count == ContextHistories.Capacity)
        {
            history.RemoveAt(0);
            telling.RemoveAt(0);
        }

        history.Add(language);
        telling.Add(ofTellingWord);
    }
}
