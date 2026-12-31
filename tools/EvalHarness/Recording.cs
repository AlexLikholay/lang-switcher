using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>What the engine decided of a decision it made while a corpus was recorded: compared with its replay (ticket 052).</summary>
/// <param name="Converted">Whether it converted.</param>
/// <param name="Reason">Its reason where it did not.</param>
/// <param name="TargetLanguage">The language converted to, where the decision names one.</param>
/// <param name="TargetLayout">The layout switched to, where the decision switches.</param>
/// <param name="PairWords">How many short words the retroactive pair converted with it.</param>
internal readonly record struct RecordedChoice(bool Converted, NoActionReason? Reason, string? TargetLanguage, LayoutId? TargetLayout, int PairWords);

/// <summary>
/// One decision of a recorded run, in order (ticket 052), content-free: what the context history records whatever the
/// thresholds (a veto's label), or the token as the scores saw it and the retroactive pair's short words as its thresholds saw them, with
/// what the replay needs to score it.
/// </summary>
/// <param name="VetoLanguage">The language a veto labels the context history with; none for any other decision.</param>
/// <param name="Scored">The token as the scores saw it; none where a rule before them decided.</param>
/// <param name="Pairs">The short words the retroactive pair judged, the nearest first, as its thresholds saw them (ADR-0057); empty where it judged none.</param>
/// <param name="Correctable">Whether the token is a correctable token (broken runs only).</param>
/// <param name="OwnTexts">
/// Which of the scored token's texts are its own text, bit <c>i</c> for text <c>i</c> (broken runs only): a conversion to
/// one corrects it, whatever its layout (a text another layout types alike is the same text, ticket 050).
/// </param>
/// <param name="OwnPairs">Which of <paramref name="Pairs"/> have the short word's own text, bit <c>i</c> for word <c>i</c> (broken runs only).</param>
/// <param name="LastManualLayouts">The last manual layout of each script the decision read.</param>
/// <param name="Recorded">What the engine decided.</param>
/// <param name="ToldLanguage">The language a telling word labels the context history with, where the token stays as one (ADR-0079); none for any other token.</param>
/// <param name="Told">That language as a conversion to it (ADR-0080), which takes the words before the token along; none where no layout of it types the token alike.</param>
/// <param name="AfterSwitch">Whether the user switched the layout between the decision before and this one, so that no telling word before it counts.</param>
internal readonly record struct RecordedDecision(
    string? VetoLanguage,
    ScoredToken? Scored,
    IReadOnlyList<ScoredPair> Pairs,
    bool Correctable,
    ulong OwnTexts,
    uint OwnPairs,
    IReadOnlyDictionary<string, ManualLayout> LastManualLayouts,
    RecordedChoice Recorded,
    string? ToldLanguage = null,
    ScoreChoice.Convert? Told = null,
    bool AfterSwitch = false);

/// <summary>A document typed in one mode, recorded (ticket 052).</summary>
/// <param name="Clean">Whether it is clean text, typed in its own layout.</param>
/// <param name="Group">
/// The index of its language among <see cref="RecordedCorpus.Languages"/> (clean), or of its direction among
/// <see cref="RecordedCorpus.Directions"/> (broken).
/// </param>
/// <param name="Decisions">The engine's decisions, in order.</param>
internal sealed record RecordedRun(bool Clean, int Group, RecordedDecision[] Decisions);

/// <summary>
/// A corpus recorded once through the real engine (ticket 052): every decision of every run, with the scores' terms where
/// a token reached them, and the counts the rates are taken over. What the scores, thresholds and tie-break decide of each
/// token depends only on the weights, the threshold sets and the context history, which <see cref="Replay"/> rebuilds,
/// so the corpus is decided again under any thresholds without the engine.
/// </summary>
/// <param name="Languages">The languages of the clean text, in ordinal order.</param>
/// <param name="Directions">The directions of the broken text (source, target), as <see cref="Evaluation.Run"/> orders them.</param>
/// <param name="CleanWords">The clean words of each language.</param>
/// <param name="BrokenWords">The words of each direction.</param>
/// <param name="Correctable">The correctable tokens of each direction.</param>
/// <param name="Runs">The runs.</param>
internal sealed record RecordedCorpus(
    string[] Languages, (string From, string To)[] Directions, long[] CleanWords, long[] BrokenWords, long[] Correctable, IReadOnlyList<RecordedRun> Runs)
{
    /// <summary>The decisions that reached the scores.</summary>
    internal long ScoredDecisions => Runs.Sum(run => run.Decisions.LongCount(decision => decision.Scored is not null));
}

/// <summary>
/// Records corpora through the real engine (ticket 052): the documents are typed as <see cref="Evaluation.Run"/> types
/// them, in a readable field of the normal profile with the retroactive pair correction on (the <c>pair</c> set's run), and
/// an observer keeps every decision with the scores' terms. The thresholds it records with change no term; they decide
/// which conversions the retroactive pair is judged after.
/// </summary>
internal static class Recording
{
    /// <summary>The weights and thresholds of a recording: every weight 1, every threshold the smallest positive number, so that the pair is judged after every conversion a text could make.</summary>
    internal static Thresholds Thresholds { get; } = Lowest();

    /// <summary>Records documents.</summary>
    /// <param name="documents">The corpus documents: clean and broken runs.</param>
    /// <param name="cleanOnly">More documents typed in clean mode only: the authored sets, pooled with the clean text.</param>
    /// <param name="installed">The installed layouts; each language of the documents has one.</param>
    /// <param name="lexicons">The packs.</param>
    /// <param name="thresholds">The thresholds to record with; <see cref="Thresholds"/> by default.</param>
    /// <returns>The recorded corpus.</returns>
    internal static RecordedCorpus Record(
        IReadOnlyList<CorpusDocument> documents,
        IReadOnlyList<CorpusDocument> cleanOnly,
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider lexicons,
        Thresholds? thresholds = null)
    {
        var setup = new EvalSetup(installed, lexicons, thresholds ?? Thresholds, EvalSet.Pair);
        string[] languages = [.. documents.Concat(cleanOnly).Select(document => document.Language).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        (string From, string To)[] directions =
            [.. languages.SelectMany(to => installed.Where(layout => layout.Language != to && documents.Any(document => document.Language == to)).Select(layout => (layout.Language, to)))];
        long[] cleanWords = new long[languages.Length];
        long[] brokenWords = new long[directions.Length];
        long[] correctable = new long[directions.Length];
        List<RecordedRun> runs = [];
        var timing = new EvalTiming();
        foreach ((CorpusDocument document, bool brokenToo) in documents.Select(document => (document, true)).Concat(cleanOnly.Select(document => (document, false))))
        {
            LayoutInfo own = installed.FirstOrDefault(layout => layout.Language == document.Language)
                ?? throw new InvalidOperationException($"No installed layout is of the corpus language {document.Language}.");
            List<TypedToken> cleanTokens = [.. Corpus.Tokens(document.Text).Select(token => Evaluation.TypedIn(token, own, installed)).OfType<TypedToken>()];
            if (cleanTokens.Count == 0)
            {
                continue;
            }

            int language = Array.IndexOf(languages, document.Language);
            cleanWords[language] += cleanTokens.Count;
            runs.Add(Run(cleanTokens, own, own, clean: true, language, setup, timing, correctable: null));

            List<TypedToken> tokens = [.. cleanTokens.Where(token => token.Layout == own)];
            if (!brokenToo || tokens.Count == 0)
            {
                continue;
            }

            foreach (LayoutInfo current in installed.Where(layout => layout != own))
            {
                int direction = Array.IndexOf(directions, (current.Language, own.Language));
                bool[] correctableTokens = [.. tokens.Select(token => CorrectableClassifier.Classify(token.Keys, current, own, installed, lexicons).Result == Correctability.Correctable)];
                brokenWords[direction] += tokens.Count;
                correctable[direction] += correctableTokens.Count(flag => flag);
                runs.Add(Run(tokens, current, own, clean: false, direction, setup, timing, correctableTokens));
            }
        }

        return new RecordedCorpus(languages, directions, cleanWords, brokenWords, correctable, runs);
    }

    /// <summary>
    /// Types the tokens as <see cref="Evaluation.Run"/> does and keeps the engine's decisions. A decision is made at each
    /// boundary the gate held: after each token of 3 printable keys or more.
    /// </summary>
    private static RecordedRun Run(
        List<TypedToken> tokens, LayoutInfo current, LayoutInfo own, bool clean, int group, EvalSetup setup, EvalTiming timing, bool[]? correctable)
    {
        var observer = new Observer();
        _ = Evaluation.Play(tokens, current, clean, setup, timing, observer);
        int[] decided = [.. Enumerable.Range(0, tokens.Count).Where(i => tokens[i].Keys.Length >= Evaluation.HeldKeys)];
        if (decided.Length != observer.Decisions.Count)
        {
            throw new InvalidOperationException($"The engine made {observer.Decisions.Count} decisions on {decided.Length} tokens of {Evaluation.HeldKeys} keys or more.");
        }

        var policy = new DecisionPolicy(
            setup.Lexicons, Evaluation.NoUserData.Instance, new HashSet<string>(setup.Installed.Select(layout => layout.Language), StringComparer.Ordinal), setup.Thresholds);
        RecordedDecision[] decisions = new RecordedDecision[decided.Length];
        for (int i = 0; i < decided.Length; i++)
        {
            // A veto labels the history with the language of the layout the token was typed in: its own in clean text (that
            // of the user's switch for a token typed after one), the current layout's in broken text.
            RecordedDecision decision = observer.Decisions[i];
            int token = decided[i];
            LayoutInfo typedIn = clean ? tokens[token].Layout : current;
            int before = i == 0 ? 0 : decided[i - 1];
            bool mayTell = decision.Scored is not null || decision.Recorded.Reason == NoActionReason.OtherLanguageWord || decision.Pairs.Count > 0;
            decisions[i] = decision with
            {
                VetoLanguage = decision.Recorded.Reason == NoActionReason.Veto ? typedIn.Language : null,
                ToldLanguage = mayTell ? policy.LanguageToldBy(tokens[token].Keys, typedIn, setup.Installed) : null,
                Told = mayTell ? policy.ToldBy(tokens[token].Keys, typedIn, setup.Installed, [], decision.LastManualLayouts) : null,
                AfterSwitch = clean && Enumerable.Range(before + 1, token - before).Any(k => tokens[k].Layout != tokens[k - 1].Layout),
                Correctable = correctable?[token] ?? false,
                OwnTexts = !clean && decision.Scored is { } scored ? OwnTextsOf(scored, tokens[token], setup.Installed) : 0,
                OwnPairs = clean ? 0 : OwnPairsOf(decision.Pairs, tokens, token, setup.Installed),
            };
        }

        return new RecordedRun(clean, group, decisions);
    }

    /// <summary>Which texts of a scored token are its own text: those of a layout whose rendering of its keys is its text.</summary>
    private static ulong OwnTextsOf(ScoredToken scored, TypedToken token, IReadOnlyList<LayoutInfo> installed)
    {
        if (scored.Texts.Length > 64)
        {
            throw new InvalidOperationException("A token with more than 64 texts.");
        }

        ulong own = 0;
        for (int i = 0; i < scored.Texts.Length; i++)
        {
            if (TypesItsText(token, [.. scored.Texts[i].Select(layout => layout.Layout)], installed))
            {
                own |= 1UL << i;
            }
        }

        return own;
    }

    /// <summary>Which of the words judged before a token have their own text: each says how far before it it is.</summary>
    private static uint OwnPairsOf(IReadOnlyList<ScoredPair> pairs, List<TypedToken> tokens, int token, IReadOnlyList<LayoutInfo> installed)
    {
        uint own = 0;
        for (int i = 0; i < pairs.Count; i++)
        {
            if (TypesItsText(tokens[token - pairs[i].Distance], pairs[i].PairLayouts, installed))
            {
                own |= 1U << i;
            }
        }

        return own;
    }

    /// <summary>Whether one of the layouts given types a token's keys as its text.</summary>
    private static bool TypesItsText(TypedToken token, LayoutId[] layouts, IReadOnlyList<LayoutInfo> installed) =>
        installed.Any(layout => Array.IndexOf(layouts, layout.Id) >= 0 && Evaluation.AsTyped(token.Keys, layout.Map) == token.Text);

    private static Thresholds Lowest()
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        return new Thresholds(new ScoringWeights(1, 1, 1, 1, 1), lowest, lowest, lowest, lowest, lowest, new TypoThresholdSets(lowest, lowest, lowest), new TypoThresholdSets(lowest, lowest, lowest));
    }

    /// <summary>Keeps each decision, content-free.</summary>
    private sealed class Observer : IDecisionObserver
    {
        private static readonly IReadOnlyDictionary<string, ManualLayout> _none = new Dictionary<string, ManualLayout>(StringComparer.Ordinal);

        internal List<RecordedDecision> Decisions { get; } = [];

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
        {
            RecordedChoice recorded = decision switch
            {
                Decision.Convert convert => new RecordedChoice(true, null, convert.TargetLanguage, convert.Plan.TargetLayout, convert.Pair?.Words ?? 0),
                Decision.NoAction noAction => new RecordedChoice(false, noAction.Reason, null, null, 0),
                Decision.Hint hint => new RecordedChoice(false, hint.Reason, null, null, 0),
                _ => throw new InvalidOperationException("An unknown decision."),
            };

            // The engine keeps its last manual layouts in a dictionary it changes: a copy, where there is one.
            IReadOnlyDictionary<string, ManualLayout> manual = lastManualLayouts.Count == 0 ? _none : new Dictionary<string, ManualLayout>(lastManualLayouts, StringComparer.Ordinal);
            // The calibration of the layout sets replays the tokens with text candidates; one scored for its typo candidates alone
            // (ticket 082) is decided as recorded until ticket 084 calibrates the typo sets.
            ScoredToken? layoutScored = scored is { Texts.Length: > 0 } ? scored : null;
            Decisions.Add(new RecordedDecision(VetoLanguage: null, layoutScored, pairs, Correctable: false, OwnTexts: 0, OwnPairs: 0, manual, recorded));
        }
    }
}
