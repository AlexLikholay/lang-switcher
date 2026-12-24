using System.Globalization;
using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>What kind of miss a listed token is (ticket 059).</summary>
internal enum MissKind
{
    /// <summary>A token of clean text the engine changed.</summary>
    FalsePositive,

    /// <summary>A broken token the engine converted to a third text, neither as typed nor its own.</summary>
    Wrong,

    /// <summary>A correctable broken token the engine left as typed.</summary>
    Missed,
}

/// <summary>A text candidate of a listed token as the scores saw it: its best layout's terms and its score.</summary>
/// <param name="Text">What its layouts type of the token's keys, edges included.</param>
/// <param name="Languages">The languages of its layouts, comma-separated.</param>
/// <param name="FrequencyClass">The frequency class of its best-scoring layout's word.</param>
/// <param name="LogProbPerSymbol">That word's character-model log-probability per symbol.</param>
/// <param name="Prior">That layout's language's context prior.</param>
/// <param name="Score">The text's score.</param>
internal sealed record MissText(string Text, string Languages, byte FrequencyClass, double LogProbPerSymbol, double Prior, double Score);

/// <summary>
/// A token behind a miss (ticket 059): its direction (the language of the layout it was typed in, then its own), what the
/// engine decided, the texts, and the scores' terms where it reached them. It holds the corpus's text, so it is written
/// only into the harness's output directory, never into the repository nor the app (ADR-0011).
/// </summary>
/// <param name="Kind">The kind of miss.</param>
/// <param name="From">The language of the layout the token was typed in.</param>
/// <param name="To">The token's own language.</param>
/// <param name="Reason">Why nothing converted; none where the engine converted.</param>
/// <param name="AsTyped">What the token's keys type in the layout they were typed in.</param>
/// <param name="Truth">The token's own text.</param>
/// <param name="Surface">What the surface showed of it after the decision.</param>
/// <param name="AsTypedScore">The as-typed text's score; not a number where the token did not reach the scores.</param>
/// <param name="Evidence">The best text's Evidence; not a number where the token did not reach the scores.</param>
/// <param name="Margin">The best text's Margin; +∞ with one text.</param>
/// <param name="History">The languages of the context history's labels the decision read, oldest first, space-separated.</param>
/// <param name="Texts">The text candidates, in the scored token's order.</param>
internal sealed record Miss(
    MissKind Kind,
    string From,
    string To,
    NoActionReason? Reason,
    string AsTyped,
    string Truth,
    string Surface,
    double AsTypedScore,
    double Evidence,
    double Margin,
    string History,
    MissText[] Texts);

/// <summary>
/// Lists the tokens behind each miss of a corpus run (ticket 059): every false positive of clean text, every wrong
/// conversion and every correctable token left as typed of broken text, with the engine's own decision and scores. The
/// documents are typed as <see cref="Evaluation.Run"/> types them.
/// </summary>
internal static class Misses
{
    /// <summary>Types the documents and lists the misses, in the order of the documents, then of the modes and the tokens.</summary>
    /// <param name="documents">The documents.</param>
    /// <param name="setup">The layouts, packs, thresholds and set.</param>
    /// <returns>The misses.</returns>
    /// <exception cref="InvalidOperationException">A document's language has no installed layout.</exception>
    internal static IReadOnlyList<Miss> Find(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        List<Miss> misses = [];
        var timing = new EvalTiming();
        foreach (CorpusDocument document in documents)
        {
            LayoutInfo own = setup.Installed.FirstOrDefault(layout => layout.Language == document.Language)
                ?? throw new InvalidOperationException($"No installed layout is of the corpus language {document.Language}.");
            List<TypedToken> cleanTokens = [.. Corpus.Tokens(document.Text).Select(token => Evaluation.TypedIn(token, own, setup.Installed)).OfType<TypedToken>()];
            List<TypedToken> tokens = [.. cleanTokens.Where(token => token.Layout == own)];
            foreach (LayoutInfo current in setup.Installed)
            {
                bool clean = current == own;
                List<TypedToken> typed = clean ? cleanTokens : tokens;
                if (typed.Count == 0)
                {
                    continue;
                }

                var observer = new Observer();
                (string[] surface, _, TokenDecision[] decisions) = Evaluation.Play(typed, current, clean, setup, timing, observer, clean ? TypoMode.Auto : TypoMode.Hint);
                int[] decided = [.. Enumerable.Range(0, typed.Count).Where(i => typed[i].Keys.Length >= Evaluation.HeldKeys)];
                for (int d = 0; d < decided.Length; d++)
                {
                    int i = decided[d];
                    (string truth, Keystroke[] keys, LayoutInfo layout) = typed[i];
                    LayoutInfo typedIn = clean ? layout : current;
                    string asTyped = Evaluation.AsTyped(keys, typedIn.Map);
                    // A corpus typo fix (ADR-0041) is no false positive.
                    MissKind? kind = clean
                        ? surface[i] != truth && !(decisions[i].Change == TokenChange.Typo && setup.CorpusTypos.IsFix(layout.Language, truth, surface[i])) ? MissKind.FalsePositive : null
                        : surface[i] != asTyped && surface[i] != truth ? MissKind.Wrong
                        : surface[i] == asTyped && asTyped != truth
                            && CorrectableClassifier.Classify(keys, current, own, setup.Installed, setup.Lexicons).Result == Correctability.Correctable ? MissKind.Missed
                        : null;
                    if (kind is { } missKind)
                    {
                        misses.Add(MissOf(missKind, typedIn.Language, own.Language, asTyped, truth, surface[i], keys, observer.Decisions[d], setup));
                    }
                }
            }
        }

        return misses;
    }

    private static Miss MissOf(
        MissKind kind, string from, string to, string asTyped, string truth, string surface, Keystroke[] keys, Observed observed, EvalSetup setup)
    {
        NoActionReason? reason = observed.Decision switch
        {
            Decision.NoAction noAction => noAction.Reason,
            Decision.Hint hint => hint.Reason,
            _ => null,
        };
        string history = string.Join(' ', observed.History);

        if (observed.Scored is not { } scored)
        {
            return new Miss(kind, from, to, reason, asTyped, truth, surface, double.NaN, double.NaN, double.NaN, history, []);
        }

        ScoringWeights weights = setup.Thresholds.Weights;
        var context = new ScoreContext(weights, observed.History);

        // A token scored for its typo candidates alone (ticket 082): the best one's Evidence and Margin, no text candidate to list.
        if (scored.Texts.Length == 0)
        {
            (_, double evidence, double margin) = scored.AnalyseTypos(weights, observed.History);
            return new Miss(kind, from, to, reason, asTyped, truth, surface, context.ScoreOfAsTyped(scored.AsTyped, scored.CurrentLanguage), evidence, margin, history, []);
        }

        ScoreAnalysis analysis = scored.Analyse(weights, observed.History, observed.LastManualLayouts);
        MissText[] texts = [.. scored.Texts.Select(layouts => TextOf(layouts, keys, context, setup.Installed))];
        return new Miss(
            kind, from, to, reason, asTyped, truth, surface, context.ScoreOfAsTyped(scored.AsTyped, scored.CurrentLanguage), analysis.BestEvidence, analysis.BestMargin, history, texts);
    }

    private static MissText TextOf(ScoredLayout[] layouts, Keystroke[] keys, ScoreContext context, IReadOnlyList<LayoutInfo> installed)
    {
        ScoredLayout best = layouts.MaxBy(layout => context.ScoreOf(layout.Terms, layout.Language));
        LayoutInfo layout = installed.First(info => info.Id == best.Layout);
        return new MissText(
            Evaluation.AsTyped(keys, layout.Map),
            string.Join(',', layouts.Select(scoredLayout => scoredLayout.Language).Distinct(StringComparer.Ordinal)),
            best.Terms.FrequencyClass,
            best.Terms.LogProbPerSymbol,
            context.PriorOf(best.Language),
            context.ScoreOf(layouts));
    }

    /// <summary>A decision as the observer saw it.</summary>
    private sealed record Observed(Decision Decision, ScoredToken? Scored, string[] History, IReadOnlyDictionary<string, ManualLayout> LastManualLayouts);

    /// <summary>Keeps each decision with what its scores read.</summary>
    private sealed class Observer : IDecisionObserver
    {
        internal List<Observed> Decisions { get; } = [];

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts) =>
            Decisions.Add(new Observed(decision, scored, [.. contextHistory], new Dictionary<string, ManualLayout>(lastManualLayouts, StringComparer.Ordinal)));
    }
}

/// <summary>Writes the listing of the misses (ticket 059): a TSV of every miss and a Markdown summary of their counts.</summary>
internal static class MissesWriter
{
    /// <summary>The name of a kind in the listing.</summary>
    internal static string KindName(MissKind kind) => kind switch
    {
        MissKind.FalsePositive => "fp",
        MissKind.Wrong => "wrong",
        _ => "missed",
    };

    /// <summary>One line per miss after a header; the texts as <c>text:languages:class:logP:prior:score</c>, separated by <c>|</c>.</summary>
    internal static string Tsv(IReadOnlyList<Miss> misses)
    {
        var tsv = new StringBuilder("kind\tfrom\tto\treason\tasTyped\ttruth\tsurface\tasTypedScore\tevidence\tmargin\thistory\ttexts\n");
        foreach (Miss miss in misses)
        {
            tsv.Append(CultureInfo.InvariantCulture, $"{KindName(miss.Kind)}\t{miss.From}\t{miss.To}\t{ReasonName(miss)}\t{miss.AsTyped}\t{miss.Truth}\t{miss.Surface}\t")
                .Append(CultureInfo.InvariantCulture, $"{Number(miss.AsTypedScore)}\t{Number(miss.Evidence)}\t{Number(miss.Margin)}\t{miss.History}\t")
                .AppendJoin('|', miss.Texts.Select(text =>
                    string.Create(CultureInfo.InvariantCulture, $"{text.Text}:{text.Languages}:{text.FrequencyClass}:{Number(text.LogProbPerSymbol)}:{Number(text.Prior)}:{Number(text.Score)}")))
                .Append('\n');
        }

        return tsv.ToString();
    }

    /// <summary>The counts of the misses by kind, direction (the language alone for a false positive of its own layout) and reason.</summary>
    internal static string Summary(IReadOnlyList<Miss> misses)
    {
        var md = new StringBuilder("# Misses\n\n| Kind | Direction | Reason | Tokens |\n|---|---|---|---|\n");
        foreach (var group in misses
            .GroupBy(miss => (Kind: KindName(miss.Kind), Direction: miss.From == miss.To ? miss.From : $"{miss.From}→{miss.To}", Reason: ReasonName(miss)))
            .OrderBy(group => group.Key.Kind, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Direction, StringComparer.Ordinal)
            .ThenByDescending(group => group.Count())
            .ThenBy(group => group.Key.Reason, StringComparer.Ordinal))
        {
            md.Append(CultureInfo.InvariantCulture, $"| {group.Key.Kind} | {group.Key.Direction} | {group.Key.Reason} | {group.Count()} |\n");
        }

        return md.ToString();
    }

    private static string ReasonName(Miss miss) => miss.Reason?.ToString() ?? "Converted";

    private static string Number(double value) => Math.Round(value, 3).ToString("R", CultureInfo.InvariantCulture);
}
