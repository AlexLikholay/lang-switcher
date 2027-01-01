using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// A typo candidate as the scores see it (ARCHITECTURE §5.7 step 3, tickets 082 and 083): its layout, with its language,
/// script and the terms of its word there, and its edit term (<see cref="TypoEditTerm"/>), judged in that layout's map, and the shape of the core that was edited.
/// Numbers only, content-free.
/// </summary>
/// <param name="Layout">
/// The layout whose rendering was edited, with the terms of the candidate's word in its language: the current layout for a
/// typo of the current language, a candidate layout for a combined candidate.
/// </param>
/// <param name="Edit">Its edit term: the value of its kind of edit (ADR-0074).</param>
/// <param name="Combined">Whether it is a combined candidate (ticket 083): another layout's rendering edited.</param>
/// <param name="Candidate">
/// The index of the stage's candidate it stands for (ticket 084): among <see cref="TypoStage.Candidates"/>, then
/// <see cref="TypoStage.Combined"/> after them; so that calibration can tell which text a token's own is.
/// </param>
/// <param name="Letters">The letters of the core that was edited, in Unicode scalars (ADR-0074).</param>
/// <param name="TitleCase">Whether that core is in Title case (ADR-0074).</param>
/// <param name="Together">Whether the extra letter it takes out went down together with a neighbouring key (ADR-0075, <see cref="KeysTogether"/>).</param>
internal readonly record struct ScoredTypo(ScoredLayout Layout, double Edit, bool Combined = false, int Candidate = 0, int Letters = 5, bool TitleCase = false, bool Together = false);

/// <summary>
/// The terms of a word's score that do not depend on its context (ARCHITECTURE §5.4 step 6, ticket 052): its frequency
/// class, its character model's log-probability per symbol and whether its language's user lexicon has it. Numbers only,
/// content-free; the context prior comes from the context history when the score is taken.
/// </summary>
/// <param name="FrequencyClass">The word's frequency class in its language's lexicon; 0 when it has none.</param>
/// <param name="LogProbPerSymbol">
/// The character model's natural-log probability of the word with its end, per character and end; not a number when the
/// model's answer is outside its contract, so that the word has no score.
/// </param>
/// <param name="InUserLexicon">Whether the word is in its language's user lexicon.</param>
internal readonly record struct ScoreTerms(byte FrequencyClass, double LogProbPerSymbol, bool InUserLexicon)
{
    /// <summary>The score with the weights and the context prior given: <c>w1·class + w2·logP/(n+1) + w3·prior + w4·boost</c>.</summary>
    /// <param name="weights">The weights.</param>
    /// <param name="prior">The language's context prior, from 0 to 1.</param>
    /// <returns>The score; not a number for a word without one.</returns>
    internal double ScoreWith(ScoringWeights weights, double prior) =>
        (weights.LexiconFrequency * FrequencyClass)
        + (weights.CharModel * LogProbPerSymbol)
        + (weights.ContextPrior * prior)
        + (weights.UserLexicon * (InUserLexicon ? 1 : 0));
}

/// <summary>A layout of a text candidate, as the scores and the tie-break see it: its id, language and script, and the terms of its word.</summary>
/// <param name="Layout">The layout.</param>
/// <param name="Language">Its language.</param>
/// <param name="Script">The script of its language's pack.</param>
/// <param name="Terms">The terms of the candidate's word, its core rendered in the layout, in its language.</param>
internal readonly record struct ScoredLayout(LayoutId Layout, string Language, string Script, ScoreTerms Terms);

/// <summary>
/// A reading of an as-typed word in an enabled language other than the current one that has it (ADR-0036, ADR-0066): it weighs
/// against the texts with that language's own context prior.
/// </summary>
/// <param name="Language">The language.</param>
/// <param name="Terms">The terms of the word in it.</param>
internal readonly record struct ScoredReading(string Language, ScoreTerms Terms);

/// <summary>
/// An unseen twin of a token (ADR-0038, ticket 059): the language of a candidate layout, other than the current one, of
/// which no text candidate has a layout, its rendering being no word of it; and the script of its pack.
/// </summary>
/// <param name="Language">The language.</param>
/// <param name="Script">The script of its pack.</param>
internal readonly record struct ScoredTwin(string Language, string Script);

/// <summary>
/// A token that reached the scores (steps 6 to 8), content-free (ticket 052): the terms of the as-typed text's readings in
/// the current language and of each text candidate's layouts, and the threshold set the decision takes. What the scores,
/// the thresholds and the tie-break decide of it depends only on the weights, the set and the context (<see cref="Choose"/>),
/// so that EvalHarness can decide it again under other weights and thresholds.
/// </summary>
/// <param name="CurrentLanguage">The current layout's language.</param>
/// <param name="AsTyped">The terms of each reading of the as-typed text in the current language: its own core first.</param>
/// <param name="Texts">The text candidates, in the order of their first layout among the installed layouts.</param>
/// <param name="Set">The threshold set the profile, the path and the case pick.</param>
internal sealed record ScoredToken(string CurrentLanguage, ScoreTerms[] AsTyped, ScoredLayout[][] Texts, ThresholdSetId Set)
{
    /// <summary>The fewest labels of an unseen twin's language that keep a conversion from happening (ADR-0038).</summary>
    internal const int TwinLabels = 4;

    /// <summary>The smallest share of the history's labels of an unseen twin's language that keeps a conversion from happening (ADR-0038).</summary>
    internal const double TwinShare = 0.75;

    /// <summary>
    /// The token's unseen twins (ADR-0038); none by default. Of a token with typo texts: the other enabled languages of the installed layouts that no typo text
    /// has a layout of (ADR-0074).
    /// </summary>
    internal ScoredTwin[] Twins { get; init; } = [];

    /// <summary>
    /// The index of the text that is a preferred twin listed for the current layout's language (ADR-0063, ticket 120): a text of its
    /// script in other languages is no rival of it, unless the history is strongly that text's language or the user lexicon has it.
    /// −1, the default, where there is none.
    /// </summary>
    internal int Preferred { get; init; } = -1;

    /// <summary>The as-typed word's readings in the other enabled languages that have it (ADR-0066); none by default.</summary>
    internal ScoredReading[] OtherReadings { get; init; } = [];

    /// <summary>
    /// Why the as-typed text would stay as a word of the current language (<see cref="NoActionReason.Veto"/> or
    /// <see cref="NoActionReason.SharedWord"/>), where it may give way to the only text, its preferred twin or a listed word, at a sentence start
    /// (ADR-0063, ADR-0069), or its dominant twin anywhere (ADR-0078): the Evidence then has to reach the set's <c>T_margin</c>, as between two texts, not its <c>T_act</c>. With the set
    /// <see cref="ThresholdSetId.BlockedWord"/> (ADR-0066), or as a word of another enabled language
    /// (<see cref="NoActionReason.OtherLanguageWord"/>): it may give way anywhere to a text of another script, which has to reach both; so with
    /// <see cref="ThresholdSetId.LeadingLetterKey"/> (ADR-0067), where a short rest after the key stays as a <see cref="NoActionReason.ShortWord"/> too.
    /// With <see cref="ThresholdSetId.TwinWord"/> (ADR-0070): it may give way to its twin of the language the history is strongly of, which has to reach the act.
    /// <see langword="null"/>, the default, for any other token.
    /// </summary>
    internal NoActionReason? Vetoed { get; init; }

    /// <summary>
    /// Whether the context history the token is decided in has the label of a telling word (ADR-0079): with <see cref="ThresholdSetId.TwinWord"/> labels of one language alone are then
    /// enough for the message to be of it. <see langword="false"/> by default.
    /// </summary>
    internal bool HasTellingWord { get; init; }

    /// <summary>
    /// Whether the token is one letter (ADR-0081): a label in the context history of a language none of its texts is in keeps it from converting, whatever they score, since the scores cannot tell the letter from a word.
    /// <see langword="false"/> by default.
    /// </summary>
    internal bool IsOneLetter { get; init; }

    /// <summary>
    /// The token's typo texts as the scores see them (ARCHITECTURE §5.7 step 3, tickets 082 and 083), in the order of the typo
    /// stage: each the typo candidates that type one text, the whole token with its edges, in their layouts (ADR-0026); none
    /// by default. A token with typo texts has no text candidates (§5.4 left none), and its <see cref="Set"/> is the auto set
    /// of typo correction its path and case pick (<see cref="ThresholdSetId.TypoAutoVerified"/> or
    /// <see cref="ThresholdSetId.TypoAutoUnverified"/>), a combined text deciding with the combined set of that path.
    /// </summary>
    internal ScoredTypo[][] Typos { get; init; } = [];

    /// <summary>
    /// The fixes in another enabled language whose layout types the as-typed text with the same keys (ADR-0074, decision 8), but for those that are one of
    /// <see cref="Typos"/>: rivals of every typo text, and never a correction themselves. None by default.
    /// </summary>
    internal ScoredTypo[] TypoRivals { get; init; } = [];

    /// <summary>Whether a typo text is combined (ticket 083): a candidate of it edits another layout's rendering.</summary>
    /// <param name="typo">The text's index among <see cref="Typos"/>.</param>
    /// <returns>Whether its sets are the combined ones.</returns>
    internal bool IsCombined(int typo) => Array.Exists(Typos[typo], candidate => candidate.Combined);

    /// <summary>
    /// What the scores decide of the typo texts (ARCHITECTURE §5.7 steps 3–4, ADR-0035, tickets 082 and 083): each scores as
    /// its best candidate, a word of its layout's language with that language's context prior, plus <c>w5</c> times its edit
    /// term. The best text's Evidence is its score less the as-typed text's, more for a longer core and less for one in Title case
    /// (ADR-0074), and more where the extra letter went down together with its neighbour (ADR-0075), which no Margin counts; its Margin its score less every other text's,
    /// typo text or text candidate (+∞ with none), so that a combined text and a typo of the current language compete. Its
    /// sets are the combined ones where it is combined (<see cref="IsCombined"/>), else the typo ones. It is a correction
    /// where both reach the auto set of the path the token's <see cref="Set"/> names, a hint where both reach the hint set,
    /// else nothing: below the hint set's act, too little Evidence, else two plausible fixes. The comparisons are written so
    /// that a score that is not a number fails them.
    /// </summary>
    /// <param name="weights">The weights of the terms, <c>w5</c> included.</param>
    /// <param name="typo">The typo sets, for a text of the current layout.</param>
    /// <param name="combined">The combined sets, for a combined text (ticket 083).</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <returns>The choice.</returns>
    internal TypoChoice ChooseTypo(ScoringWeights weights, TypoThresholdSets typo, TypoThresholdSets combined, IReadOnlyList<string> history)
    {
        (int best, double evidence, double margin) = AnalyseTypos(weights, history);
        TypoThresholdSets sets = IsCombined(best) ? combined : typo;
        ThresholdSet auto = Set == ThresholdSetId.TypoAutoUnverified ? sets.AutoUnverified : sets.AutoVerified;
        if (evidence >= auto.Act && margin >= auto.Margin)
        {
            return new TypoChoice.Auto(best);
        }

        if (evidence >= sets.Hint.Act && margin >= sets.Hint.Margin)
        {
            return new TypoChoice.Hint(best);
        }

        return new TypoChoice.None(evidence >= sets.Hint.Act ? TypoReason.Ambiguous : TypoReason.InsufficientEvidence);
    }

    /// <summary>
    /// What <see cref="ChooseTypo"/> compares with the typo sets (ticket 082): the best typo candidate, the first of equal
    /// scores, with its Evidence and its Margin over every other text; for ticket 084's calibration.
    /// </summary>
    /// <param name="weights">The weights of the terms, <c>w5</c> included.</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <returns>The index of the best typo candidate, its Evidence and its Margin; not a number where a score is none.</returns>
    internal (int Best, double Evidence, double Margin) AnalyseTypos(ScoringWeights weights, IReadOnlyList<string> history)
    {
        var context = new ScoreContext(weights, history);
        double[] scores = [.. Typos.Select(text => ScoreOf(text, context))];
        int best = IndexOfBest(scores);
        double margin = MarginOf(scores, best, besides: best);
        foreach (ScoredLayout[] text in Texts)
        {
            // Math.Min keeps a NaN.
            margin = Math.Min(margin, scores[best] - context.ScoreOf(text));
        }

        // A fix in the language that types the same letters is as good a guess (ADR-0074); one in a message of a language that has none is no guess (ADR-0038).
        foreach (ScoredTypo rival in TypoRivals)
        {
            margin = Math.Min(margin, scores[best] - ScoreOf([rival], context));
        }

        if (HasStrongTwin([.. Typos[best].Select(candidate => candidate.Layout)], context))
        {
            margin = double.NegativeInfinity;
        }

        // A long unknown word one letter from a known one is hardly a word of its own, a capitalised one is often a name (ADR-0074).
        ScoredTypo typo = Typos[best][0];
        double shape = (weights.Length * (Math.Min(typo.Letters, LongLetters) - ShortLetters)) - (typo.TitleCase ? weights.Capital : 0);

        // Two neighbouring keys pressed together are a slip of the finger (ADR-0075): evidence of a typo, never of which fix is right.
        double together = Array.Exists(Typos[best], candidate => candidate.Together) ? weights.Together : 0;
        return (best, scores[best] - context.ScoreOfAsTyped(AsTyped, CurrentLanguage) + shape + together, margin);
    }

    /// <summary>The letters of the shortest core with typo candidates, whose length adds nothing to the Evidence (ADR-0074).</summary>
    private const int ShortLetters = 5;

    /// <summary>The letters from which on a longer core adds no more (ADR-0074).</summary>
    private const int LongLetters = 12;

    /// <summary>
    /// A typo text's score (ticket 083): the best of its candidates, each its word's score in its layout's language with that
    /// language's context prior, plus <c>w5</c> times its edit term. Math.Max keeps a NaN.
    /// </summary>
    private static double ScoreOf(ScoredTypo[] text, ScoreContext context)
    {
        double score = double.NegativeInfinity;
        foreach (ScoredTypo typo in text)
        {
            score = Math.Max(score, context.ScoreOf(typo.Layout.Terms, typo.Layout.Language) + (context.Weights.Edit * typo.Edit));
        }

        return score;
    }

    /// <summary>
    /// The layouts a typo text converts to (ADR-0026, ticket 083), as <see cref="ConvertTo"/> narrows a text candidate's: those
    /// of the language with more labels in the context history, if one has more, and of those the last manual layout of its
    /// script, if it is one of them; the language converted to where the layouts left share one.
    /// </summary>
    /// <param name="typo">The text's index among <see cref="Typos"/>.</param>
    /// <param name="weights">The weights of the terms.</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <param name="lastManualLayouts">The last manual layout of each script, by the script's name.</param>
    /// <returns>The layouts left and their language.</returns>
    internal (ScoredLayout[] Layouts, string? TargetLanguage) LayoutsOfTypo(
        int typo, ScoringWeights weights, IReadOnlyList<string> history, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) =>
        Narrow([.. Typos[typo].Select(candidate => candidate.Layout)], new ScoreContext(weights, history), lastManualLayouts);

    /// <summary>
    /// Steps 6 to 8: scores the text candidates, and converts to the best when its Evidence over the as-typed text reaches
    /// the set's <c>T_act</c> and its Margin over every other text the set's <c>T_margin</c>. Otherwise the same-script
    /// tie-break may pick the best text or the second, when the two share a script; the text it picks must then reach
    /// <c>T_act</c> itself and score at least <c>T_margin</c> over every text but the one it tied with. A word of the user
    /// lexicon needs no <c>T_act</c> (ADR-0043). The comparisons are written so that a score that is not a number fails
    /// them, and a Margin that is not a number is no tie to break.
    /// </summary>
    /// <param name="weights">The weights of the terms.</param>
    /// <param name="set">The thresholds.</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <param name="lastManualLayouts">The last manual layout of each script, by the script's name.</param>
    /// <returns>The choice.</returns>
    internal ScoreChoice Choose(ScoringWeights weights, ThresholdSet set, IReadOnlyList<string> history, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        ScoreAnalysis analysis = Analyse(weights, history, lastManualLayouts);
        if (Vetoed is { } blocked && Set is ThresholdSetId.BlockedWord or ThresholdSetId.LeadingLetterKey or ThresholdSetId.TwinWord)
        {
            // Whatever keeps the texts from converting, the token stays for the reason it was kept for (ADR-0066, ADR-0067, ADR-0070).
            return ChooseByScores(analysis, weights, set, history, lastManualLayouts) is ScoreChoice.Convert convert ? convert : new ScoreChoice.NoAction(blocked);
        }

        if (Vetoed is { } veto)
        {
            // A word of the current language against its preferred twin or a listed short word (ADR-0063): two texts, told apart by the Margin.
            return analysis.BestEvidence >= set.Margin ? ConvertTo(analysis.Best, weights, history, lastManualLayouts) : new ScoreChoice.NoAction(veto);
        }

        return ChooseByScores(analysis, weights, set, history, lastManualLayouts);
    }

    /// <summary><see cref="Choose"/> on the analysis, by <c>T_act</c>, <c>T_margin</c> and the tie-break.</summary>
    private ScoreChoice ChooseByScores(
        ScoreAnalysis analysis, ScoringWeights weights, ThresholdSet set, IReadOnlyList<string> history, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (!HasEvidence(analysis.Best, analysis.BestEvidence, set))
        {
            return new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence);
        }

        if (analysis.BestMargin >= set.Margin)
        {
            return ConvertTo(analysis.Best, weights, history, lastManualLayouts);
        }

        if (analysis.Picked < 0)
        {
            return new ScoreChoice.NoAction(NoActionReason.Ambiguous);
        }

        if (!HasEvidence(analysis.Picked, analysis.PickedEvidence, set))
        {
            return new ScoreChoice.NoAction(NoActionReason.InsufficientEvidence);
        }

        return analysis.PickedMargin >= set.Margin
            ? ConvertTo(analysis.Picked, weights, history, lastManualLayouts)
            : new ScoreChoice.NoAction(NoActionReason.Ambiguous);
    }

    /// <summary>
    /// Whether a text has the Evidence to convert: the set's <c>T_act</c>, or a word of the user lexicon, which the user chose
    /// themselves (ADR-0043), whatever its Evidence; for a preferred word after a leading letter key the set's <c>T_margin</c> (ADR-0069). It must have a score all the same, and the set must be one a score can
    /// reach: with <see cref="Thresholds.Unavailable"/> nothing converts (ticket 090).
    /// </summary>
    private bool HasEvidence(int text, double evidence, ThresholdSet set) =>
        evidence >= (IsPreferredAfterLeadingKey(text) ? Math.Min(set.Act, set.Margin) : set.Act)
        || (set.Act < double.MaxValue && !double.IsNaN(evidence) && Array.Exists(Texts[text], layout => layout.Terms.InUserLexicon));

    /// <summary>
    /// Whether a text is a word its pack prefers, typed with a leading letter key (ADR-0069): its Evidence over the text after that key has to reach the set's
    /// <c>T_margin</c>, as over a twin (ADR-0063), not its <c>T_act</c>.
    /// </summary>
    /// <param name="text">The text's index among <see cref="Texts"/>.</param>
    internal bool IsPreferredAfterLeadingKey(int text) => Set == ThresholdSetId.LeadingLetterKey && text == Preferred;

    /// <summary>
    /// What <see cref="Choose"/> compares with the thresholds, under the weights and the context given (ticket 052): the best
    /// text with its Evidence and Margin, and the text the same-script tie-break picks of the best and the second, with its
    /// own Evidence and its Margin over every text but the one it tied with. EvalHarness's calibration reads it to tell, for
    /// every threshold set at once, what converts.
    /// </summary>
    /// <param name="weights">The weights of the terms.</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <param name="lastManualLayouts">The last manual layout of each script, by the script's name.</param>
    /// <returns>The analysis.</returns>
    internal ScoreAnalysis Analyse(ScoringWeights weights, IReadOnlyList<string> history, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        var context = new ScoreContext(weights, history);
        double asTypedScore = context.ScoreOfAsTyped(AsTyped, CurrentLanguage, OtherReadings);
        double[] scores = [.. Texts.Select(context.ScoreOf)];
        if (Set == ThresholdSetId.TwinWord)
        {
            // ADR-0070: the history picks the twin, so there is no Margin; without a pick no act is reached.
            int twin = Array.FindIndex(Texts, text => Array.Exists(text, layout => IsLanguageOfTheMessage(layout.Language, context)));
            return new ScoreAnalysis(Math.Max(twin, 0), twin < 0 ? double.NegativeInfinity : scores[twin] - asTypedScore, double.PositiveInfinity, -1, double.NaN, double.NaN);
        }

        if (Vetoed is not null && Set == ThresholdSetId.NormalVerified && context.LabelsOf(CurrentLanguage) > 0)
        {
            // ADR-0078: one word of the current language in the message keeps a word from its preferred or dominant twin, however far that leads.
            return new ScoreAnalysis(0, double.NegativeInfinity, double.PositiveInfinity, -1, double.NaN, double.NaN);
        }

        if (IsOneLetter && history.Any(label => !Array.Exists(Texts, text => Array.Exists(text, layout => layout.Language == label))))
        {
            // ADR-0081: no Evidence and no Margin, so that a boost of the user lexicon converts nothing either.
            return new ScoreAnalysis(0, double.NegativeInfinity, double.NegativeInfinity, -1, double.NaN, double.NaN);
        }

        LeaveOutTwins(scores, context);
        int best = IndexOfBest(scores);
        double margin = MarginOf(scores, best, besides: best);

        // ADR-0038: a strong history of an unseen twin's language keeps the best text from converting: a Margin of −∞, which
        // no threshold reaches, and no tie to break.
        if (HasStrongTwin(Texts[best], context))
        {
            return new ScoreAnalysis(best, scores[best] - asTypedScore, double.NegativeInfinity, -1, double.NaN, double.NaN);
        }

        // A Margin that is not a number is no tie to break; with one text there is none (+∞ is reached by every margin).
        if (double.IsNaN(margin) || scores.Length < 2)
        {
            return new ScoreAnalysis(best, scores[best] - asTypedScore, margin, -1, double.NaN, double.NaN);
        }

        int second = IndexOfBest(scores, besides: best);
        if (Pick(Texts[best], Texts[second], context, lastManualLayouts) is not { } pickedBest)
        {
            return new ScoreAnalysis(best, scores[best] - asTypedScore, margin, -1, double.NaN, double.NaN);
        }

        (int picked, int tiedWith) = pickedBest ? (best, second) : (second, best);
        return new ScoreAnalysis(best, scores[best] - asTypedScore, margin, picked, scores[picked] - asTypedScore, MarginOf(scores, picked, besides: tiedWith));
    }

    /// <summary>
    /// Whether an unseen twin of the text's script (ADR-0038) is of the language the history prefers among it and the
    /// text's languages, with at least <see cref="TwinLabels"/> labels and at least <see cref="TwinShare"/> of the history's.
    /// </summary>
    private bool HasStrongTwin(ScoredLayout[] text, ScoreContext context)
    {
        if (Twins.Length == 0 || ScriptOf(text) is not { } script)
        {
            return false;
        }

        foreach (ScoredTwin twin in Twins)
        {
            if (twin.Script == script
                && context.PreferredAmong([.. text.Select(layout => layout.Language), twin.Language]) == twin.Language
                && IsStrong(twin.Language, context))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the history is strongly a language's (ADR-0038): at least <see cref="TwinLabels"/> of its labels and <see cref="TwinShare"/> of them.</summary>
    internal static bool IsStrong(string language, ScoreContext context) =>
        context.LabelsOf(language) is int labels && labels >= TwinLabels && labels >= TwinShare * context.History.Count;

    /// <summary>
    /// Whether the message is in a language: the history is strongly the language's and its newest label is one of it (ADR-0070), or every label is one of it and a telling word's is
    /// among them (ADR-0079).
    /// </summary>
    private bool IsLanguageOfTheMessage(string language, ScoreContext context) =>
        (IsStrong(language, context) && context.History[^1] == language)
        || (HasTellingWord && context.LabelsOf(language) == context.History.Count);

    /// <summary>
    /// Scores the twins of the preferred text (ADR-0063) −∞, so that none is its rival: the texts whose layouts are all of its script and
    /// of other languages than its own, none with a strong history and none a word of the user lexicon.
    /// </summary>
    private void LeaveOutTwins(double[] scores, ScoreContext context)
    {
        if (Preferred < 0)
        {
            return;
        }

        ScoredLayout[] preferred = Texts[Preferred];
        for (int i = 0; i < Texts.Length; i++)
        {
            if (i != Preferred && Array.TrueForAll(Texts[i], layout => IsLeftOut(layout)))
            {
                scores[i] = double.NegativeInfinity;
            }
        }

        bool IsLeftOut(ScoredLayout twin) =>
            Array.TrueForAll(preferred, layout => layout.Script == twin.Script && layout.Language != twin.Language)
            && !twin.Terms.InUserLexicon
            && !IsStrong(twin.Language, context);
    }

    /// <summary>
    /// The index of the highest score, the first of equal ones, leaving out the index given (none by default); a score that
    /// is not a number is never higher.
    /// </summary>
    private static int IndexOfBest(double[] scores, int besides = -1)
    {
        int best = besides == 0 ? 1 : 0;
        for (int i = best + 1; i < scores.Length; i++)
        {
            if (i != besides && scores[i] > scores[best])
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>
    /// How much higher a text scores than every other text but the one given: +∞ with none. Math.Min keeps a NaN, so that a
    /// score that is not a number leaves the Margin unknown.
    /// </summary>
    private static double MarginOf(double[] scores, int text, int besides)
    {
        double margin = double.PositiveInfinity;
        for (int i = 0; i < scores.Length; i++)
        {
            if (i != text && i != besides)
            {
                margin = Math.Min(margin, scores[text] - scores[i]);
            }
        }

        return margin;
    }

    /// <summary>
    /// Step 8, the same-script tie-break (ADR-0007, ADR-0026; decisions of 2026-12-03): of two texts whose layouts are of
    /// one script, the one with a layout of the language with more labels in the context history, where the other has no
    /// layout of it; else the one with the last manual layout of their script, while it tells the language (ADR-0062). Texts of different scripts are no tie it
    /// breaks.
    /// </summary>
    /// <returns>Whether it picks the first text, the second; <see langword="null"/> when it cannot tell.</returns>
    private static bool? Pick(ScoredLayout[] first, ScoredLayout[] second, ScoreContext context, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (ScriptOf(first) is not { } script || ScriptOf(second) != script)
        {
            return null;
        }

        if (context.PreferredAmong([.. first, .. second]) is { } language)
        {
            bool inFirst = Array.Exists(first, layout => layout.Language == language);
            if (inFirst != Array.Exists(second, layout => layout.Language == language))
            {
                return inFirst;
            }
        }

        if (lastManualLayouts.TryGetValue(script, out ManualLayout manual) && manual.TellsLanguage)
        {
            if (Array.Exists(first, layout => layout.Layout == manual.Layout))
            {
                return true;
            }

            if (Array.Exists(second, layout => layout.Layout == manual.Layout))
            {
                return false;
            }
        }

        return null;
    }

    /// <summary>The script of a text's layouts; <see langword="null"/> when they are of several.</summary>
    private static string? ScriptOf(ScoredLayout[] text)
    {
        string script = text[0].Script;
        return Array.TrueForAll(text, layout => layout.Script == script) ? script : null;
    }

    /// <summary>
    /// Converts to a text (ADR-0026): its layouts are narrowed to those of the language with more labels in the context
    /// history, if one has more, and of those to the last manual layout of its script, if it is one of them. The language
    /// converted to is named where the layouts left share one.
    /// </summary>
    internal ScoreChoice.Convert ConvertTo(int text, ScoringWeights weights, IReadOnlyList<string> history, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        (ScoredLayout[] layouts, string? targetLanguage) = Narrow(Texts[text], new ScoreContext(weights, history), lastManualLayouts);
        return new ScoreChoice.Convert(text, layouts, targetLanguage);
    }

    /// <summary>
    /// Narrows a text's layouts (ADR-0026): to those of the language with more labels in the context history, if one has more,
    /// and of those to the last manual layout of its script, if it is one of them and still tells the language, or they are of one
    /// language (ADR-0062). The language is named where the layouts left share one.
    /// </summary>
    internal static (ScoredLayout[] Layouts, string? TargetLanguage) Narrow(
        ScoredLayout[] layouts, ScoreContext context, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (context.PreferredAmong(layouts) is { } language)
        {
            layouts = Array.FindAll(layouts, layout => layout.Language == language);
        }

        string first = layouts[0].Language;
        bool ofOneLanguage = Array.TrueForAll(layouts, layout => layout.Language == first);
        if (Array.FindAll(
            layouts,
            layout => lastManualLayouts.TryGetValue(layout.Script, out ManualLayout manual)
                && manual.Layout == layout.Layout
                && (manual.TellsLanguage || ofOneLanguage)) is [var only])
        {
            return ([only], only.Language);
        }

        return (layouts, ofOneLanguage ? first : null);
    }
}

/// <summary>
/// What <see cref="ScoredToken.Choose"/> compares with the thresholds (ticket 052). The best text converts where its
/// Evidence reaches <c>T_act</c> and its Margin <c>T_margin</c>; below <c>T_margin</c> the text the tie-break picked converts
/// where the best text's Evidence and its own reach <c>T_act</c> and its Margin <c>T_margin</c>. Comparisons with a value
/// that is not a number fail.
/// </summary>
/// <param name="Best">The index of the best text.</param>
/// <param name="BestEvidence">Its score less the as-typed text's.</param>
/// <param name="BestMargin">Its score less every other text's; +∞ with none; not a number where a score is none.</param>
/// <param name="Picked">The index of the text the tie-break picks of the best and the second; −1 where it cannot tell or there is no tie to break.</param>
/// <param name="PickedEvidence">The picked text's score less the as-typed text's.</param>
/// <param name="PickedMargin">The picked text's score less every other text's but the one it tied with.</param>
internal readonly record struct ScoreAnalysis(int Best, double BestEvidence, double BestMargin, int Picked, double PickedEvidence, double PickedMargin);

/// <summary>What a score reads of the context (ticket 025): the weights and the languages of the context history's labels.</summary>
/// <param name="Weights">The weights of the terms.</param>
/// <param name="History">The languages of the labels, oldest first.</param>
internal readonly record struct ScoreContext(ScoringWeights Weights, IReadOnlyList<string> History)
{
    /// <summary>A language's context prior: the share of its labels among the history's, from 0 to 1; 0 without a history.</summary>
    internal double PriorOf(string language) => History.Count == 0 ? 0 : (double)LabelsOf(language) / History.Count;

    /// <summary>A word's score in a language.</summary>
    internal double ScoreOf(ScoreTerms terms, string language) => terms.ScoreWith(Weights, PriorOf(language));

    /// <summary>
    /// A text candidate's score (step 6): the best of its layouts, each with its language's context prior. Math.Max keeps a
    /// NaN.
    /// </summary>
    internal double ScoreOf(ScoredLayout[] text)
    {
        double score = double.NegativeInfinity;
        foreach (ScoredLayout layout in text)
        {
            score = Math.Max(score, ScoreOf(layout.Terms, layout.Language));
        }

        return score;
    }

    /// <summary>
    /// The as-typed text's score (step 6): the best of its readings in the current language, its own as-typed core first,
    /// each with the current language's context prior, and of those in other languages (ADR-0066), each with its own. Math.Max keeps a NaN.
    /// </summary>
    internal double ScoreOfAsTyped(ScoreTerms[] readings, string language, ScoredReading[]? others = null)
    {
        double score = ScoreOf(readings[0], language);
        for (int i = 1; i < readings.Length; i++)
        {
            score = Math.Max(score, ScoreOf(readings[i], language));
        }

        foreach (ScoredReading other in others ?? [])
        {
            score = Math.Max(score, ScoreOf(other.Terms, other.Language));
        }

        return score;
    }

    /// <summary>
    /// Of the languages of the layouts given, the one with more labels in the history than each other one;
    /// <see langword="null"/> when none has (none has a label, or the most labels are two languages' alike).
    /// </summary>
    internal string? PreferredAmong(ScoredLayout[] layouts) => PreferredAmong(layouts.Select(layout => layout.Language));

    /// <summary>
    /// Of the languages given, the one with more labels in the history than each other one; <see langword="null"/> when none
    /// has.
    /// </summary>
    internal string? PreferredAmong(IEnumerable<string> languages)
    {
        string? preferred = null;
        int most = 0;
        foreach (string language in languages.Distinct(StringComparer.Ordinal))
        {
            int labels = LabelsOf(language);
            if (labels > most)
            {
                (preferred, most) = (language, labels);
            }
            else if (labels == most)
            {
                preferred = null;
            }
        }

        return preferred;
    }

    /// <summary>The labels of a language in the history.</summary>
    internal int LabelsOf(string language)
    {
        int labels = 0;
        foreach (string label in History)
        {
            labels += label == language ? 1 : 0;
        }

        return labels;
    }
}

/// <summary>
/// A short word of the retroactive pair (step 9, ticket 030), or a longer twin (ADR-0080), as its thresholds see it, content-free (ticket 052): the terms of the short
/// word's as-typed readings in the current language, of its text's layouts of the target language, and of every other
/// eligible text of it.
/// </summary>
/// <param name="SourceLanguage">The current layout's language.</param>
/// <param name="TargetLanguage">The language the token was converted to, or a short word nearer to it told; <see langword="null"/> where its conversion names none (ADR-0055).</param>
/// <param name="AsTyped">The terms of each reading of the short word's as-typed text in the current language.</param>
/// <param name="Pair">The short word's text: its layouts of the target language, every one of them where none is named.</param>
/// <param name="PairLayouts">Every layout of the short word's text.</param>
/// <param name="Others">The short word's other eligible texts.</param>
internal sealed record ScoredPair(
    string SourceLanguage, string? TargetLanguage, ScoreTerms[] AsTyped, ScoredLayout[] Pair, LayoutId[] PairLayouts, ScoredLayout[][] Others)
{
    /// <summary>
    /// Whether the short word is a blocked word (ADR-0066) that only the thresholds of <see cref="Thresholds.BlockedOf"/> let join; <see langword="false"/>, the
    /// default, where the <c>pair</c> set decides, a word of the current language at a sentence start (ADR-0056) included.
    /// </summary>
    internal bool IsBlocked { get; init; }

    /// <summary>
    /// Whether the word is a twin longer than a short word (ADR-0080), which needs all of <c>normal.verified</c>, its act too; <see cref="IsTwin"/> then holds as well.
    /// <see langword="false"/> by default.
    /// </summary>
    internal bool IsLonger { get; init; }

    /// <summary>How many words before the token it is: 1, the default, for the one right before it. The run may have gone past others (ADR-0080).</summary>
    internal int Distance { get; init; } = 1;

    /// <summary>
    /// How many of the newest labels of the history are those of this twin and of the words nearer to the token (ADR-0080): given by the as-typed text the
    /// conversion replaces, they say nothing against it. 0 by default.
    /// </summary>
    internal int OwnLabels { get; init; }

    /// <summary>
    /// Whether the short word is a word of the current language alone that joins a conversion to another language of its script (ADR-0078), under the thresholds of
    /// <see cref="Thresholds.TwinPairOf"/>: that language counts as a label, and one label of the current language keeps the word. <see langword="false"/> by default.
    /// </summary>
    internal bool IsTwin { get; init; }

    /// <summary>The short word's readings in the other enabled languages that have it (ADR-0066); none by default.</summary>
    internal ScoredReading[] OtherReadings { get; init; } = [];

    /// <summary>The thresholds a twin (<see cref="IsTwin"/>) joins under: <c>normal.verified</c> for a longer one (ADR-0080), its margin alone for two letters (ADR-0078).</summary>
    /// <param name="normalVerified">The <c>normal.verified</c> set.</param>
    internal ThresholdSet TwinSetOf(ThresholdSet normalVerified) => IsLonger ? normalVerified : Thresholds.TwinPairOf(normalVerified);

    /// <summary>Whether the short word's text meets the <c>pair</c> set: its Evidence and its Margin, under the weights and the context given.</summary>
    /// <param name="weights">The weights.</param>
    /// <param name="set">The <c>pair</c> set; for a blocked word (<see cref="IsBlocked"/>) that of <see cref="Thresholds.BlockedOf"/>, for a twin that of <see cref="TwinSetOf"/>.</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <returns>Whether the pair converts.</returns>
    internal bool Passes(ScoringWeights weights, ThresholdSet set, IReadOnlyList<string> history)
    {
        (double evidence, double margin) = Analyse(weights, history);
        return evidence >= set.Act && margin >= set.Margin;
    }

    /// <summary>
    /// The short word's Evidence, its text's score less the as-typed text's, and its Margin over every other text (+∞ with
    /// none), under the weights and the context given (ticket 052).
    /// </summary>
    /// <param name="weights">The weights.</param>
    /// <param name="history">The languages of the context history's labels, oldest first.</param>
    /// <returns>The Evidence and the Margin; not a number where a score is none.</returns>
    internal (double Evidence, double Margin) Analyse(ScoringWeights weights, IReadOnlyList<string> history)
    {
        if (IsTwin)
        {
            history = [.. history.SkipLast(OwnLabels)];
        }

        if (IsTwin && history.Contains(SourceLanguage))
        {
            return (double.NegativeInfinity, double.PositiveInfinity);
        }

        var context = new ScoreContext(weights, IsTwin ? [.. history, TargetLanguage!] : history);
        double score = context.ScoreOf(Pair);

        // As the Margin of a token: +∞ with no other text, and Math.Min keeps a NaN.
        double margin = double.PositiveInfinity;
        foreach (ScoredLayout[] other in Others)
        {
            margin = Math.Min(margin, score - context.ScoreOf(other));
        }

        return (score - context.ScoreOfAsTyped(AsTyped, SourceLanguage, OtherReadings), margin);
    }

    /// <summary>
    /// The token's conversion once the pair converts (ADR-0055): where it names no language and the short word's text is of a
    /// single one, narrowed to the layouts of that language; else as it was.
    /// </summary>
    /// <param name="choice">The token's conversion.</param>
    /// <returns>The conversion, with the language the short word tells.</returns>
    internal ScoreChoice.Convert Narrow(ScoreChoice.Convert choice)
    {
        string language = Pair[0].Language;
        return choice.TargetLanguage is null && Array.TrueForAll(Pair, layout => layout.Language == language)
            ? choice with { Layouts = Array.FindAll(choice.Layouts, layout => layout.Language == language), TargetLanguage = language }
            : choice;
    }
}

/// <summary>What the scores, thresholds and tie-break decide of a <see cref="ScoredToken"/>.</summary>
internal abstract record ScoreChoice
{
    private ScoreChoice()
    {
    }

    /// <summary>Nothing converts: <see cref="NoActionReason.InsufficientEvidence"/> or <see cref="NoActionReason.Ambiguous"/>.</summary>
    /// <param name="Reason">Why.</param>
    internal sealed record NoAction(NoActionReason Reason) : ScoreChoice;

    /// <summary>A text converts.</summary>
    /// <param name="Text">Its index among the token's texts.</param>
    /// <param name="Layouts">
    /// Its layouts the tie-break leaves (ADR-0026): those of the language with the most labels, then the last manual layout
    /// of its script among them; the layout is switched when one is left.
    /// </param>
    /// <param name="TargetLanguage">The language of the layouts left, when they share one.</param>
    internal sealed record Convert(int Text, ScoredLayout[] Layouts, string? TargetLanguage) : ScoreChoice;
}

/// <summary>What the scores and the typo sets decide of a <see cref="ScoredToken"/>'s typo candidates (ticket 082).</summary>
internal abstract record TypoChoice
{
    private TypoChoice()
    {
    }

    /// <summary>Neither a hint nor a correction: <see cref="TypoReason.InsufficientEvidence"/> or <see cref="TypoReason.Ambiguous"/>.</summary>
    /// <param name="Reason">Why.</param>
    internal sealed record None(TypoReason Reason) : TypoChoice;

    /// <summary>The typo candidate meets <c>typo.hint</c> and not its auto set: a typo hint.</summary>
    /// <param name="Typo">Its index among the token's typo candidates.</param>
    internal sealed record Hint(int Typo) : TypoChoice;

    /// <summary>The typo candidate meets its auto set: a typo correction where the mode is <see cref="TypoMode.Auto"/>, else a hint.</summary>
    /// <param name="Typo">Its index among the token's typo candidates.</param>
    internal sealed record Auto(int Typo) : TypoChoice;
}

/// <summary>
/// Sees what the decision policy decides, with the scores' terms where the token reached them (ticket 052): for EvalHarness's
/// calibration, in process. Everything it is given is content-free.
/// </summary>
internal interface IDecisionObserver
{
    /// <summary>A decision.</summary>
    /// <param name="decision">What was decided.</param>
    /// <param name="scored">The token as the scores saw it; none when a rule before them decided.</param>
    /// <param name="pairs">
    /// The short words the retroactive pair judged, the nearest first, as its thresholds saw them (ADR-0057): the last may be the
    /// one they stopped at; empty when none was judged.
    /// </param>
    /// <param name="typo">
    /// What the typo stage found (ticket 081): its candidates or why it has none; none where the stage did not run (a
    /// conversion, or a precondition of §5.4 that failed).
    /// </param>
    /// <param name="contextHistory">The languages of the context history's labels the decision read, oldest first.</param>
    /// <param name="lastManualLayouts">The last manual layout of each script the decision read.</param>
    void Decided(
        Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts);
}
