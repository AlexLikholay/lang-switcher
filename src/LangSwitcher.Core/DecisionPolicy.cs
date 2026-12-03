using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Decides what to do with a token at a held boundary (ARCHITECTURE §5.4): the hard rules (ticket 023), then the scores
/// and the threshold sets (ticket 024), on the token's interpretations (step 1, ticket 021). Each rule that leaves
/// nothing to convert ends in its <see cref="NoActionReason"/>:
/// <list type="number">
/// <item>
/// The preconditions: the current layout is installed, the token is complete and has no dead key there, the current
/// language has a pack (lexicon, facts and character model), and the current layout types every key.
/// </item>
/// <item>The length rule (step 2) on the as-typed core: at most 2 characters is a short word.</item>
/// <item>
/// The candidates: the other installed layouts of a language enabled in the settings and with a pack that type every key,
/// and other text than the as-typed text. The token filter (step 3, ticket 022) judges each.
/// </item>
/// <item>
/// The veto (step 4) on the as-typed core: a word of the current language, in its lexicon at the pack's minimum veto
/// frequency or more, or in its user lexicon.
/// </item>
/// <item>
/// Each candidate left is judged on its core keys (step 5): rendered in the current layout, its as-typed core, they must
/// type more than 2 characters (step 2) and no word of the current language (step 4); no exception may forbid the
/// conversion direction for them (ADR-0025); rendered in the candidate layout, they must type a word of its language's
/// lexicon or user lexicon (eligibility; v1: no OOV targets). The as-typed text is judged on both cores, so that
/// <c>it.</c>, a short word on US, does not become <c>шею</c>, though the dot key types ю in Russian (ticket 021).
/// </item>
/// <item>
/// The eligible candidates that type the same text are one text candidate with a set of layouts (ADR-0026). The threshold
/// set (steps 7 and 10, ADR-0023, ADR-0024) is the app profile's for the verification path, verified where the focus lets
/// the text before the caret be read, and for the case: an as-typed core in ALL CAPS takes the unverified set. A profile
/// that requires verification converts nothing where the text cannot be read.
/// </item>
/// <item>
/// The scores (step 6, <see cref="Scorer"/>): a text candidate scores as the best of its layouts, its core's rendering in
/// each layout's language; the as-typed text as the best of its readings in the current language, its own as-typed core
/// and each eligible candidate's. The best text converts when its Evidence, its score less the as-typed text's, is at least
/// the set's <c>T_act</c>, and its Margin, its score less the second text's (+∞ with one text), at least <c>T_margin</c>;
/// a score that is not a number fails both. The whole token is replaced with the text, edges included, and the layout is
/// switched only when the text candidate has one layout: the same-script tie-break (step 8) comes in ticket 025.
/// </item>
/// </list>
/// When every candidate the filter passed is dropped, the reason is the latest of theirs, in the order of
/// <see cref="NoActionReason"/>. The rules on the as-typed core come first in their steps, so a word of the current
/// language is vetoed even where a candidate's core is short.
/// </summary>
/// <param name="lexicons">The packs of the languages that have one: lexicons, facts and character models.</param>
/// <param name="userData">The user's own data: user lexicon and exceptions.</param>
/// <param name="enabledLanguages">The languages enabled in the settings: only their layouts are candidates.</param>
/// <param name="thresholds">The weights of the scores and the threshold sets.</param>
internal sealed class DecisionPolicy(ILexiconProvider lexicons, IUserStore userData, IReadOnlySet<string> enabledLanguages, Thresholds thresholds)
{
    /// <summary>The longest short word, in characters (ADR-0006).</summary>
    private const int ShortWordLength = 2;

    private readonly IUserStore _userData = userData;
    private readonly Thresholds _thresholds = thresholds;
    private readonly Scorer _scorer = new(thresholds.Weights, userData);

    /// <summary>Decides on a token.</summary>
    /// <param name="token">The token a boundary ended; a correction re-emits that boundary.</param>
    /// <param name="current">The active layout, under which the keys were typed.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <param name="focus">The focus the token was typed in: whether its text before the caret can be read.</param>
    /// <param name="profile">The app profile of the focused application.</param>
    /// <returns>The decision.</returns>
    internal Decision Decide(Token token, LayoutId current, IReadOnlyList<LayoutInfo> installed, FocusSnapshot focus, AppProfile profile)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;
        if (installed.FirstOrDefault(layout => layout.Id == current) is not { } currentLayout)
        {
            return NoAction(NoActionReason.UnknownLayout);
        }

        if (token.IsIncomplete)
        {
            return NoAction(NoActionReason.Incomplete);
        }

        if (!token.IsAutoConvertibleIn(currentLayout.Map))
        {
            return NoAction(NoActionReason.DeadKey);
        }

        if (PackOf(currentLayout.Language) is not { } currentPack)
        {
            return NoAction(NoActionReason.NoPack);
        }

        if (Segmentation.Interpret(keys, currentLayout.Map) is not { } own)
        {
            return NoAction(NoActionReason.NotRendered);
        }

        // Step 2 on the as-typed core.
        string asTypedCore = Rendering.Render(keys[own.Core], currentLayout.Map)!;
        if (IsShort(asTypedCore))
        {
            return NoAction(NoActionReason.ShortWord);
        }

        var source = new Source(currentLayout, currentPack);
        string asTyped = Rendering.Render(keys, currentLayout.Map)!;
        bool vetoed = IsWordOf(source, asTypedCore);
        var filter = new TokenFilter(keys, currentLayout.Map, PacksOf(installed));
        bool anyCandidate = false;
        bool anyPassedTheFilter = false;
        NoActionReason? lastStepReached = null;
        List<TextCandidate> texts = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, keys, source, asTyped) is not { } candidate)
            {
                continue;
            }

            anyCandidate = true;
            if (filter.Judge(layout.Map, candidate.Pack.Facts) is not null)
            {
                continue;
            }

            anyPassedTheFilter = true;
            if (vetoed)
            {
                // The veto on the as-typed core ends the decision, unless the filter blocked every candidate.
                continue;
            }

            if (Judge(candidate, keys, source) is { } reason)
            {
                if (lastStepReached is null || reason > lastStepReached)
                {
                    lastStepReached = reason;
                }

                continue;
            }

            AddTo(texts, candidate);
        }

        if (!anyCandidate)
        {
            return NoAction(vetoed ? NoActionReason.Veto : NoActionReason.NoCandidate);
        }

        if (!anyPassedTheFilter)
        {
            return NoAction(NoActionReason.Filtered);
        }

        if (vetoed)
        {
            return NoAction(NoActionReason.Veto);
        }

        if (texts.Count == 0)
        {
            return NoAction(lastStepReached!.Value);
        }

        // Steps 7 and 10: the threshold set of the profile, the verification path and the case.
        if (profile.ThresholdSetFor(focus.CanReadText, TokenFilter.IsAllCaps(asTypedCore)) is not { } set)
        {
            return NoAction(NoActionReason.VerificationRequired);
        }

        return Choose(texts, ScoreOfAsTyped(asTypedCore, source, texts), _thresholds[set], asTyped, token.Boundary);
    }

    private static Decision.NoAction NoAction(NoActionReason reason) => new(reason);

    /// <summary>The length rule (ADR-0006): at most 2 characters, counted as the token filter counts them (Unicode scalars).</summary>
    private static bool IsShort(string core)
    {
        int characters = 0;
        foreach (Rune _ in core.EnumerateRunes())
        {
            if (++characters > ShortWordLength)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Adds an eligible candidate to the text candidate of its rendering, or to a new one (ADR-0026).</summary>
    private static void AddTo(List<TextCandidate> texts, Candidate candidate)
    {
        foreach (TextCandidate text in texts)
        {
            if (text.Text == candidate.Rendering)
            {
                text.Candidates.Add(candidate);
                return;
            }
        }

        texts.Add(new TextCandidate(candidate.Rendering, [candidate]));
    }

    /// <summary>
    /// Steps 6 and 7: scores the text candidates, and converts to the best when its Evidence over the as-typed text reaches
    /// the set's <c>T_act</c> and its Margin over the second text the set's <c>T_margin</c>. The comparisons are written so
    /// that a score that is not a number fails them.
    /// </summary>
    private Decision Choose(List<TextCandidate> texts, double asTypedScore, ThresholdSet set, string asTyped, BoundaryKind boundary)
    {
        double[] scores = new double[texts.Count];
        int best = 0;
        for (int i = 0; i < texts.Count; i++)
        {
            scores[i] = ScoreOf(texts[i]);
            if (scores[i] > scores[best])
            {
                best = i;
            }
        }

        double evidence = scores[best] - asTypedScore;
        double margin = double.PositiveInfinity;
        for (int i = 0; i < scores.Length; i++)
        {
            if (i != best)
            {
                // Math.Min keeps a NaN.
                margin = Math.Min(margin, scores[best] - scores[i]);
            }
        }

        if (!(evidence >= set.Act))
        {
            return NoAction(NoActionReason.InsufficientEvidence);
        }

        if (!(margin >= set.Margin))
        {
            return NoAction(NoActionReason.Ambiguous);
        }

        TextCandidate text = texts[best];
        return new Decision.Convert(
            new ReplacementPlan(asTyped.Length, text.Text, boundary, text.Candidates is [var only] ? only.Layout.Id : null, expectedText: asTyped));
    }

    /// <summary>
    /// The as-typed text's score (step 6): the best of its readings in the current language, its own as-typed core and
    /// each eligible candidate's, so that a reading that is a word of the current language weighs against every text
    /// candidate. Math.Max keeps a NaN.
    /// </summary>
    private double ScoreOfAsTyped(string asTypedCore, Source source, List<TextCandidate> texts)
    {
        double score = Score(asTypedCore, source.Layout.Language, source.Pack);
        foreach (TextCandidate text in texts)
        {
            foreach (Candidate candidate in text.Candidates)
            {
                score = Math.Max(score, Score(candidate.AsTypedCore, source.Layout.Language, source.Pack));
            }
        }

        return score;
    }

    /// <summary>A text candidate's score (step 6): the best of its layouts, its core's rendering in each one's language. Math.Max keeps a NaN.</summary>
    private double ScoreOf(TextCandidate text)
    {
        double score = double.NegativeInfinity;
        foreach (Candidate candidate in text.Candidates)
        {
            score = Math.Max(score, Score(candidate.Word, candidate.Layout.Language, candidate.Pack));
        }

        return score;
    }

    private double Score(string word, string language, Pack pack) => _scorer.Score(word, language, pack.Lexicon, pack.CharModel);

    /// <summary>
    /// A layout as a candidate: another installed layout of a language enabled in the settings and with a pack, which types
    /// every key and other text than the as-typed text; converting to a layout that types the same text would change only
    /// the layout. <see langword="null"/> for any other layout.
    /// </summary>
    private Candidate? CandidateOf(LayoutInfo layout, ReadOnlySpan<Keystroke> keys, Source source, string asTyped)
    {
        if (layout.Id == source.Layout.Id
            || !enabledLanguages.Contains(layout.Language)
            || PackOf(layout.Language) is not { } pack
            || Segmentation.Interpret(keys, layout.Map) is not { } reading)
        {
            return null;
        }

        string rendering = Rendering.Render(keys, layout.Map)!;
        if (rendering == asTyped)
        {
            return null;
        }

        ReadOnlySpan<Keystroke> core = keys[reading.Core];
        return new Candidate(layout, pack, reading, rendering, AsTypedCore: Rendering.Render(core, source.Layout.Map)!, Word: Rendering.Render(core, layout.Map)!);
    }

    /// <summary>
    /// Judges a candidate the token filter passed, in the order of the steps: its as-typed core, its core keys rendered in
    /// the current layout, by the length rule (step 2) and the veto (step 4); then the exceptions, on its core keys, and
    /// eligibility, on its core's rendering (step 5).
    /// </summary>
    /// <returns>Why the candidate is dropped; <see langword="null"/> when it is eligible.</returns>
    private NoActionReason? Judge(Candidate candidate, ReadOnlySpan<Keystroke> keys, Source source)
    {
        if (IsShort(candidate.AsTypedCore))
        {
            return NoActionReason.ShortWord;
        }

        if (IsWordOf(source, candidate.AsTypedCore))
        {
            return NoActionReason.Veto;
        }

        if (_userData.HasException(keys[candidate.Reading.Core], source.Layout.Language, candidate.Layout.Language))
        {
            return NoActionReason.Exception;
        }

        return candidate.Pack.Lexicon.TryGetFrequency(candidate.Word, out _) || _userData.ContainsWord(candidate.Layout.Language, candidate.Word)
            ? null
            : NoActionReason.NotEligible;
    }

    /// <summary>
    /// The veto's test (ADR-0005): whether a core is a word of the current language, in its lexicon at the minimum veto
    /// frequency or more, or in its user lexicon.
    /// </summary>
    private bool IsWordOf(Source source, string core) =>
        (source.Pack.Lexicon.TryGetFrequency(core, out byte frequencyClass) && frequencyClass >= source.Pack.Facts.MinVetoFreq)
        || _userData.ContainsWord(source.Layout.Language, core);

    /// <summary>
    /// A language's pack: its lexicon, facts and character model. A language without one of them has no pack: its layouts
    /// are no candidates, and where it is the current language its text can be neither ruled out as a word nor scored.
    /// </summary>
    private Pack? PackOf(string language) =>
        lexicons.LexiconFor(language) is { } lexicon
        && lexicons.LanguageInfoFor(language) is { } facts
        && lexicons.CharModelFor(language) is { } charModel
            ? new Pack(lexicon, facts, charModel)
            : null;

    /// <summary>The packs of the installed layouts' languages.</summary>
    private IEnumerable<ILanguageInfo> PacksOf(IReadOnlyList<LayoutInfo> installed) =>
        installed.Select(layout => lexicons.LanguageInfoFor(layout.Language)).OfType<ILanguageInfo>();

    /// <summary>A language's pack: what the policy reads of it.</summary>
    private readonly record struct Pack(ILexicon Lexicon, ILanguageInfo Facts, ICharModel CharModel);

    /// <summary>The current layout, the layout the token was typed in, with its language's pack.</summary>
    private readonly record struct Source(LayoutInfo Layout, Pack Pack);

    /// <summary>
    /// A candidate layout with its language's pack, its interpretation, its rendering of the keys, and its core keys
    /// rendered in the current layout (its as-typed core) and in the candidate layout (its word).
    /// </summary>
    private readonly record struct Candidate(LayoutInfo Layout, Pack Pack, Interpretation Reading, string Rendering, string AsTypedCore, string Word);

    /// <summary>The rendering of one or more eligible candidates (ADR-0026: text candidate).</summary>
    private sealed record TextCandidate(string Text, List<Candidate> Candidates);
}
