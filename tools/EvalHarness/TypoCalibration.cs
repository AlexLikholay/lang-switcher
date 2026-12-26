using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>Which pass of the typo recording a token was typed in (ticket 084): clean text, typo mode or combined mode.</summary>
internal enum TypoRunKind
{
    /// <summary>Clean text, in its own layout: every correction is a false positive but a corpus typo fix (ADR-0041).</summary>
    Clean,

    /// <summary>A document with its synthetic typos, in its own layout (ticket 080).</summary>
    Typo,

    /// <summary>A document with its synthetic typos, its own layout's keys in another layout (ticket 080).</summary>
    Combined,
}

/// <summary>What a correction to a typo text would be (ticket 084).</summary>
internal enum TypoTextOutcome : byte
{
    /// <summary>A change of clean text: a false positive.</summary>
    FalsePositive,

    /// <summary>A change of clean text from a listed misspelling into its word (ADR-0041): no false positive.</summary>
    CorpusFix,

    /// <summary>A typo token corrected into its original.</summary>
    Correct,

    /// <summary>A typo token changed into another text: a wrong fix.</summary>
    Wrong,
}

/// <summary>
/// A token the typo stage scored while a corpus was recorded (ticket 084): its run, the scored token with its typo texts,
/// the context history it was decided in, what a correction to each text would be, and whether it is a correctable typo
/// token. Numbers and labels only: no text of the corpus.
/// </summary>
/// <param name="Kind">Its run.</param>
/// <param name="Group">Its language's index (clean, typo) or its direction's (combined) in <see cref="RecordedTypoCorpus"/>.</param>
/// <param name="Scored">The token as the scores saw it, its typo texts in <see cref="ScoredToken.Typos"/>.</param>
/// <param name="History">The languages of the context history's labels it was decided in, oldest first.</param>
/// <param name="Texts">What a correction to each typo text would be.</param>
/// <param name="Correctable">Whether it is a correctable typo token (typo and combined runs).</param>
/// <param name="Hinted">Whether the engine showed a hint of it while it was recorded (the replay's check).</param>
internal sealed record RecordedTypo(
    TypoRunKind Kind, int Group, ScoredToken Scored, string[] History, TypoTextOutcome[] Texts, bool Correctable, bool Hinted = false)
{
    /// <summary>Whether it is of the authored sets' clean text (decision of the user of 2026-12-15: capped apart, as the gate checks them).</summary>
    internal bool Authored { get; init; }
}

/// <summary>
/// A corpus recorded for the typo calibration (ticket 084): the tokens the typo stage scored, and the counts the rates are
/// taken over. A layout conversion of a typo token into a text that is not its original is a wrong fix whatever the typo
/// sets (<see cref="TypoBaseWrong"/>, <see cref="CombinedBaseWrong"/>).
/// </summary>
/// <param name="Languages">The languages, in ordinal order.</param>
/// <param name="Directions">The combined directions (the current layout's language, the document's).</param>
/// <param name="CleanWords">The clean words of each language's corpus.</param>
/// <param name="AuthoredWords">The clean words of each language's authored sets, whose corrections are capped apart.</param>
/// <param name="TypoTokens">The typo tokens of each language's typo mode.</param>
/// <param name="TypoCorrectable">The correctable ones.</param>
/// <param name="TypoBaseWrong">The ones a layout conversion changed into another text.</param>
/// <param name="CombinedTokens">The typo tokens of each combined direction.</param>
/// <param name="CombinedCorrectable">The correctable ones.</param>
/// <param name="CombinedBaseWrong">The ones a layout conversion changed into another text.</param>
/// <param name="Tokens">The tokens the typo stage scored.</param>
internal sealed record RecordedTypoCorpus(
    string[] Languages,
    (string From, string To)[] Directions,
    long[] CleanWords,
    long[] AuthoredWords,
    long[] TypoTokens,
    long[] TypoCorrectable,
    long[] TypoBaseWrong,
    long[] CombinedTokens,
    long[] CombinedCorrectable,
    long[] CombinedBaseWrong,
    IReadOnlyList<RecordedTypo> Tokens);

/// <summary>What a typo replay counted (ticket 084), by language or direction, as <c>eval run</c>'s report counts it.</summary>
internal sealed class TypoReplayMetrics(RecordedTypoCorpus corpus)
{
    /// <summary>The corpus counted.</summary>
    internal RecordedTypoCorpus Corpus { get; } = corpus;

    /// <summary>Typo corrections of clean text: false positives of <c>typo.auto</c>.</summary>
    internal long[] CleanTypo { get; } = new long[corpus.Languages.Length];

    /// <summary>Combined corrections of clean text: false positives of <c>combined.auto</c>.</summary>
    internal long[] CleanCombined { get; } = new long[corpus.Languages.Length];

    /// <summary>Typo corrections of the authored sets' clean text: false positives of <c>typo.auto</c>.</summary>
    internal long[] AuthoredTypo { get; } = new long[corpus.Languages.Length];

    /// <summary>Combined corrections of the authored sets' clean text: false positives of <c>combined.auto</c>.</summary>
    internal long[] AuthoredCombined { get; } = new long[corpus.Languages.Length];

    /// <summary>Typo hints of clean text, a listed misspelling's left out.</summary>
    internal long[] CleanHints { get; } = new long[corpus.Languages.Length];

    /// <summary>Corpus typo fixes (ADR-0041).</summary>
    internal long[] CorpusFixes { get; } = new long[corpus.Languages.Length];

    /// <summary>Correctable typo tokens of each language corrected into their original.</summary>
    internal long[] TypoCorrected { get; } = new long[corpus.Languages.Length];

    /// <summary>Typo tokens of each language changed into another text, layout conversions included.</summary>
    internal long[] TypoWrong { get; } = new long[corpus.Languages.Length];

    /// <summary>Correctable typo tokens of each combined direction corrected into their original.</summary>
    internal long[] CombinedCorrected { get; } = new long[corpus.Directions.Length];

    /// <summary>Typo tokens of each combined direction changed into another text, layout conversions included.</summary>
    internal long[] CombinedWrong { get; } = new long[corpus.Directions.Length];
}

/// <summary>
/// Records a corpus for the typo calibration (ticket 084): the documents are typed as <see cref="Evaluation.Run"/> types
/// them in clean, typo and combined mode (the authored sets in clean mode only), with the calibrated layout sets and the
/// typo mode <see cref="TypoMode.Hint"/>, so that no typo decision changes what the engine sees after it; an observer keeps
/// every token the typo stage scored. The typo sets it records with are the lowest, so that every typo text with a positive
/// Evidence and Margin is a hint, which the replay's check compares.
/// </summary>
internal static class TypoRecording
{
    /// <summary>The thresholds a typo recording is made with: the layout weights and sets given, every typo and combined set the lowest.</summary>
    internal static Thresholds ThresholdsFor(Thresholds layout)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        var sets = new TypoThresholdSets(lowest, lowest, lowest);
        return new Thresholds(layout.Weights, layout.NormalVerified, layout.NormalUnverified, layout.StrictVerified, layout.StrictUnverified, layout.Pair, sets, sets, layout.Provenance, layout.ShortVerified);
    }

    /// <summary>Records documents.</summary>
    /// <param name="documents">The corpus documents: clean, typo and combined runs.</param>
    /// <param name="cleanOnly">More documents typed in clean mode only: the authored sets, pooled with the clean text.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <param name="lexicons">The packs.</param>
    /// <param name="layout">The layout weights and sets (the calibrated ones); the edit weight is read too.</param>
    /// <param name="corpusTypos">The corpus typo list.</param>
    /// <returns>The recorded corpus.</returns>
    internal static RecordedTypoCorpus Record(
        IReadOnlyList<CorpusDocument> documents,
        IReadOnlyList<CorpusDocument> cleanOnly,
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider lexicons,
        Thresholds layout,
        CorpusTypoList corpusTypos)
    {
        var setup = new EvalSetup(installed, lexicons, ThresholdsFor(layout)) { CorpusTypos = corpusTypos };
        string[] languages = [.. documents.Concat(cleanOnly).Select(document => document.Language).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        (string From, string To)[] directions =
            [.. languages.SelectMany(to => installed.Where(layout => layout.Language != to && documents.Any(document => document.Language == to)).Select(layout => (layout.Language, to)))];

        // Each document is typed by engines of its own, so parts of the corpus are recorded at once and joined in their order.
        (CorpusDocument Document, bool TyposToo)[][] parts =
            [.. documents.Select(document => (document, true)).Concat(cleanOnly.Select(document => (document, false))).Chunk(PartDocuments)];
        var recorded = new RecordedTypoCorpus[parts.Length];
        Parallel.For(0, parts.Length, i => recorded[i] = RecordPart(parts[i], languages, directions, setup));
        long[] Sum(int length, Func<RecordedTypoCorpus, long[]> counts) => [.. Enumerable.Range(0, length).Select(i => recorded.Sum(part => counts(part)[i]))];
        return new RecordedTypoCorpus(
            languages,
            directions,
            Sum(languages.Length, part => part.CleanWords),
            Sum(languages.Length, part => part.AuthoredWords),
            Sum(languages.Length, part => part.TypoTokens),
            Sum(languages.Length, part => part.TypoCorrectable),
            Sum(languages.Length, part => part.TypoBaseWrong),
            Sum(directions.Length, part => part.CombinedTokens),
            Sum(directions.Length, part => part.CombinedCorrectable),
            Sum(directions.Length, part => part.CombinedBaseWrong),
            [.. recorded.SelectMany(part => part.Tokens)]);
    }

    /// <summary>The documents of a part recorded at once.</summary>
    private const int PartDocuments = 500;

    private static RecordedTypoCorpus RecordPart((CorpusDocument Document, bool TyposToo)[] documents, string[] languages, (string From, string To)[] directions, EvalSetup setup)
    {
        IReadOnlyList<LayoutInfo> installed = setup.Installed;
        ILexiconProvider lexicons = setup.Lexicons;
        CorpusTypoList corpusTypos = setup.CorpusTypos;
        long[] cleanWords = new long[languages.Length];
        long[] authoredWords = new long[languages.Length];
        long[] typoTokens = new long[languages.Length];
        long[] typoCorrectable = new long[languages.Length];
        long[] typoBaseWrong = new long[languages.Length];
        long[] combinedTokens = new long[directions.Length];
        long[] combinedCorrectable = new long[directions.Length];
        long[] combinedBaseWrong = new long[directions.Length];
        List<RecordedTypo> tokens = [];
        var generators = installed.ToDictionary(layout => layout, layout => new TypoGenerator(layout, installed, lexicons));
        var timing = new EvalTiming();
        foreach ((CorpusDocument document, bool typosToo) in documents)
        {
            LayoutInfo own = installed.FirstOrDefault(layout => layout.Language == document.Language)
                ?? throw new InvalidOperationException($"No installed layout is of the corpus language {document.Language}.");
            List<TypedToken> cleanTokens = [.. Corpus.Tokens(document.Text).Select(token => Evaluation.TypedIn(token, own, installed)).OfType<TypedToken>()];
            if (cleanTokens.Count == 0)
            {
                continue;
            }

            int language = Array.IndexOf(languages, document.Language);
            (typosToo ? cleanWords : authoredWords)[language] += cleanTokens.Count;
            Observed[] clean = Play(cleanTokens, own, clean: true, setup, timing, out _);
            for (int i = 0; i < cleanTokens.Count; i++)
            {
                if (clean[i] is { Scored: { } scored } observed)
                {
                    (string text, _, LayoutInfo typedIn) = cleanTokens[i];
                    // A combined text is never a corpus typo fix (ADR-0041); a text of the current language has one candidate.
                    TypoTextOutcome[] outcomes = [.. scored.Typos.Select(typo =>
                        !typo.Any(candidate => candidate.Combined) && corpusTypos.IsFix(typedIn.Language, text, WordOf(observed.Stage!, typo[0].Candidate))
                            ? TypoTextOutcome.CorpusFix
                            : TypoTextOutcome.FalsePositive)];
                    tokens.Add(new RecordedTypo(TypoRunKind.Clean, language, scored, observed.History, outcomes, Correctable: false, observed.Hinted) { Authored = !typosToo });
                }
            }

            IReadOnlyList<TypoToken> typos = typosToo ? generators[own].Generate(document.Text, [.. cleanTokens.Select(token => token.Text)]) : [];
            if (typos.Count == 0)
            {
                continue;
            }

            List<TypedToken> withTypos = Evaluation.WithTypos(cleanTokens, typos, own);
            foreach (LayoutInfo current in installed)
            {
                bool isOwn = current == own;
                int[] played = Evaluation.Played(withTypos, current, own);
                Observed[] observedTokens = Play([.. played.Select(i => withTypos[i])], current, clean: isOwn, setup, timing, out string[] surface);
                int group = isOwn ? language : Array.IndexOf(directions, (current.Language, document.Language));
                foreach (TypoToken token in typos)
                {
                    int at = Array.IndexOf(played, token.Index);
                    Keystroke[] keys = withTypos[token.Index].Keys;
                    bool sentenceStart = TypoClassifier.IsSentenceStart(Evaluation.PreviousPlayed(withTypos, played, token.Index));
                    TypoCorrectability result = TypoClassifier.Classify(keys, current, own, token.Original, sentenceStart, installed, lexicons);
                    if (result == TypoCorrectability.NotBroken)
                    {
                        continue;
                    }

                    bool correctable = result == TypoCorrectability.Correctable;
                    bool baseWrong = Evaluation.OutcomeOf(token.Original, Evaluation.AsTyped(keys, current.Map), surface[at]) == TypoOutcome.WrongFix;
                    (isOwn ? typoTokens : combinedTokens)[group]++;
                    (isOwn ? typoCorrectable : combinedCorrectable)[group] += correctable ? 1 : 0;
                    (isOwn ? typoBaseWrong : combinedBaseWrong)[group] += baseWrong ? 1 : 0;
                    if (observedTokens[at] is { Scored: { } scored } observed)
                    {
                        // Right is the original's text, whatever layout types it, as `eval run` counts it (ticket 117): a Russian word in a Ukrainian document.
                        TypoTextOutcome[] outcomes = [.. scored.Typos.Select(typo =>
                            typo.Any(candidate => TextOf(keys, installed.First(layout => layout.Id == candidate.Layout.Layout), WordOf(observed.Stage!, candidate.Candidate)) == token.Original)
                                ? TypoTextOutcome.Correct
                                : TypoTextOutcome.Wrong)];
                        tokens.Add(new RecordedTypo(isOwn ? TypoRunKind.Typo : TypoRunKind.Combined, group, scored, observed.History, outcomes, correctable, observed.Hinted));
                    }
                }
            }
        }

        return new RecordedTypoCorpus(languages, directions, cleanWords, authoredWords, typoTokens, typoCorrectable, typoBaseWrong, combinedTokens, combinedCorrectable, combinedBaseWrong, tokens);
    }

    /// <summary>
    /// The tokens a replay under the thresholds the corpus was recorded with decides otherwise than the engine: a hint where
    /// it showed none, or none where it showed one. None, unless the replay and the engine differ.
    /// </summary>
    internal static long Mismatches(RecordedTypoCorpus corpus, Thresholds recordedWith) =>
        corpus.Tokens.LongCount(token =>
            token.Scored.ChooseTypo(recordedWith.Weights, recordedWith.Typo, recordedWith.Combined, token.History) is TypoChoice.None == token.Hinted);

    /// <summary>The word of a stage's candidate by its index (<see cref="ScoredTypo.Candidate"/>).</summary>
    private static string WordOf(TypoStage stage, int candidate) =>
        candidate < stage.Candidates.Count ? stage.Candidates[candidate].Word : stage.Combined[candidate - stage.Candidates.Count].Candidate.Word;

    /// <summary>What a typo candidate of a layout types: the keys rendered there, its word in place of the core.</summary>
    private static string TextOf(Keystroke[] keys, LayoutInfo layout, string word)
    {
        Interpretation reading = Segmentation.Interpret(keys, layout.Map)!.Value;
        return Rendering.Render(keys.AsSpan(..reading.Leading), layout.Map) + word + Rendering.Render(keys.AsSpan(reading.Length - reading.Trailing), layout.Map);
    }

    /// <summary>Plays tokens and returns what the observer saw of each: the typo-scored ones, none for the others.</summary>
    private static Observed[] Play(List<TypedToken> tokens, LayoutInfo current, bool clean, EvalSetup setup, EvalTiming timing, out string[] surface)
    {
        var observer = new Observer();
        (surface, _, _) = Evaluation.Play(tokens, current, clean, setup, timing, observer, TypoMode.Hint);
        int[] decided = [.. Enumerable.Range(0, tokens.Count).Where(i => tokens[i].Keys.Length >= Evaluation.HeldKeys)];
        var observed = new Observed[tokens.Count];
        for (int i = 0; i < decided.Length; i++)
        {
            observed[decided[i]] = observer.Decisions[i];
        }

        return observed;
    }

    /// <summary>What the observer kept of a decision: the scored token where the typo stage scored it, with its stage, history and whether a hint was shown.</summary>
    private readonly record struct Observed(ScoredToken? Scored, TypoStage? Stage, string[] History, bool Hinted);

    private sealed class Observer : IDecisionObserver
    {
        internal List<Observed> Decisions { get; } = [];

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) =>
            Decisions.Add(scored is { Typos.Length: > 0 }
                ? new Observed(scored, typo, [.. contextHistory], decision is Decision.Hint)
                : default);
    }
}

/// <summary>
/// Decides the tokens of a typo recording under other weights and typo sets (ticket 084), as <see cref="ScoredToken.ChooseTypo"/>
/// decides them in <see cref="TypoMode.Auto"/>: a correction where the best text meets its auto set, a hint where it meets
/// its hint set. The context history is the recording's: a typo correction labels it (the current language, or a combined
/// correction's target), which the replay leaves out; <c>eval run</c> on the gate split measures the engine itself.
/// </summary>
internal static class TypoReplay
{
    /// <summary>Measures a recorded corpus.</summary>
    internal static TypoReplayMetrics Measure(RecordedTypoCorpus corpus, ScoringWeights weights, TypoThresholdSets typo, TypoThresholdSets combined)
    {
        var metrics = new TypoReplayMetrics(corpus);
        foreach (RecordedTypo token in corpus.Tokens)
        {
            (int best, double evidence, double margin) = token.Scored.AnalyseTypos(weights, token.History);
            bool isCombined = token.Scored.IsCombined(best);
            TypoThresholdSets sets = isCombined ? combined : typo;
            ThresholdSet auto = token.Scored.Set == ThresholdSetId.TypoAutoUnverified ? sets.AutoUnverified : sets.AutoVerified;
            bool corrected = evidence >= auto.Act && margin >= auto.Margin;
            bool hinted = !corrected && evidence >= sets.Hint.Act && margin >= sets.Hint.Margin;
            TypoTextOutcome outcome = token.Texts[best];
            int g = token.Group;
            switch (token.Kind)
            {
                case TypoRunKind.Clean:
                    (token.Authored ? isCombined ? metrics.AuthoredCombined : metrics.AuthoredTypo : isCombined ? metrics.CleanCombined : metrics.CleanTypo)[g] +=
                        corrected && outcome == TypoTextOutcome.FalsePositive ? 1 : 0;
                    metrics.CorpusFixes[g] += corrected && outcome == TypoTextOutcome.CorpusFix ? 1 : 0;
                    metrics.CleanHints[g] += hinted && outcome == TypoTextOutcome.FalsePositive ? 1 : 0;
                    break;
                case TypoRunKind.Typo:
                    metrics.TypoCorrected[g] += corrected && outcome == TypoTextOutcome.Correct && token.Correctable ? 1 : 0;
                    metrics.TypoWrong[g] += corrected && outcome == TypoTextOutcome.Wrong ? 1 : 0;
                    break;
                case TypoRunKind.Combined:
                    metrics.CombinedCorrected[g] += corrected && outcome == TypoTextOutcome.Correct && token.Correctable ? 1 : 0;
                    metrics.CombinedWrong[g] += corrected && outcome == TypoTextOutcome.Wrong ? 1 : 0;
                    break;
            }
        }

        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            metrics.TypoWrong[l] += corpus.TypoBaseWrong[l];
        }

        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            metrics.CombinedWrong[d] += corpus.CombinedBaseWrong[d];
        }

        return metrics;
    }
}

/// <summary>A set a typo search chose, and how it scored (ticket 084).</summary>
internal sealed record SearchResultOf(ThresholdSet Set, SearchScore Score);

/// <summary>
/// What the typo calibration found at one point of the weight grid (tickets 084, 117): the typo and combined sets, whether the combined auto
/// sets met no target and were set at the grid's bound, and the replay's metrics under them.
/// </summary>
internal sealed record TypoPoint(
    ScoringWeights Weights,
    SearchResultOf TypoUnverified,
    SearchResultOf TypoVerified,
    SearchResultOf TypoHint,
    SearchResultOf CombinedUnverified,
    SearchResultOf CombinedVerified,
    SearchResultOf CombinedHint,
    bool CombinedAtBounds,
    TypoReplayMetrics Metrics)
{
    /// <summary>The typo sets.</summary>
    internal TypoThresholdSets Typo => new(TypoHint.Set, TypoVerified.Set, TypoUnverified.Set);

    /// <summary>The combined sets.</summary>
    internal TypoThresholdSets Combined => new(CombinedHint.Set, CombinedVerified.Set, CombinedUnverified.Set);
}

/// <summary>What the typo calibration chose (ticket 084): every point, and the chosen one.</summary>
internal sealed record TypoCalibrationResult(IReadOnlyList<TypoPoint> Points, TypoPoint Chosen)
{
    /// <summary>The provenance of calibrated typo values.</summary>
    internal const string Provenance =
        $"calibrated by {CalibrationCommand.Version} (ticket 117, ADR-0074): the weights of the edit, the length and the capital and the typo and combined sets on the calibration split, with the corpus typo list; the history labels of typo corrections are not replayed; combined.next (ADR-0072) and weights.together (ADR-0075) and space.auto (ADR-0076) by hand";

    /// <summary>The layout thresholds given, with the chosen weights and typo and combined sets and the typo provenance.</summary>
    internal Thresholds With(Thresholds layout) =>
        new(
            layout.Weights with { Edit = Chosen.Weights.Edit, Length = Chosen.Weights.Length, Capital = Chosen.Weights.Capital },
            layout.NormalVerified,
            layout.NormalUnverified,
            layout.StrictVerified,
            layout.StrictUnverified,
            layout.Pair,
            Chosen.Typo,
            Chosen.Combined,
            layout.Provenance is { } provenance ? provenance with { Typo = Provenance } : null,
            layout.ShortVerified,
            spaceAuto: layout.SpaceAuto);
}

/// <summary>
/// Calibrates the weights of the edit term, the length and the capital, and the typo and combined sets on a typo recording (tickets 084, 117;
/// ADR-0035, ADR-0041, ADR-0074), the layout weights fixed. For each point of the weight grid, under a share of each target
/// (<see cref="CalibrationTargets"/>):
/// <list type="number">
/// <item><c>typo.auto.unverified</c>, every typo text deciding with it: typo corrections of clean text at most 1 per 30,000
/// words per language; wrong fixes at most 1 per 1,000 typo tokens per language and combined direction; the highest lowest
/// typo recall over the languages; combined texts correct nothing;</item>
/// <item><c>typo.auto.verified</c>, at most the unverified set, ALL CAPS deciding with that;</item>
/// <item><c>combined.auto.unverified</c> and <c>.verified</c> alike, each at least the typo set of its use, the typo sets
/// deciding the typo texts: combined corrections of clean text at most 1 per 100,000 words, the same wrong-fix targets, the
/// highest lowest combined recall over the directions; where no cell meets the targets, both at the grid's bound, so that
/// combined corrections stay hints (ADR-0035);</item>
/// <item><c>typo.hint</c> and <c>combined.hint</c>, each at most its verified auto set (the combined one at least
/// <c>typo.hint</c>), its margin at least 1: hints of clean text at most 1 per 1,000 words per language; the most correctable typo tokens hinted or
/// corrected.</item>
/// </list>
/// Where layout conversions alone fill a direction's share of the wrong fixes, the typo and combined sets may use the rest of the whole target (ADR-0074). Ties go to the higher <c>act</c>, then <c>margin</c>. The point whose <c>typo.auto.verified</c> scores best wins, then
/// <c>combined.auto.verified</c>'s, then the first. Deterministic.
/// </summary>
internal static class TypoCalibrator
{
    /// <summary>The weights of the edit term searched: positive, as the thresholds file requires.</summary>
    internal static IReadOnlyList<double> EditWeights { get; } = [0.5, 0.75, 1, 1.25, 1.5];

    /// <summary>The weights of a letter over 5 searched (ADR-0074).</summary>
    internal static IReadOnlyList<double> LengthWeights { get; } = [0, 0.5, 1, 1.25, 1.5];

    /// <summary>The weights of a Title-case core searched (ADR-0074).</summary>
    internal static IReadOnlyList<double> CapitalWeights { get; } = [0, 3, 5, 8];

    /// <summary>The least a hint set asks for (ADR-0074): any <c>act</c>, a margin of 1, a fix about twice as likely as the next.</summary>
    private static readonly ThresholdSet _closest = new(0, 1);

    /// <summary>Calibrates on the points given: the layout's weights with every edit, length and capital weight by default.</summary>
    internal static TypoCalibrationResult Calibrate(RecordedTypoCorpus corpus, ThresholdGrid grid, ScoringWeights layout, IReadOnlyList<ScoringWeights>? weights = null)
    {
        weights ??=
        [
            .. from edit in EditWeights
               from length in LengthWeights
               from capital in CapitalWeights
               select layout with { Edit = edit, Length = length, Capital = capital },
        ];
        var points = new TypoPoint[weights.Count];
        Parallel.For(0, weights.Count, i => points[i] = At(corpus, grid, weights[i]));
        TypoPoint chosen = points[0];
        foreach (TypoPoint point in points.Skip(1))
        {
            if (point.TypoVerified.Score.IsBetterThan(chosen.TypoVerified.Score)
                || (!chosen.TypoVerified.Score.IsBetterThan(point.TypoVerified.Score) && point.CombinedVerified.Score.IsBetterThan(chosen.CombinedVerified.Score)))
            {
                chosen = point;
            }
        }

        return new TypoCalibrationResult(points, chosen);
    }

    /// <summary>The sets at one point of the weight grid.</summary>
    internal static TypoPoint At(RecordedTypoCorpus corpus, ThresholdGrid grid, ScoringWeights weights)
    {
        Analysis[] tokens = [.. corpus.Tokens.Select(token => Analyse(token, weights, grid))];
        ThresholdSet bound = grid.SetOf(grid.ActCount - 1, grid.MarginCount - 1);

        // The typo sets, the combined texts correcting nothing (they are searched after, at least the typo sets).
        var family = new Family(corpus, grid, tokens, Combined: false);
        SearchResultOf typoUnverified = family.Auto(caps: null, other: null, floor: null, ceiling: null);
        SearchResultOf typoVerified = family.Auto(caps: typoUnverified.Set, other: null, floor: null, ceiling: typoUnverified.Set);
        var typo = new TypoThresholdSets(typoVerified.Set, typoVerified.Set, typoUnverified.Set);

        // The combined sets, the typo texts decided by the typo sets.
        var combinedFamily = new Family(corpus, grid, tokens, Combined: true);
        SearchResultOf combinedUnverified = combinedFamily.Auto(caps: null, other: typo, floor: typoUnverified.Set, ceiling: null);
        SearchResultOf combinedVerified = combinedFamily.Auto(caps: combinedUnverified.Set, other: typo, floor: typoVerified.Set, ceiling: combinedUnverified.Set);
        bool atBounds = !combinedUnverified.Score.Feasible || !combinedVerified.Score.Feasible;
        if (atBounds)
        {
            combinedUnverified = combinedFamily.At(bound, caps: null, other: typo);
            combinedVerified = combinedFamily.At(bound, caps: bound, other: typo);
        }

        // The hint sets.
        SearchResultOf typoHint = family.Hint(new TypoThresholdSets(bound, typoVerified.Set, typoUnverified.Set), floor: _closest);
        SearchResultOf combinedHint = combinedFamily.Hint(new TypoThresholdSets(bound, combinedVerified.Set, combinedUnverified.Set), floor: typoHint.Set);
        typo = new TypoThresholdSets(typoHint.Set, typoVerified.Set, typoUnverified.Set);
        var combined = new TypoThresholdSets(combinedHint.Set, combinedVerified.Set, combinedUnverified.Set);
        return new TypoPoint(
            weights, typoUnverified, typoVerified, typoHint, combinedUnverified, combinedVerified, combinedHint, atBounds, TypoReplay.Measure(corpus, weights, typo, combined));
    }

    private static Analysis Analyse(RecordedTypo token, ScoringWeights weights, ThresholdGrid grid)
    {
        (int best, double evidence, double margin) = token.Scored.AnalyseTypos(weights, token.History);
        return new Analysis(
            token,
            token.Scored.IsCombined(best),
            token.Scored.Set == ThresholdSetId.TypoAutoUnverified,
            token.Texts[best],
            evidence,
            margin,
            grid.ActIndex(evidence),
            grid.MarginIndex(margin));
    }

    /// <summary>A scored token as one point's weights decide it: its best text, of which family, its Evidence and Margin and their cells.</summary>
    private readonly record struct Analysis(
        RecordedTypo Token, bool Combined, bool Caps, TypoTextOutcome Outcome, double Evidence, double Margin, int ActIndex, int MarginIndex)
    {
        internal bool Meets(ThresholdSet set) => Evidence >= set.Act && Margin >= set.Margin;
    }

    /// <summary>
    /// The search of one family's sets: the typo texts' or the combined texts'. The metrics, by index: its false positives
    /// per language in the corpus, the wrong fixes per language (typo mode) and direction (combined mode), the correctable
    /// typo tokens corrected per language and direction, its false positives per language in the authored sets.
    /// </summary>
    private sealed record Family(RecordedTypoCorpus Corpus, ThresholdGrid Grid, Analysis[] Tokens, bool Combined)
    {
        private int L => Corpus.Languages.Length;

        private int D => Corpus.Directions.Length;

        private int Metrics => (4 * L) + (2 * D);

        /// <summary>An auto set: <paramref name="caps"/> decides ALL CAPS where given; <paramref name="other"/> the other family's texts, which correct nothing where none.</summary>
        internal SearchResultOf Auto(ThresholdSet? caps, TypoThresholdSets? other, ThresholdSet? floor, ThresholdSet? ceiling)
        {
            (GridCounts counts, long[] constant) = Count(caps, other, autoOnGrid: true);
            return Best(counts, constant, floor, ceiling, hints: null);
        }

        /// <summary>An auto set fixed at a cell, scored as the search scores it.</summary>
        internal SearchResultOf At(ThresholdSet set, ThresholdSet? caps, TypoThresholdSets? other)
        {
            (GridCounts counts, long[] constant) = Count(caps, other, autoOnGrid: true);
            (int act, int margin) = Grid.CellOf(set);
            return new SearchResultOf(set, ScoreAt(counts, constant, act, margin, hints: null));
        }

        /// <summary>The hint set: hints of clean text are the texts the hint set meets less those the auto sets correct.</summary>
        internal SearchResultOf Hint(TypoThresholdSets auto, ThresholdSet? floor)
        {
            (GridCounts counts, _) = Count(caps: null, other: null, autoOnGrid: false);
            long[] corrected = new long[L];
            foreach (Analysis token in Tokens)
            {
                if (token.Combined == Combined && token.Token.Kind == TypoRunKind.Clean && token.Outcome == TypoTextOutcome.FalsePositive
                    && token.Meets(token.Caps ? auto.AutoUnverified : auto.AutoVerified))
                {
                    corrected[token.Token.Group]++;
                }
            }

            return Best(counts, new long[Metrics], floor, auto.AutoVerified, corrected);
        }

        private (GridCounts Counts, long[] Constant) Count(ThresholdSet? caps, TypoThresholdSets? other, bool autoOnGrid)
        {
            var counts = new GridCounts(Grid, Metrics);
            long[] constant = new long[Metrics];
            if (autoOnGrid)
            {
                for (int l = 0; l < L; l++)
                {
                    constant[L + l] += Corpus.TypoBaseWrong[l];
                }

                for (int d = 0; d < D; d++)
                {
                    constant[(2 * L) + d] += Corpus.CombinedBaseWrong[d];
                }
            }

            foreach (Analysis token in Tokens)
            {
                if (MetricOf(token) is not int metric)
                {
                    continue;
                }

                if (token.Combined != Combined)
                {
                    // The other family's texts: what its sets decide, but its false positives are its own target's.
                    if (autoOnGrid && other is { } sets && metric >= L && metric < (3 * L) + (2 * D) && token.Meets(token.Caps ? sets.AutoUnverified : sets.AutoVerified))
                    {
                        constant[metric]++;
                    }
                }
                else if (autoOnGrid && token.Caps && caps is { } fixedCaps)
                {
                    constant[metric] += token.Meets(fixedCaps) ? 1 : 0;
                }
                else
                {
                    counts.Add(metric, token.ActIndex, token.MarginIndex);
                }
            }

            return (counts, constant);
        }

        /// <summary>The metric a correction to a token's best text counts in; none where it counts in none.</summary>
        private int? MetricOf(Analysis token) => token.Token.Kind switch
        {
            TypoRunKind.Clean when token.Outcome == TypoTextOutcome.FalsePositive => (token.Token.Authored ? (3 * L) + (2 * D) : 0) + token.Token.Group,
            TypoRunKind.Typo when token.Outcome == TypoTextOutcome.Wrong => L + token.Token.Group,
            TypoRunKind.Combined when token.Outcome == TypoTextOutcome.Wrong => (2 * L) + token.Token.Group,
            TypoRunKind.Typo when token.Outcome == TypoTextOutcome.Correct && token.Token.Correctable => (2 * L) + D + token.Token.Group,
            TypoRunKind.Combined when token.Outcome == TypoTextOutcome.Correct && token.Token.Correctable => (3 * L) + D + token.Token.Group,
            _ => null,
        };

        private SearchResultOf Best(GridCounts counts, long[] constant, ThresholdSet? floor, ThresholdSet? ceiling, long[]? hints)
        {
            (int lowAct, int lowMargin, int highAct, int highMargin) = Bounds(floor, ceiling);
            (ThresholdSet Set, SearchScore Score)? best = null;
            for (int i = lowAct; i <= highAct; i++)
            {
                for (int j = lowMargin; j <= highMargin; j++)
                {
                    SearchScore score = ScoreAt(counts, constant, i, j, hints);

                    // Ascending in act, then margin: a later cell that scores alike is the more conservative.
                    if (best is null || score.IsBetterThan(best.Value.Score) || !best.Value.Score.IsBetterThan(score))
                    {
                        best = (Grid.SetOf(i, j), score);
                    }
                }
            }

            return best is { } found ? new SearchResultOf(found.Set, found.Score) : throw new InvalidOperationException("The bounds leave no cell of the grid.");
        }

        /// <summary>
        /// How a cell scores: the worst count over its cap (false positives, or hints where <paramref name="hints"/> gives the
        /// auto sets' corrections to take away; wrong fixes), then the lowest recall of the family's groups.
        /// </summary>
        private SearchScore ScoreAt(GridCounts counts, long[] constant, int i, int j, long[]? hints)
        {
            long At(int metric) => counts.At(metric, i, j) + constant[metric];
            double excess = 0;
            for (int l = 0; l < L; l++)
            {
                int authored = (3 * L) + (2 * D) + l;
                if (hints is not null)
                {
                    // Hints of clean text, the authored sets' with the corpus's.
                    excess = Math.Max(excess, Over(At(l) + At(authored) - hints[l], CalibrationTargets.Hint * (Corpus.CleanWords[l] + Corpus.AuthoredWords[l])));
                    continue;
                }

                double rate = Combined ? CalibrationTargets.Combined : CalibrationTargets.Typo;
                excess = Math.Max(excess, Over(At(l), rate * Corpus.CleanWords[l]));
                excess = Math.Max(excess, Over(At(authored), rate * Corpus.AuthoredWords[l]));
                excess = Math.Max(excess, Over(At(L + l), CalibrationTargets.WrongFixWithConversions * Corpus.TypoTokens[l]));
                excess = Math.Max(excess, Over(At(L + l) - Corpus.TypoBaseWrong[l], CalibrationTargets.TypoWrongFix * Corpus.TypoTokens[l]));
            }

            if (hints is null)
            {
                for (int d = 0; d < D; d++)
                {
                    excess = Math.Max(excess, Over(At((2 * L) + d), WrongFixCap(d)));
                }
            }

            double minimumRecall = 1;
            long corrected = 0;
            int groups = Combined ? D : L;
            for (int g = 0; g < groups; g++)
            {
                long fixedTokens = At((Combined ? (3 * L) + D : (2 * L) + D) + g);
                long correctable = Combined ? Corpus.CombinedCorrectable[g] : Corpus.TypoCorrectable[g];
                corrected += fixedTokens;
                if (correctable > 0)
                {
                    minimumRecall = Math.Min(minimumRecall, (double)fixedTokens / correctable);
                }
            }

            return new SearchScore(excess, minimumRecall, corrected);
        }

        private (int LowAct, int LowMargin, int HighAct, int HighMargin) Bounds(ThresholdSet? floor, ThresholdSet? ceiling)
        {
            int lowAct = 0;
            int lowMargin = 0;
            if (floor is { } low)
            {
                while (lowAct < Grid.ActCount - 1 && Grid.Act(lowAct) < low.Act)
                {
                    lowAct++;
                }

                while (lowMargin < Grid.MarginCount - 1 && Grid.Margin(lowMargin) < low.Margin)
                {
                    lowMargin++;
                }
            }

            int highAct = Grid.ActCount - 1;
            int highMargin = Grid.MarginCount - 1;
            if (ceiling is { } high)
            {
                highAct = Math.Max(Grid.ActIndex(high.Act), lowAct);
                highMargin = Math.Max(Grid.MarginIndex(high.Margin), lowMargin);
            }

            return (lowAct, lowMargin, highAct, highMargin);
        }

        /// <summary>
        /// The wrong fixes a direction may have (ADR-0074): the share of the target; where layout conversions, which no typo set changes, fill that
        /// alone, the whole target, for the typo and combined sets together.
        /// </summary>
        private double WrongFixCap(int d)
        {
            double cap = CalibrationTargets.CombinedWrongFix * Corpus.CombinedTokens[d];
            long conversions = Corpus.CombinedBaseWrong[d];
            return conversions < cap ? cap : Math.Max(conversions, CalibrationTargets.WrongFix * Corpus.CombinedTokens[d]);
        }

        /// <summary>A count over its cap: 0 for none, +∞ for some where the cap is 0.</summary>
        private static double Over(long count, double cap) => count <= 0 ? 0 : count / cap;
    }
}
