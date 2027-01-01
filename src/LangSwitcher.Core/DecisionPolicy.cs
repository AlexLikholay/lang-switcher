using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Decides what to do with a token at a held boundary (ARCHITECTURE §5.4): the hard rules (ticket 023), then the scores
/// and the threshold sets (ticket 024), on the token's interpretations (step 1, ticket 021). Each rule that leaves
/// nothing to convert ends in its <see cref="NoActionReason"/>:
/// <list type="number">
/// <item>
/// The preconditions: the app profile does not disable the application and the focus is no password field
/// (<c>NotActive</c>), the focus has positive evidence of no password field or its profile allows an unknown status
/// (<c>PasswordUnknown</c>, ADR-0024, ticket 031), the current layout is installed, the token is complete and has no dead
/// key there, the current language has a pack (lexicon, facts and character model), and the current layout types every
/// key.
/// </item>
/// <item>The length rule (step 2) on the as-typed core: at most 2 characters is a short word.</item>
/// <item>
/// The candidates: the other installed layouts of a language enabled in the settings and with a pack that type every key,
/// and other text than the as-typed text. The token filter (step 3, ticket 022) judges each.
/// </item>
/// <item>
/// The veto (step 4) on the as-typed core: a word of the current language, in its lexicon at the pack's minimum veto
/// frequency or more, or in its user lexicon. Else, a word of another enabled language with a pack, by the same test in
/// that language, stays as typed too (<c>OtherLanguageWord</c>, ADR-0036): the text on screen is a word.
/// </item>
/// <item>
/// Each candidate left is judged on its core keys (step 5): rendered in the current layout, its as-typed core, they must
/// type more than 2 characters (step 2), no word of the current language (step 4) and no word of another enabled language
/// (ADR-0036); no exception may forbid the conversion direction for them (ADR-0025); rendered in the candidate layout, they must type a word of its language's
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
/// each layout's language with that language's context prior; the as-typed text as the best of its readings in the
/// current language, its own as-typed core and each eligible candidate's, with the current language's prior. The best text
/// converts when its Evidence, its score less the as-typed text's, is at least the set's <c>T_act</c>, and its Margin, its
/// score less the second text's (+∞ with one text), at least <c>T_margin</c>; a score that is not a number fails both.
/// </item>
/// <item>
/// The same-script tie-break (step 8, ticket 025), where only the Margin falls short: of the best text and the second,
/// when their layouts are of one script, the one of the language with more labels in the context history, else the one
/// of the last manual layout of that script. The text it picks must reach <c>T_act</c> itself and score at least
/// <c>T_margin</c> over every text but the one it tied with. The whole token is replaced with the text, edges included,
/// and the layout is switched when the text candidate has one layout, or when the tie-break tells which of its layouts.
/// </item>
/// <item>
/// The retroactive pair correction (step 9, ticket 030), where the setting is on: a conversion extends to the short word
/// right before the token, one Space away, when its rendering in the target language is a word, its as-typed text is
/// none of the current language, and it meets the <c>pair</c> threshold set; then to the one before that, up to four
/// (ADR-0057, ticket 113).
/// </item>
/// <item>
/// The typo stage (ARCHITECTURE §5.7 steps 1–2, ticket 081), where the rules above left the token alone after the
/// preconditions: the typo candidates of the current language, one edit away, or the first hard rule of ADR-0035 that
/// rules them out, counted as its <see cref="TypoReason"/>. Where the typo mode is <see cref="TypoMode.Hint"/> or
/// <see cref="TypoMode.Auto"/>, they are scored (§5.7 steps 3–5, ticket 082): the best one is a typo correction in
/// <c>Auto</c> where it meets the auto set of its path, else a typo hint where it meets <c>typo.hint</c>; otherwise the
/// decision stays §5.4's, and why the best one is neither is counted. Ticket 083 adds combined candidates: each candidate
/// layout's rendering edited once, in one Margin with the current language's, decided with the <c>combined</c> sets and
/// switching the layout as a conversion does.
/// </item>
/// <item>
/// A Space typed one key early or late (ARCHITECTURE §5.7 step 10, ADR-0076), where no layout conversion was made: the token and the one
/// before it, corrected together (<see cref="DecideMovedSpace"/>).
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
/// <param name="diagnostics">
/// Where the token filter's reason for each candidate it blocks is counted, content-free (<see cref="TokenFilterReason"/>,
/// ticket 026).
/// </param>
/// <param name="retroactivePair">Whether the retroactive pair correction is on (step 9, ticket 030); off by default here, where the engine
/// passes the setting (<see cref="EngineSettings.RetroactivePairCorrection"/>, on by default).</param>
/// <param name="observer">Sees each decision with the terms of its scores (ticket 052); none by default.</param>
/// <param name="typoMode">
/// What typo correction does (ticket 082); <see cref="TypoMode.Off"/> by default here, where the engine passes the setting
/// (<see cref="EngineSettings.TypoMode"/>, <see cref="TypoMode.Hint"/> by default).
/// </param>
internal sealed partial class DecisionPolicy(
    ILexiconProvider lexicons,
    IUserStore userData,
    IReadOnlySet<string> enabledLanguages,
    Thresholds thresholds,
    IDiagnosticsSink diagnostics,
    bool retroactivePair = false,
    IDecisionObserver? observer = null,
    TypoMode typoMode = TypoMode.Off)
{
    /// <summary>Creates the policy; it counts nothing.</summary>
    /// <param name="lexicons">The packs of the languages that have one: lexicons, facts and character models.</param>
    /// <param name="userData">The user's own data: user lexicon and exceptions.</param>
    /// <param name="enabledLanguages">The languages enabled in the settings: only their layouts are candidates.</param>
    /// <param name="thresholds">The weights of the scores and the threshold sets.</param>
    internal DecisionPolicy(ILexiconProvider lexicons, IUserStore userData, IReadOnlySet<string> enabledLanguages, Thresholds thresholds)
        : this(lexicons, userData, enabledLanguages, thresholds, NoDiagnostics.Instance)
    {
    }

    private readonly IDiagnosticsSink _diagnostics = diagnostics;
    private readonly bool _retroactivePair = retroactivePair;
    private readonly IDecisionObserver? _observer = observer;
    private readonly TypoMode _typoMode = typoMode;

    /// <summary>What typo correction does (ticket 082); the engine makes a policy anew when it changes (ticket 093).</summary>
    internal TypoMode TypoMode => _typoMode;

    /// <summary>The edit term of each layout map typo candidates were scored in (ticket 082).</summary>
    private readonly Dictionary<LayoutId, TypoEditTerm> _editTerms = [];

    /// <summary>The token of the decision being made as the scores saw it, for the observer; the policy decides on one thread.</summary>
    private ScoredToken? _scored;

    /// <summary>The short words the retroactive pair judged for the decision being made, the nearest first, as its thresholds saw them, for the observer.</summary>
    private List<ScoredPair> _pairs = [];

    /// <summary>What the typo stage found for the decision being made, for the observer (ticket 081).</summary>
    private TypoStage? _typo;

    /// <summary>Whether the context history of the decision being made has the label of a telling word (ADR-0079).</summary>
    private bool _hasTellingWord;

    /// <summary>The index of the typo text the last typo decision was of, in <see cref="_scored"/>'s <see cref="ScoredToken.Typos"/>.</summary>
    private int _bestTypo;

    /// <summary>The typo candidates' generator of each language, for its pack's facts (ticket 081).</summary>
    private readonly Dictionary<string, TypoCandidates> _typoCandidates = new(StringComparer.Ordinal);

    /// <summary>The fewest letters (Unicode scalars) of a core typo correction edits (ADR-0035).</summary>
    private const int TypoMinLetters = 5;

    /// <summary>The most typo texts a conversion cycle has (ADR-0035).</summary>
    private const int MaxCycleTypoTexts = 3;

    /// <summary>No last manual layout: the cycle's typo texts need none, as §5.4's scores only tell whether a text candidate exists.</summary>
    private static readonly IReadOnlyDictionary<string, ManualLayout> _noManualLayouts = new Dictionary<string, ManualLayout>();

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
    /// <param name="profile">The app profile of the focused application (ticket 031).</param>
    /// <param name="contextHistory">
    /// The languages of the labels of the context history of the focus the token was typed in, oldest first; none at
    /// session start or once it expired.
    /// </param>
    /// <param name="lastManualLayouts">The last manual layout of each script that has one, by the script's name.</param>
    /// <param name="previous">
    /// The token before it, the buffer's previous token before the boundary ended this one (ticket 030); none by default.
    /// </param>
    /// <param name="earlier">The tokens before that one, the nearest first, each one Space from the next (ADR-0057); none by default.</param>
    /// <param name="previousText">The text on screen for the token before it (ADR-0076); none where the engine does not know it.</param>
    /// <param name="hasTellingWord">Whether one of the labels is that of a telling word typed since the user's own last switch (ADR-0079).</param>
    /// <returns>The decision.</returns>
    internal Decision Decide(
        Token token,
        LayoutId current,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts,
        Token previous = default,
        IReadOnlyList<EndedToken>? earlier = null,
        string? previousText = null,
        bool hasTellingWord = false)
    {
        _hasTellingWord = hasTellingWord;
        _scored = null;
        _pairs = [];
        _typo = null;
        Decision decision = DecideOnce(token, current, installed, focus, profile, contextHistory, lastManualLayouts, previous, earlier ?? [], previousText);
        if (decision is Decision.NoAction { Reason: NoActionReason.OtherLanguageWord } stays && _retroactivePair)
        {
            decision = DecideTellingWord(stays, token, installed.First(layout => layout.Id == current), installed, focus, profile, contextHistory, lastManualLayouts, previous, earlier ?? []);
        }

        _observer?.Decided(decision, _scored, _pairs, _typo, contextHistory, lastManualLayouts);
        return decision;
    }

    /// <summary>
    /// A word that stays as one of another enabled language (ADR-0036): where it is a telling word (ADR-0079), the words before it go to its language (ADR-0080, ticket 139), as before a
    /// conversion to it (<see cref="WithPair"/>). Its own text is typed again as it is, and the layout follows. It holds only where the text read shows that the run stands alone.
    /// </summary>
    /// <returns>The conversion of the words before it, or <c>stays</c>.</returns>
    private Decision DecideTellingWord(
        Decision.NoAction stays,
        Token token,
        LayoutInfo current,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts,
        Token previous,
        IReadOnlyList<EndedToken> earlier)
    {
        if (ToldBy(token.Keys, current, installed, contextHistory, lastManualLayouts) is not { } told)
        {
            return stays;
        }

        string text = Rendering.Render(token.Keys, current.Map)!;
        var word = new Decision.Convert(
            told.TargetLanguage, new ReplacementPlan(text.Length, text, token.Boundary, TargetLayoutOf(told), expectedText: text), ThresholdSetId.TwinWord) { OfTellingWord = true };
        Decision.Convert conversion = WithPair(word, told, previous, earlier, new Source(current, PackOf(current.Language)!.Value), installed, focus, profile, contextHistory);
        return conversion.Pair is null ? stays
            : conversion.Otherwise is Decision.Convert { Pair: not null } ? conversion
            : conversion with { Otherwise = stays, Place = RequiredPlace.StandsAlone };
    }

    /// <summary>
    /// What a telling word tells (ADR-0079, <see cref="LanguageToldBy"/>) as a conversion to it would: its language, and the layouts of it that type the word with the same keys, narrowed as a
    /// text candidate's.
    /// </summary>
    /// <returns>The choice; <see langword="null"/> where the word tells no language or no such layout types it.</returns>
    internal ScoreChoice.Convert? ToldBy(
        ReadOnlySpan<Keystroke> keys, LayoutInfo current, IReadOnlyList<LayoutInfo> installed, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (LanguageToldBy(keys, current, installed) is not { } told || PackOf(told) is not { } pack)
        {
            return null;
        }

        string text = Rendering.Render(keys, current.Map)!;
        List<ScoredLayout> layouts = [];
        foreach (LayoutInfo layout in installed)
        {
            if (layout.Language == told && Rendering.Render(keys, layout.Map) == text)
            {
                layouts.Add(new ScoredLayout(layout.Id, told, pack.Facts.Script, TermsOf(text, told, pack)));
            }
        }

        return layouts.Count == 0
            ? null
            : new ScoreChoice.Convert(0, ScoredToken.Narrow([.. layouts], new ScoreContext(_thresholds.Weights, contextHistory), lastManualLayouts).Layouts, told);
    }

    /// <summary>
    /// <see cref="Decide"/>, but for the observer: it leaves the token as the scores saw it in <see cref="_scored"/>, and the
    /// retroactive pair's short words as its thresholds saw them in <see cref="_pairs"/>, where they were reached.
    /// </summary>
    private Decision DecideOnce(
        Token token,
        LayoutId current,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        string? previousText)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;

        // The preconditions (ADR-0010, ADR-0024, ticket 031): an application the profile disables, a password field, and a
        // password status that is unknown where the profile does not allow it.
        if (profile.IsDisabled || focus.PasswordStatus == PasswordStatus.Password)
        {
            return NoAction(NoActionReason.NotActive);
        }

        if (!profile.AllowsAutomaticCorrection(focus.PasswordStatus))
        {
            return NoAction(NoActionReason.PasswordUnknown);
        }

        if (installed.FirstOrDefault(layout => layout.Id == current) is not { } currentLayout)
        {
            return NoAction(NoActionReason.UnknownLayout);
        }

        if (token.IsIncomplete)
        {
            return NoAction(NoActionReason.Incomplete);
        }

        if (token.IsManual)
        {
            return NoAction(NoActionReason.ManuallyConverted);
        }

        if (token.IsUndone)
        {
            return NoAction(NoActionReason.Undone);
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

        string asTypedCore = Rendering.Render(keys[own.Core], currentLayout.Map)!;
        var source = new Source(currentLayout, currentPack);
        var filter = new TokenFilter(keys, currentLayout.Map, PacksOf(installed));
        List<Candidate> candidates = [];
        Decision decision = DecideRendered(
            token, asTypedCore, source, filter, installed, focus, profile, contextHistory, lastManualLayouts, previous, earlier, candidates, out bool word, out bool exactCandidate);
        if (keys.Length == 1)
        {
            // One letter (ADR-0081): no leading key, no typo and no moved Space.
            return decision;
        }

        if (decision is Decision.NoAction { Reason: NoActionReason.ShortWord or NoActionReason.Veto or NoActionReason.SharedWord or NoActionReason.OtherLanguageWord } stays)
        {
            decision = DecideLeadingLetterKey(stays, token, asTypedCore, source, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
        }

        // Typo correction (ARCHITECTURE §5.7, tickets 081 and 083) where §5.4 left the token alone.
        if (decision is Decision.NoAction noAction)
        {
            List<Candidate> combinedLayouts = [];
            // A capitalised word may be the first of its field or line, a sentence start (ADR-0074): only reading the text tells, and only a correction reads it.
            bool mayStartALine = token.SentenceStart == SentenceStart.WhereNothingIsBefore && focus.CanReadText && profile.TypoModeFor(_typoMode) == TypoMode.Auto;
            _typo = TypoStageOf(keys, asTypedCore, source, filter, focus, word, exactCandidate, previous, candidates, combinedLayouts, caseRule: !mayStartALine);
            if (_typo.Reason is { } reason)
            {
                _diagnostics.Count(reason);
            }
            else if (profile.TypoModeFor(_typoMode) is TypoMode.Hint or TypoMode.Auto)
            {
                Decision typo = DecideTypo(noAction, _typo, combinedLayouts, keys, own, asTypedCore, source, focus, profile, contextHistory, lastManualLayouts, token.Boundary, previous, earlier, installed);
                decision = !mayStartALine || !IsOfATitleCaseCore(typo) ? typo
                    : typo is Decision.Convert correction ? correction with { Otherwise = noAction }
                    : noAction;
            }
        }

        // A Space typed one key early or late (ADR-0076), where the token's own keys type no word in another layout.
        return !exactCandidate && decision is not Decision.Convert { Kind: CorrectionKind.Layout }
            ? DecideMovedSpace(decision, token, asTypedCore, word, source, installed, focus, profile, contextHistory, lastManualLayouts, previous, previousText)
            : decision;
    }

    /// <summary>Whether a typo decision edits a core in Title case, which only a sentence start lets it (ADR-0035, ADR-0074).</summary>
    private bool IsOfATitleCaseCore(Decision typo) =>
        typo is Decision.Convert or Decision.Hint && _scored!.Typos[_bestTypo][0].TitleCase;

    /// <summary>
    /// Scores a token's typo texts (ARCHITECTURE §5.7 steps 3–5, tickets 082 and 083) and turns the best into what the typo mode
    /// applies: a correction in <see cref="TypoMode.Auto"/> where it meets its auto set, a typo hint where it meets its hint
    /// set, else §5.4's decision, with why it is neither counted. Each typo candidate types the whole token, its edges kept,
    /// in its layout: the current layout's for a typo of the current language, the candidate layout's for a combined
    /// candidate, whose edit term is judged in that layout's map. Candidates that type one text are one text (ADR-0026). A
    /// combined text decides with the combined sets. The auto set's path is §5.4 step 7's: verified where the profile's set is
    /// a verified one, unverified where it is not or the core is in ALL CAPS; where the profile requires verification the
    /// text cannot give, the verified set, which the engine's verification then stops (§5.5 step 2). The layout is switched as
    /// a conversion switches it (§5.4 step 8): to the one layout the text's layouts narrow to, unless it is the current one.
    /// The undo of a combined correction records the layout exceptions of its candidate layouts (§5.6). A combined correction and its hint take the short words before the token, where
    /// the pair is on (ADR-0072).
    /// </summary>
    private Decision DecideTypo(
        Decision.NoAction noAction,
        TypoStage stage,
        List<Candidate> combinedLayouts,
        ReadOnlySpan<Keystroke> keys,
        Interpretation own,
        string asTypedCore,
        Source source,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts,
        BoundaryKind boundary,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed)
    {
        string language = source.Layout.Language;
        TypoTexts typos = TypoTextsOf(stage, combinedLayouts, keys, own, asTypedCore, source, installed);
        bool unverified = profile.ThresholdSetFor(focus.CanReadText, TokenFilter.IsAllCaps(asTypedCore))
            is ThresholdSetId.NormalUnverified or ThresholdSetId.StrictUnverified;
        _scored = new ScoredToken(language, [TermsOf(asTypedCore, language, source.Pack)], [], unverified ? ThresholdSetId.TypoAutoUnverified : ThresholdSetId.TypoAutoVerified)
        {
            Typos = [.. typos.Scored.Select(text => text.ToArray())],
            TypoRivals = [.. typos.Rivals],
            Twins = TypoTwinsOf(typos, language, installed),
        };

        TypoChoice choice = _scored.ChooseTypo(_thresholds.Weights, _thresholds.Typo, _thresholds.Combined, contextHistory);
        if (choice is TypoChoice.None none)
        {
            _diagnostics.Count(none.Reason);
            return noAction;
        }

        int best = choice is TypoChoice.Auto auto ? auto.Typo : ((TypoChoice.Hint)choice).Typo;
        _bestTypo = best;
        string asTyped = Rendering.Render(keys, source.Layout.Map)!;
        (ScoredLayout[] layouts, string? targetLanguage) = _scored.LayoutsOfTypo(best, _thresholds.Weights, contextHistory, lastManualLayouts);
        LayoutId? targetLayout = layouts is [var only] && only.Layout != source.Layout.Id ? only.Layout : null;
        var word = new TypoWord(language, asTypedCore);
        bool corrects = choice is TypoChoice.Auto && profile.TypoModeFor(_typoMode) == TypoMode.Auto;
        bool combined = _scored.IsCombined(best);
        ThresholdSetId set = !combined ? _scored.Set : unverified ? ThresholdSetId.CombinedAutoUnverified : ThresholdSetId.CombinedAutoVerified;
        var conversion = new Decision.Convert(
            targetLanguage,
            new ReplacementPlan(asTyped.Length, typos.Texts[best], boundary, targetLayout, expectedText: asTyped),
            set,
            Kind: CorrectionKind.Typo,
            CombinedExceptions: combined ? CombinedExceptionsOf(typos.Candidates[best], keys, language) : null,
            TypoException: word);
        if (combined && _retroactivePair)
        {
            // The short words before it (ADR-0072). The observer's are those of the layout conversions.
            int judged = _pairs.Count;
            conversion = WithPair(conversion, new ScoreChoice.Convert(best, layouts, targetLanguage), previous, earlier, source, installed, focus, profile, contextHistory, provenOnly: !corrects);
            _pairs.RemoveRange(judged, _pairs.Count - judged);
        }

        return corrects ? conversion : HintOf(noAction.Reason, conversion, conversion.Plan.ExpectedText, conversion.Plan.TargetLayout);
    }

    /// <summary>A correction as a typo hint: accepting it types the plan's text in place of what is on screen, its short words and mistyped word included.</summary>
    private static Decision.Hint HintOf(NoActionReason reason, Decision.Convert correction, string onScreen, LayoutId? targetLayout) =>
        new(reason, onScreen, correction.Plan.Text, correction.TargetLanguage, targetLayout, correction.TypoException!) { TokenText = correction.TokenText };

    /// <summary>The layout exceptions of a combined text (ticket 083): the core keys of each candidate layout of it, from the current language to its own.</summary>
    private static List<UndoException> CombinedExceptionsOf(List<TypoText> candidates, ReadOnlySpan<Keystroke> keys, string language)
    {
        List<UndoException> exceptions = [];
        foreach (TypoText candidate in candidates)
        {
            if (candidate.Combined is { } layout && !Holds(exceptions, keys[layout.Reading.Core], layout.Layout.Language))
            {
                exceptions.Add(new UndoException(keys[layout.Reading.Core].ToArray(), language, layout.Layout.Language));
            }
        }

        return exceptions;
    }

    /// <summary>
    /// A token's typo texts (tickets 082 and 083): each typo candidate types the whole token, its edges kept, in its layout:
    /// the current layout's for a typo of the current language, the candidate layout's for a combined candidate, whose edit
    /// term is judged in that layout's map. Candidates that type one text are one text (ADR-0026), in the stage's order. With the
    /// <paramref name="installed"/> layouts, their rivals too (ADR-0074): the fixes in another enabled language whose layout types the as-typed text, which is no candidate
    /// layout, but for the texts already there.
    /// </summary>
    private TypoTexts TypoTextsOf(
        TypoStage stage, List<Candidate> combinedLayouts, ReadOnlySpan<Keystroke> keys, Interpretation own, string asTypedCore, Source source, IReadOnlyList<LayoutInfo> installed)
    {
        var typos = new TypoTexts();
        string language = source.Layout.Language;
        string before = Rendering.Render(keys[..own.Leading], source.Layout.Map)!;
        string after = Rendering.Render(keys[(own.Length - own.Trailing)..], source.Layout.Map)!;
        TypoEditTerm editTerm = EditTermOf(source.Layout);
        int pair = KeysTogether.PairIn(keys[own.Core], asTypedCore);
        for (int i = 0; i < stage.Candidates.Count; i++)
        {
            TypoCandidate candidate = stage.Candidates[i];
            double edit = editTerm.Of(asTypedCore, candidate);
            typos.Add(
                before + candidate.Word + after,
                new ScoredTypo(
                    new ScoredLayout(source.Layout.Id, language, source.Pack.Facts.Script, TermsOf(candidate.Word, language, source.Pack)),
                    edit,
                    Candidate: i,
                    Letters: Scalars(asTypedCore),
                    TitleCase: IsTitleCase(asTypedCore),
                    Together: KeysTogether.Explains(candidate, edit, pair)),
                new TypoText(source.Layout, own.Core, candidate.Word, Combined: null));
        }

        for (int i = 0; i < stage.Combined.Count; i++)
        {
            (Candidate layout, TypoCandidate candidate) = (combinedLayouts[i], stage.Combined[i].Candidate);
            Interpretation reading = layout.Reading;
            double edit = EditTermOf(layout.Layout).Of(layout.Word, candidate);
            string text = Rendering.Render(keys[..reading.Leading], layout.Layout.Map)
                + candidate.Word
                + Rendering.Render(keys[(reading.Length - reading.Trailing)..], layout.Layout.Map);
            typos.Add(
                text,
                new ScoredTypo(
                    new ScoredLayout(layout.Layout.Id, layout.Layout.Language, layout.Pack.Facts.Script, TermsOf(candidate.Word, layout.Layout.Language, layout.Pack)),
                    edit,
                    Combined: true,
                    Candidate: stage.Candidates.Count + i,
                    Letters: Scalars(layout.Word),
                    TitleCase: IsTitleCase(layout.Word),
                    Together: KeysTogether.Explains(candidate, edit, KeysTogether.PairIn(keys[reading.Core], layout.Word))),
                new TypoText(layout.Layout, reading.Core, candidate.Word, layout));
        }

        string asTyped = before + asTypedCore + after;
        foreach (LayoutInfo layout in installed)
        {
            if (layout.Language == language
                || !enabledLanguages.Contains(layout.Language)
                || typos.Rivals.Exists(rival => rival.Layout.Language == layout.Language)
                || PackOf(layout.Language) is not { } pack
                || Rendering.Render(keys, layout.Map) != asTyped
                || Segmentation.Interpret(keys, layout.Map) is not { } reading)
            {
                continue;
            }

            string core = Rendering.Render(keys[reading.Core], layout.Map)!;
            foreach (TypoCandidate candidate in GeneratorOf(layout.Language, pack.Facts).Of(core, pack.Lexicon, _userData, layout.Language))
            {
                string text = Rendering.Render(keys[..reading.Leading], layout.Map) + candidate.Word + Rendering.Render(keys[(reading.Length - reading.Trailing)..], layout.Map);
                if (!typos.Texts.Contains(text))
                {
                    typos.Rivals.Add(new ScoredTypo(
                        new ScoredLayout(layout.Id, layout.Language, pack.Facts.Script, TermsOf(candidate.Word, layout.Language, pack)),
                        EditTermOf(layout).Of(core, candidate)));
                }
            }
        }

        return typos;
    }

    /// <summary>The unseen twins of a token's typo texts (ADR-0074): the enabled languages of the installed layouts, other than the current one, that no text has a layout of.</summary>
    private ScoredTwin[] TypoTwinsOf(TypoTexts typos, string language, IReadOnlyList<LayoutInfo> installed) =>
        [.. installed
            .Where(layout => layout.Language != language
                && enabledLanguages.Contains(layout.Language)
                && !typos.Scored.Exists(text => text.Exists(typo => typo.Layout.Language == layout.Language)))
            .Select(layout => PackOf(layout.Language) is { } pack ? new ScoredTwin(layout.Language, pack.Facts.Script) : default)
            .Where(twin => twin.Language is not null)
            .Distinct()];

    /// <summary>The edit term of a layout's map (ticket 082), kept while the layout keeps its map.</summary>
    private TypoEditTerm EditTermOf(LayoutInfo layout)
    {
        if (!_editTerms.TryGetValue(layout.Id, out TypoEditTerm? editTerm) || !ReferenceEquals(editTerm.Map, layout.Map))
        {
            editTerm = new TypoEditTerm(layout.Map);
            _editTerms[layout.Id] = editTerm;
        }

        return editTerm;
    }

    /// <summary>
    /// The rest of <see cref="DecideOnce"/> once the preconditions held: the length rule, the candidates, the veto, the scores
    /// and the thresholds (§5.4 steps 2 to 9). For the typo stage: <c>word</c> tells whether the veto's test found the
    /// as-typed core a word of the current language or of another enabled one (ADR-0036), <c>exactCandidate</c> whether a
    /// text candidate was left after step 5, whatever the thresholds decided; <c>candidates</c> gets every candidate layout
    /// (step 5's candidate set, the filter's verdict aside), in the installed order, for combined correction (ticket 083).
    /// </summary>
    private Decision DecideRendered(
        Token token,
        string asTypedCore,
        Source source,
        TokenFilter filter,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        List<Candidate> candidates,
        out bool word,
        out bool exactCandidate)
    {
        (word, exactCandidate) = (false, false);
        ReadOnlySpan<Keystroke> keys = token.Keys;
        LayoutInfo currentLayout = source.Layout;

        // Step 2 on the as-typed core: a short word stays, unless a candidate types a listed short word (ADR-0049), or, at a
        // sentence start, a sentence-start word (ADR-0056), for which the as-typed core may be a word of the current language.
        ShortWordList? list = null;
        string asTyped = Rendering.Render(keys, currentLayout.Map)!;
        if (IsShort(asTypedCore) && (list = ListFor(token, asTypedCore, source, installed, focus, profile)) is null)
        {
            return DecideShortWord(token, asTypedCore, asTyped, source, filter, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
        }

        bool atSentenceStart = list == ShortWordList.SentenceStart;
        bool vetoed = !atSentenceStart && IsWordOf(source, asTypedCore);
        bool otherLanguageWord = !vetoed && IsWordOfAnotherEnabledLanguage(source.Layout.Language, asTypedCore);
        word = vetoed || otherLanguageWord;
        bool anyCandidate = false;
        bool anyPassedTheFilter = false;
        NoActionReason? lastStepReached = null;
        List<TextCandidate> texts = [];
        List<ScoredTwin> candidateLanguages = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, keys, source, asTyped) is not { } candidate)
            {
                continue;
            }

            anyCandidate = true;
            candidates.Add(candidate);
            candidateLanguages.Add(new ScoredTwin(layout.Language, candidate.Pack.Facts.Script));
            if (filter.Judge(layout.Map, candidate.Pack.Facts) is { } blocked)
            {
                _diagnostics.Count(blocked);
                continue;
            }

            anyPassedTheFilter = true;
            if (vetoed || otherLanguageWord)
            {
                // The veto on the as-typed core, or a word of another enabled language, ends the decision, unless the filter
                // blocked every candidate.
                continue;
            }

            if (Judge(candidate, keys, source, shortWord: list is { } ofList && IsListed(candidate, source, ofList), mayBeWord: atSentenceStart) is { } reason)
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
            return NoAction(vetoed ? VetoOf(source, asTypedCore) : otherLanguageWord ? NoActionReason.OtherLanguageWord : NoActionReason.NoCandidate);
        }

        if (!anyPassedTheFilter)
        {
            return NoAction(NoActionReason.Filtered);
        }

        if (vetoed)
        {
            Decision decided = DecideVetoed(token, asTypedCore, asTyped, listed: list == ShortWordList.Short, source, candidates, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
            if (decided is Decision.Convert { Otherwise: not Decision.NoAction })
            {
                return decided;
            }

            // Where the veto holds, now or once the text read shows no sentence start, the word may still give way to its twin (ADR-0070).
            ScoredToken? scored = _scored;
            Decision twin = DecideTwin(VetoOf(source, asTypedCore), token, asTypedCore, asTyped, source, candidates, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
            if (decided is not Decision.Convert conversionAtSentenceStart)
            {
                return twin;
            }

            _scored = scored;
            return conversionAtSentenceStart with { Otherwise = twin };
        }

        if (otherLanguageWord)
        {
            return DecideBlocked(NoActionReason.OtherLanguageWord, token, asTypedCore, asTyped, source, candidates, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
        }

        if (texts.Count == 0)
        {
            return NoAction(lastStepReached!.Value);
        }

        exactCandidate = true;

        // Steps 7 and 10: the threshold set of the profile, the verification path and the case; a listed short word's own, normal.verified for a sentence-start word.
        if ((list switch
            {
                ShortWordList.Short => ThresholdSetId.ShortVerified,
                ShortWordList.SentenceStart => ThresholdSetId.ShortAtSentenceStart,
                _ => profile.ThresholdSetFor(focus.CanReadText, TokenFilter.IsAllCaps(asTypedCore)),
            }) is not { } set)
        {
            return NoAction(NoActionReason.VerificationRequired);
        }

        // Steps 6 to 8 on the scores' terms, which the observer sees too (ticket 052).
        _scored = ScoredTokenOf(asTypedCore, source, texts, set) with
        {
            Twins = TwinsOf(candidateLanguages, texts),
            Preferred = texts.FindIndex(text => text.Candidates.Exists(candidate => IsPreferredTwin(candidate, source))),
            IsOneLetter = keys.Length == 1,
        };
        ScoreChoice scoreChoice = _scored.Choose(_thresholds.Weights, _thresholds[set], contextHistory, lastManualLayouts);
        if (scoreChoice is not ScoreChoice.Convert choice)
        {
            return NoAction(((ScoreChoice.NoAction)scoreChoice).Reason);
        }

        Decision.Convert conversion = ConvertTo(texts[choice.Text], choice, asTyped, token.Boundary, set);
        if (list is not ShortWordList.SentenceStart)
        {
            // Step 9, after a listed short word too (ADR-0059).
            return WithWordsBefore(conversion, choice, previous, earlier, source, installed, focus, profile, contextHistory);
        }

        if (token.SentenceStart != SentenceStart.WhereNothingIsBefore)
        {
            return conversion;
        }

        // Where the text read shows no sentence start, two letters may still give way to their twin (ADR-0078).
        ScoredToken atStart = _scored;
        Decision otherwise = DecideShortWord(token, asTypedCore, asTyped, source, filter, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
        _scored = atStart;
        return conversion with { Otherwise = otherwise };
    }

    /// <summary>
    /// A short word that no list lets take the steps after the length rule (step 2): it stays, but two letters that are a word of the current language alone still give way to their twin
    /// in a message of its language (ADR-0078, <see cref="DecideTwin"/>).
    /// </summary>
    private Decision DecideShortWord(
        Token token,
        string asTypedCore,
        string asTyped,
        Source source,
        TokenFilter filter,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (!IsShortTwin(source, asTypedCore))
        {
            return NoAction(NoActionReason.ShortWord);
        }

        List<Candidate> candidates = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, token.Keys, source, asTyped) is { } candidate && filter.Judge(layout.Map, candidate.Pack.Facts) is null)
            {
                candidates.Add(candidate);
            }
        }

        return DecideTwin(NoActionReason.ShortWord, token, asTypedCore, asTyped, source, candidates, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
    }

    /// <summary>
    /// Whether a core is two letters that are a word of the current language, which may give way to its twin (ADR-0078, ticket 137); that it is one of no other language, the judgement
    /// of the candidate tells (<see cref="Judge"/>).
    /// </summary>
    private bool IsShortTwin(Source source, string core) =>
        Scalars(core) == ShortWordLength && IsWordOf(source, core);

    /// <summary>
    /// The veto on the as-typed core (step 4), but where the word gives way to its dominant twin anywhere in a message (ADR-0078), or to its preferred twin or, a short one, to a listed short word
    /// (<c>listed</c>; ADR-0063): at a sentence start; each in the
    /// normal profile, where the text can be read, not in ALL CAPS and not a word of the user lexicon, to the one text of the same
    /// keys that a pack lists for the current layout's language, a preferred twin's of its script, where that leads by the Margin of
    /// <c>normal.verified</c>; a twin only where the history has no label of the current language (<see cref="ScoredToken.Analyse"/>). For the first word of a field the veto is what holds otherwise, as for a sentence-start word (ADR-0056).
    /// The token filter blocks no such text alone: its shape rules block every candidate, and its character rules no key that types a letter in both.
    /// Where it has neither, it may still give way as any blocked word (<see cref="DecideBlocked"/>), then to a longer sentence-start word (<see cref="DecideSentenceStartWord"/>).
    /// </summary>
    private Decision DecideVetoed(
        Token token,
        string asTypedCore,
        string asTyped,
        bool listed,
        Source source,
        List<Candidate> candidates,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        Decision.NoAction veto = NoAction(VetoOf(source, asTypedCore));
        if (!MayGiveWay(source.Layout.Language, asTypedCore, focus, profile))
        {
            return veto;
        }

        List<TextCandidate> winners = [];
        bool mayStartASentence = token.SentenceStart != SentenceStart.No;
        foreach (Candidate candidate in candidates)
        {
            bool wins = listed
                ? mayStartASentence && IsListed(candidate, source, ShortWordList.Short)
                : candidate.Pack.Facts.Script == source.Pack.Facts.Script && (IsDominantTwin(candidate, source) || (mayStartASentence && IsPreferredTwin(candidate, source)));
            if (wins && candidate.AsTypedCore == asTypedCore && Judge(candidate, token.Keys, source, shortWord: listed, mayBeWord: true) is null)
            {
                AddTo(winners, candidate);
            }
        }

        if (winners is not [var winner])
        {
            Decision blocked = DecideBlocked(veto.Reason, token, asTypedCore, asTyped, source, candidates, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
            return blocked is Decision.Convert
                ? blocked
                : DecideSentenceStartWord(veto, token, asTypedCore, asTyped, source, candidates, contextHistory, lastManualLayouts);
        }

        ThresholdSetId set = listed ? ThresholdSetId.ShortAtSentenceStart : ThresholdSetId.NormalVerified;
        _scored = ScoredTokenOf(asTypedCore, source, winners, set) with { Vetoed = veto.Reason };
        if (_scored.Choose(_thresholds.Weights, _thresholds[set], contextHistory, lastManualLayouts) is not ScoreChoice.Convert choice)
        {
            return veto;
        }

        Decision.Convert conversion = ConvertTo(winner, choice, asTyped, token.Boundary, set);
        if (!listed && winner.Candidates.Exists(candidate => IsDominantTwin(candidate, source)))
        {
            return WithWordsBefore(conversion, choice, previous, earlier, source, installed, focus, profile, contextHistory);
        }

        return token.SentenceStart == SentenceStart.WhereNothingIsBefore ? conversion with { Otherwise = veto } : conversion;
    }

    /// <summary>
    /// A word of the current language alone, which the veto keeps, or of two letters the length rule (ADR-0078), that gives way to its twin (ADR-0070, ticket 127), the text the same keys type in another language of its
    /// script, in a message of the twin's language: the history is strongly it and its newest label is one of it, or it has no other label and one is a telling word's (ADR-0079), and the twin has the act of <c>normal.verified</c> over the word, without a boost of the
    /// user lexicon; under the conditions of <see cref="MayGiveWay"/>. The conversion takes the short words before it as any other.
    /// The observer sees the token whatever the history is, since a replay under other thresholds has another one; where another rule scored the token too, it sees the one that decides.
    /// </summary>
    /// <returns>The conversion, or the token kept for the reason given.</returns>
    private Decision DecideTwin(
        NoActionReason reason,
        Token token,
        string asTypedCore,
        string asTyped,
        Source source,
        List<Candidate> candidates,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (!MayGiveWay(source.Layout.Language, asTypedCore, focus, profile))
        {
            return NoAction(reason);
        }

        // The judgement of the candidate keeps one letter (step 2) and a word of the twin's language too, a shared one (ADR-0036).
        bool shortTwin = IsShortTwin(source, asTypedCore);
        List<TextCandidate> texts = [];
        foreach (Candidate candidate in candidates)
        {
            if (candidate.Layout.Language != source.Layout.Language && candidate.Pack.Facts.Script == source.Pack.Facts.Script
                && candidate.AsTypedCore == asTypedCore && Judge(candidate, token.Keys, source, shortWord: shortTwin, mayBeWord: true) is null)
            {
                AddTo(texts, candidate);
            }
        }

        if (texts.Count == 0)
        {
            return NoAction(reason);
        }

        ScoredToken twin = ScoredTokenOf(asTypedCore, source, texts, ThresholdSetId.TwinWord) with
        {
            Texts = [.. texts.Select(text => WithoutBoost(ScoredLayoutsOf(text)))],
            Vetoed = reason,
            HasTellingWord = _hasTellingWord,
        };
        if (twin.Choose(_thresholds.Weights, _thresholds[twin.Set], contextHistory, lastManualLayouts) is not ScoreChoice.Convert choice)
        {
            _scored ??= twin;
            return NoAction(reason);
        }

        _scored = twin;
        Decision.Convert conversion = ConvertTo(texts[choice.Text], choice, asTyped, token.Boundary, twin.Set);
        return WithWordsBefore(conversion, choice, previous, earlier, source, installed, focus, profile, contextHistory);
    }

    /// <summary>
    /// A word the veto keeps that gives way to a sentence-start word longer than a short word (ADR-0069, ticket 125: <c>еру</c> to <c>the</c>), under the conditions of
    /// <see cref="MayGiveWay"/>, which the caller checked: at a sentence start, where no label of the context history is of a language that has the typed word, and the listed one leads its best reading
    /// by the Margin of <c>normal.verified</c>, without a boost of the user lexicon.
    /// </summary>
    /// <returns>The conversion, for the first word of a field with the veto where the text read shows it is none; or the veto.</returns>
    private Decision DecideSentenceStartWord(
        Decision.NoAction veto,
        Token token,
        string asTypedCore,
        string asTyped,
        Source source,
        List<Candidate> candidates,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (token.SentenceStart == SentenceStart.No || OtherReadingsOf(source, asTypedCore) is not { } otherReadings
            || contextHistory.Any(label => label == source.Layout.Language || Array.Exists(otherReadings, reading => reading.Language == label)))
        {
            return veto;
        }

        List<TextCandidate> texts = [];
        foreach (Candidate candidate in candidates)
        {
            if (IsListed(candidate, source, ShortWordList.SentenceStart) && IsOfAnotherScript(candidate, source, asTypedCore)
                && Judge(candidate, token.Keys, source, mayBeWord: true, mayBeOtherWord: true) is null)
            {
                AddTo(texts, candidate);
            }
        }

        if (texts is not [var text])
        {
            return veto;
        }

        _scored = ScoredTokenOf(asTypedCore, source, texts, ThresholdSetId.NormalVerified) with
        {
            Texts = [WithoutBoost(ScoredLayoutsOf(text))],
            OtherReadings = otherReadings,
            Vetoed = veto.Reason,
        };
        if (_scored.Choose(_thresholds.Weights, _thresholds.NormalVerified, contextHistory, lastManualLayouts) is not ScoreChoice.Convert choice)
        {
            return veto;
        }

        Decision.Convert conversion = ConvertTo(text, choice, asTyped, token.Boundary, ThresholdSetId.NormalVerified);
        return token.SentenceStart == SentenceStart.WhereNothingIsBefore ? conversion with { Otherwise = veto } : conversion;
    }

    /// <summary>
    /// A blocked word (ADR-0066, ticket 123), one the veto or ADR-0036 keeps, longer than a short word: it gives way to the text the same keys type in a
    /// layout of another script, a word of its lexicon, where that has the Evidence and the Margin of <see cref="ThresholdSetId.BlockedWord"/> over the
    /// word's best reading in every enabled language that has it, each with its context prior; under the conditions of
    /// <see cref="MayGiveWay"/> in each of them. The user lexicon gives the text no boost: a word the user added needs no Evidence
    /// (ADR-0043), but the veto holds for it. The conversion takes the short words before it as any other. A short word gives way in the retroactive pair only (<see cref="TakesWord"/>).
    /// </summary>
    private Decision DecideBlocked(
        NoActionReason reason,
        Token token,
        string asTypedCore,
        string asTyped,
        Source source,
        List<Candidate> candidates,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (!MayGiveWay(source.Layout.Language, asTypedCore, focus, profile))
        {
            return NoAction(reason);
        }

        List<TextCandidate> texts = [];
        List<ScoredTwin> candidateLanguages = [];
        foreach (Candidate candidate in candidates)
        {
            candidateLanguages.Add(new ScoredTwin(candidate.Layout.Language, candidate.Pack.Facts.Script));
            if (IsOfAnotherScript(candidate, source, asTypedCore) && Judge(candidate, token.Keys, source, mayBeWord: true, mayBeOtherWord: true) is null)
            {
                AddTo(texts, candidate);
            }
        }

        return DecideToGiveWay(reason, ThresholdSetId.BlockedWord, texts, candidateLanguages, token, asTypedCore, asTyped, source, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
    }

    /// <summary>
    /// A token whose first key is a leading letter key (ADR-0067, ticket 119), one that types <c>,</c>, <c>&lt;</c>, <c>;</c> or <c>:</c> and in a layout of another script
    /// the first letter of the word (<c>,elm</c> is <c>будь</c>): the rule that kept the token judged only what is left after that key, so such a layout's candidate is judged
    /// by its own keys, and converts by <c>normal.verified</c>, after a key typed with Shift a short rest by a blocked word's set, under the conditions of <see cref="MayGiveWay"/>. What is left still weighs: the as-typed text scores as the best
    /// of its readings, with the key and without it, so that <c>,the</c> never becomes <c>беру</c>. A word in an odd case (<c>бЕру</c>) is none.
    /// A word its pack prefers (<c>був</c>, ADR-0069) needs only the Margin over it, after Shift too.
    /// </summary>
    /// <returns>The conversion, or <c>stays</c>.</returns>
    private Decision DecideLeadingLetterKey(
        Decision.NoAction stays,
        Token token,
        string asTypedCore,
        Source source,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        string asTyped = Rendering.Render(token.Keys, source.Layout.Map)!;
        if (asTyped is not [',' or '<' or ';' or ':', ..] || !MayGiveWay(source.Layout.Language, asTypedCore, focus, profile))
        {
            return stays;
        }

        List<TextCandidate> texts = [];
        List<ScoredTwin> candidateLanguages = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, token.Keys, source, asTyped) is not { } candidate)
            {
                continue;
            }

            candidateLanguages.Add(new ScoredTwin(layout.Language, candidate.Pack.Facts.Script));
            if (IsOfAnotherScript(candidate, source, asTyped[0] + asTypedCore)
                && !TokenFilter.IsCamelOrPascalCase([.. candidate.Word.EnumerateRunes()])
                && Judge(candidate, token.Keys, source) is null)
            {
                AddTo(texts, candidate);
            }
        }

        // `<br` and `<th` are tags, and `бик` and `бер` words: a short rest after the key with Shift needs what a blocked word does.
        bool preferred = texts.Exists(text => text.Candidates.Exists(candidate => IsPreferredTwin(candidate, source)));
        ThresholdSetId set = asTyped[0] is '<' or ':' && IsShort(asTypedCore) && !preferred ? ThresholdSetId.BlockedWord : ThresholdSetId.LeadingLetterKey;
        return DecideToGiveWay(
            stays.Reason, set, texts, candidateLanguages, token, asTypedCore, asTyped, source, previous, earlier, installed, focus, profile, contextHistory, lastManualLayouts);
    }

    /// <summary>
    /// Scores the texts a token may give way to (ADR-0066, ADR-0067) against its as-typed core's best reading in every enabled language that has it, each with its context
    /// prior, and converts to the one the threshold set lets through; else the token stays for the reason given.
    /// </summary>
    private Decision DecideToGiveWay(
        NoActionReason reason,
        ThresholdSetId set,
        List<TextCandidate> texts,
        List<ScoredTwin> candidateLanguages,
        Token token,
        string asTypedCore,
        string asTyped,
        Source source,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (texts.Count == 0 || OtherReadingsOf(source, asTypedCore) is not { } otherReadings)
        {
            return NoAction(reason);
        }

        _scored = ScoredTokenOf(asTypedCore, source, texts, set) with
        {
            Texts = [.. texts.Select(text => WithoutBoost(ScoredLayoutsOf(text)))],
            Twins = TwinsOf(candidateLanguages, texts),
            Preferred = texts.FindIndex(text => text.Candidates.Exists(candidate => IsPreferredTwin(candidate, source))),
            OtherReadings = otherReadings,
            Vetoed = reason,
        };
        if (_scored.Choose(_thresholds.Weights, _thresholds[set], contextHistory, lastManualLayouts) is not ScoreChoice.Convert choice)
        {
            return NoAction(reason);
        }

        Decision.Convert conversion = ConvertTo(texts[choice.Text], choice, asTyped, token.Boundary, set);
        return WithWordsBefore(conversion, choice, previous, earlier, source, installed, focus, profile, contextHistory);
    }

    /// <summary>
    /// Whether a word may give way at all (ADR-0063, ADR-0066): in the normal profile, where the text can be read, not in ALL CAPS and not a word of the
    /// language's user lexicon.
    /// </summary>
    private bool MayGiveWay(string language, string asTypedCore, FocusSnapshot focus, AppProfile profile) =>
        profile.Mode == ProfileMode.Normal && focus.CanReadText && !TokenFilter.IsAllCaps(asTypedCore) && !_userData.ContainsWord(language, asTypedCore);

    /// <summary>
    /// Whether a candidate types the as-typed core's own keys, or those with the leading letter key, in another script than the current layout's: what a blocked word
    /// (ADR-0066) or the rest after that key (ADR-0067) may give way to.
    /// </summary>
    private static bool IsOfAnotherScript(Candidate candidate, Source source, string asTypedCore) =>
        candidate.Pack.Facts.Script != source.Pack.Facts.Script && candidate.AsTypedCore == asTypedCore;

    /// <summary>
    /// A blocked word's readings in the other enabled languages that have it (ADR-0066); <see langword="null"/> where it is a word of
    /// one's user lexicon, which keeps it.
    /// </summary>
    private ScoredReading[]? OtherReadingsOf(Source source, string asTypedCore)
    {
        List<ScoredReading> readings = [];
        foreach (string language in enabledLanguages)
        {
            if (language == source.Layout.Language || PackOf(language) is not { } pack || !IsWordOf(language, pack, asTypedCore))
            {
                continue;
            }

            if (_userData.ContainsWord(language, asTypedCore))
            {
                return null;
            }

            readings.Add(new ScoredReading(language, TermsOf(asTypedCore, language, pack)));
        }

        return [.. readings];
    }

    /// <summary>Layouts whose words get no boost of the user lexicon (ADR-0066).</summary>
    private static ScoredLayout[] WithoutBoost(ScoredLayout[] layouts) =>
        [.. layouts.Select(layout => layout with { Terms = layout.Terms with { InUserLexicon = false } })];

    /// <summary>Whether a candidate's word, in lower case, is a preferred twin its pack lists for the current layout's language (ADR-0063).</summary>
    private static bool IsPreferredTwin(Candidate candidate, Source source) =>
        candidate.Pack.Facts.PreferredTwins.TryGetValue(candidate.Word.ToLowerInvariant(), out IReadOnlySet<string>? from) && from.Contains(source.Layout.Language);

    /// <summary>Whether a candidate's word, in lower case, is a dominant twin its pack lists for the current layout's language (ADR-0078).</summary>
    private static bool IsDominantTwin(Candidate candidate, Source source) =>
        candidate.Pack.Facts.DominantTwins.TryGetValue(candidate.Word.ToLowerInvariant(), out IReadOnlySet<string>? from) && from.Contains(source.Layout.Language);

    /// <summary>The lists of a pack's short words that may convert on their own.</summary>
    private enum ShortWordList
    {
        /// <summary>The listed short words (ADR-0049).</summary>
        Short,

        /// <summary>The sentence-start words (ADR-0056).</summary>
        SentenceStart,
    }

    /// <summary>
    /// The list that lets a short word take the steps after the length rule (ADR-0049, ADR-0056): in the normal profile, where the text can be
    /// read, not in ALL CAPS, a listed short word not right after a hyphen (ADR-0063; an unproved token converts on the verifier's Ok, as every token, ADR-0045), and with a candidate whose core rendering is a word its pack lists
    /// for the current layout's language, among the short words or, where the token is or may be at a sentence start, the
    /// sentence-start words. One letter typed alone is no ALL CAPS, and typed with anything else no listed word (ADR-0081). Any other short word ends in <see cref="NoActionReason.ShortWord"/>, as before.
    /// </summary>
    /// <returns>The list; <see langword="null"/> where none has the word.</returns>
    private ShortWordList? ListFor(Token token, string asTypedCore, Source source, IReadOnlyList<LayoutInfo> installed, FocusSnapshot focus, AppProfile profile)
    {
        bool isOneKey = token.Keys.Length == 1;
        if (profile.Mode != ProfileMode.Normal || !focus.CanReadText || (!isOneKey && TokenFilter.IsAllCaps(asTypedCore)))
        {
            return null;
        }

        string asTyped = Rendering.Render(token.Keys, source.Layout.Map)!;

        // Right after a hyphen two letters are an option of a command (`-lt`), not a listed word (ADR-0063).
        int core = asTyped.IndexOf(asTypedCore, StringComparison.Ordinal);
        bool afterHyphen = core > 0 && asTyped[core - 1] == '-';
        ShortWordList? list = null;
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, token.Keys, source, asTyped) is not { } candidate)
            {
                continue;
            }

            // A word of one letter is listed for its key alone: with punctuation it is mostly the interjection `э` (ADR-0081).
            if (!afterHyphen && (isOneKey || candidate.Word.Length > 1) && IsListed(candidate, source, ShortWordList.Short))
            {
                return ShortWordList.Short;
            }

            if (token.SentenceStart != SentenceStart.No && IsListed(candidate, source, ShortWordList.SentenceStart))
            {
                list = ShortWordList.SentenceStart;
            }
        }

        return list;
    }

    /// <summary>Whether a candidate's core rendering, in lower case, is a word its pack has in the list for the current layout's language (ADR-0049, ADR-0056).</summary>
    private static bool IsListed(Candidate candidate, Source source, ShortWordList list) =>
        (list == ShortWordList.Short ? candidate.Pack.Facts.ShortWords : candidate.Pack.Facts.SentenceStartWords).TryGetValue(candidate.Word.ToLowerInvariant(), out IReadOnlySet<string>? from) && from.Contains(source.Layout.Language);

    /// <summary>
    /// Extends a conversion of the token to the words before it: the short-word run (step 9), where the pair is on; else the mistyped word right
    /// before it (ADR-0072), with the short words before that one. Where that word meets <c>combined.next</c> and the typo mode is
    /// <see cref="TypoMode.Auto"/>, it is corrected with the token, unless the text read shows that it joins other text; else the token converts by itself and the
    /// hint for both comes back with it.
    /// </summary>
    /// <returns>The conversion extended, or as it was.</returns>
    private Decision.Convert WithWordsBefore(
        Decision.Convert conversion,
        ScoreChoice.Convert choice,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        Source source,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory)
    {
        Token before = earlier.Count > 0 ? earlier[0].Token : default;
        if (MistypedWordOf(choice, previous, before, source, installed, focus, profile, contextHistory) is not { } mistyped)
        {
            return _retroactivePair
                ? WithPair(conversion, choice, previous, earlier, source, installed, focus, profile, contextHistory)
                : conversion;
        }

        ReplacementPlan plan = conversion.Plan;
        Decision.Convert both = conversion with
        {
            TargetLanguage = mistyped.Choice.TargetLanguage,
            Plan = new ReplacementPlan(
                mistyped.AsTyped.Length + 1 + plan.Backspaces, $"{mistyped.Text} {plan.Text}", plan.Boundary, TargetLayoutOf(mistyped.Choice), $"{mistyped.AsTyped} {plan.ExpectedText}"),
            Pair = new RetroactivePair(conversion.TokenText, mistyped.Exceptions, Words: 0, previous.IsUnproved),
            Kind = CorrectionKind.Typo,
            TypoException = mistyped.Word,
            Otherwise = conversion,
            Place = RequiredPlace.StandsAlone,
        };
        if (_retroactivePair && earlier.Count > 0)
        {
            int judged = _pairs.Count;
            both = WithPair(both, mistyped.Choice, before, [.. earlier.Skip(1)], source, installed, focus, profile, contextHistory, provenOnly: !mistyped.IsCorrected);
            _pairs.RemoveRange(judged, _pairs.Count - judged);
        }

        if (mistyped.IsCorrected)
        {
            return both;
        }

        // On screen are then the words before as typed and the token's conversion, in the layout that one switched to.
        string onScreen = both.Plan.ExpectedText![..^plan.ExpectedText!.Length] + plan.Text;
        LayoutId? targetLayout = both.Plan.TargetLayout == plan.TargetLayout ? null : both.Plan.TargetLayout;
        return conversion with { HintAfter = HintOf(NoActionReason.NotEligible, both, onScreen, targetLayout) };
    }

    /// <summary>
    /// The word right before a converted token that was left as typed for a typo (ADR-0072, ticket 116): complete, one Space away, not converted, undone nor converted
    /// manually, not in ALL CAPS, where the text can be read and the typo mode hints or corrects. Every hard rule of the typo stage holds for it. Its best typo text, over every
    /// other one, must be a combined one in the direction of the conversion: each layout the conversion left types it; or, where the conversion names no language, it is of a single
    /// language and tells that, as a short word does (ADR-0055). The token before it (<c>before</c>) tells the sentence start.
    /// </summary>
    /// <returns>The word with its fix, where it meets <c>combined.next</c> or <c>combined.hint</c>; else <see langword="null"/>.</returns>
    private MistypedWord? MistypedWordOf(
        ScoreChoice.Convert choice, Token word, Token before, Source source, IReadOnlyList<LayoutInfo> installed, FocusSnapshot focus, AppProfile profile, IReadOnlyList<string> contextHistory)
    {
        TypoMode mode = profile.TypoModeFor(_typoMode);
        ReadOnlySpan<Keystroke> keys = word.Keys;
        if (mode is not (TypoMode.Hint or TypoMode.Auto)
            || !focus.CanReadText
            || word.Boundary != BoundaryKind.Space
            || word.IsManual
            || word.IsUndone
            || word.IsConverted
            || keys.IsEmpty
            || !word.IsAutoConvertibleIn(source.Layout.Map)
            || Segmentation.Interpret(keys, source.Layout.Map) is not { } own)
        {
            return null;
        }

        string core = Rendering.Render(keys[own.Core], source.Layout.Map)!;
        if (Scalars(core) < TypoMinLetters || TokenFilter.IsAllCaps(core))
        {
            return null;
        }

        // What §5.4 found of it when it ended: whether it is a word, and whether a layout types an eligible one with its keys.
        string asTyped = Rendering.Render(keys, source.Layout.Map)!;
        var filter = new TokenFilter(keys, source.Layout.Map, PacksOf(installed));
        bool isWord = IsWordOf(source, core) || IsWordOfAnotherEnabledLanguage(source.Layout.Language, core);
        bool exactCandidate = false;
        List<Candidate> candidates = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, keys, source, asTyped) is { } candidate)
            {
                candidates.Add(candidate);
                exactCandidate |= filter.Judge(layout.Map, candidate.Pack.Facts) is null && Judge(candidate, keys, source) is null;
            }
        }

        List<Candidate> combinedLayouts = [];
        TypoStage stage = TypoStageOf(keys, core, source, filter, focus, isWord, exactCandidate, before, candidates, combinedLayouts);
        if (stage.Reason is not null)
        {
            return null;
        }

        TypoTexts typos = TypoTextsOf(stage, combinedLayouts, keys, own, core, source, installed);
        var scored = new ScoredToken(source.Layout.Language, [TermsOf(core, source.Layout.Language, source.Pack)], [], ThresholdSetId.TypoAutoVerified)
        {
            Typos = [.. typos.Scored.Select(text => text.ToArray())],
            TypoRivals = [.. typos.Rivals],
            Twins = TypoTwinsOf(typos, source.Layout.Language, installed),
        };
        (int best, double evidence, double margin) = scored.AnalyseTypos(_thresholds.Weights, contextHistory);
        bool corrected = mode == TypoMode.Auto && Reaches(_thresholds.CombinedNext);
        if ((!corrected && !Reaches(_thresholds.Combined.Hint)) || InDirectionOf(choice, scored.Typos[best]) is not { } narrowed)
        {
            return null;
        }

        return new MistypedWord(
            asTyped,
            typos.Texts[best],
            new TypoWord(source.Layout.Language, core),
            narrowed,
            CombinedExceptionsOf(typos.Candidates[best], keys, source.Layout.Language),
            corrected);

        bool Reaches(ThresholdSet set) => evidence >= set.Act && margin >= set.Margin;
    }

    /// <summary>A conversion as a typo text before it leaves it (ADR-0072): as it was where every layout it left types the text, narrowed to the text's language where that alone tells one; else none.</summary>
    private static ScoreChoice.Convert? InDirectionOf(ScoreChoice.Convert choice, ScoredTypo[] text)
    {
        ScoredLayout[] left = choice.Layouts;
        string language = text[0].Layout.Language;
        if (choice.TargetLanguage is null && Array.TrueForAll(text, typo => typo.Layout.Language == language))
        {
            left = Array.FindAll(left, layout => layout.Language == language);
            choice = choice with { Layouts = left, TargetLanguage = language };
        }

        return left.Length > 0 && Array.TrueForAll(left, layout => Array.Exists(text, typo => typo.Combined && typo.Layout.Layout == layout.Layout)) ? choice : null;
    }

    /// <summary>A mistyped word that joins the conversion of the token after it (ADR-0072). Holds typed content: in memory only.</summary>
    /// <param name="AsTyped">The token as typed.</param>
    /// <param name="Text">Its fix, edges kept.</param>
    /// <param name="Word">Its as-typed core, which a typo exception names.</param>
    /// <param name="Choice">The token's conversion, narrowed where the word tells its language.</param>
    /// <param name="Exceptions">The layout exceptions an undo records for it.</param>
    /// <param name="IsCorrected">Whether it is corrected; its hint comes back otherwise.</param>
    private sealed record MistypedWord(string AsTyped, string Text, TypoWord Word, ScoreChoice.Convert Choice, List<UndoException> Exceptions, bool IsCorrected);

    /// <summary>
    /// Step 9, the retroactive pair correction, where the setting is on: extends a conversion to the short-word run before the
    /// token (ADR-0057, ticket 113), the nearest word first, up to the first that <see cref="TakesWord"/> does not take, going past the words among them that are right as they are (ADR-0080). With
    /// <c>provenOnly</c>, for a hint, which reads nothing, a word whose place only reading the text tells ends the run.
    /// </summary>
    /// <returns>The conversion extended, or as it was.</returns>
    private Decision.Convert WithPair(
        Decision.Convert conversion,
        ScoreChoice.Convert choice,
        Token previous,
        IReadOnlyList<EndedToken> earlier,
        Source source,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        bool provenOnly = false)
    {
        // The text of the words passed, between the word judged and what the conversion replaces, each with its Space: they are replaced only with a word before them.
        string passed = string.Empty;
        for (int i = 0; i <= earlier.Count; i++)
        {
            Token word = i == 0 ? previous : earlier[i - 1].Token;
            if (TakesWord(ref conversion, ref choice, word, passed, distance: i + 1, source, installed, focus, profile, contextHistory, provenOnly))
            {
                passed = string.Empty;
            }
            else if (RightTextOf(word, choice, source, installed) is { } text)
            {
                passed = $"{text} {passed}";
            }
            else
            {
                break;
            }
        }

        return conversion;
    }

    /// <summary>
    /// The text of a word that does not end the run before a conversion to another language of the current script (ADR-0080): complete, one Space away, not converted, undone nor converted manually, a word
    /// of the target language, of the current one too (a shared word) or not (two letters, a name), that every layout the conversion left types with the same keys. It is right as it is and stays; one that labelled the history does not
    /// go by, as the labels of the twins before it would then not be the newest.
    /// </summary>
    /// <returns>The text as typed; <see langword="null"/> for any other word.</returns>
    private string? RightTextOf(Token word, ScoreChoice.Convert choice, Source source, IReadOnlyList<LayoutInfo> installed)
    {
        if (word.Boundary != BoundaryKind.Space
            || word.IsManual
            || word.IsUndone
            || word.IsConverted
            || word.IsLabelled
            || !IsAnotherLanguageOfTheScript(choice.TargetLanguage, source)
            || !word.IsAutoConvertibleIn(source.Layout.Map)
            || Segmentation.Interpret(word.Keys, source.Layout.Map) is not { } own)
        {
            return null;
        }

        string core = Rendering.Render(word.Keys[own.Core], source.Layout.Map)!;
        if (!IsWordOf(choice.TargetLanguage!, PackOf(choice.TargetLanguage!)!.Value, core))
        {
            return null;
        }

        string text = Rendering.Render(word.Keys, source.Layout.Map)!;
        foreach (ScoredLayout left in choice.Layouts)
        {
            if (Rendering.Render(word.Keys, installed.First(layout => layout.Id == left.Layout).Map) != text)
            {
                return null;
            }
        }

        return text;
    }

    /// <summary>Whether a conversion's target language is another one than the current, of its script: the language of a twin.</summary>
    private bool IsAnotherLanguageOfTheScript(string? target, Source source) =>
        target is not null && target != source.Layout.Language && PackOf(target)?.Facts.Script == source.Pack.Facts.Script;

    /// <summary>
    /// Extends a conversion to the token right before what it replaces (ADR-0006, ticket 030): at first the previous token before
    /// the boundary ended this one, then each one before that. It is taken when it is a short word that (a) is complete, was not
    /// converted manually nor put back by an undo (ADR-0050) and, where the text cannot be read, is not unproved (ADR-0045), (b)
    /// ended at a Space, the buffer having kept it while only keys of the next token
    /// followed (no edit or reset between them), (c) renders, in each layout the conversion left, as one text that is a
    /// word of the target language's lexicon or user lexicon and that no exception forbids, which the token filter passes,
    /// and (d) whose as-typed core, and that text's core keys rendered in the current layout, are no word of the current
    /// language nor of another enabled language (ADR-0036); and (e) that text meets the <c>pair</c> threshold set: its score
    /// in the target language less the as-typed text's (scored as for a token), and less every other eligible text's of the
    /// short word. Where the conversion names no target language (ADR-0055), the short word's best text is the one that may
    /// convert: one that every layout the conversion left types leaves the conversion as it is, one of a single language of
    /// theirs tells that language, and the conversion is narrowed to it, for the short words before it too. One plan then
    /// replaces the short word, its Space and what the conversion replaced. At a sentence start (ADR-0056) the short word may be a word of
    /// the current language; where only reading the
    /// text tells that it is one, the conversion without it is what holds otherwise. So it is for a short word typed after a deletion
    /// that may join what is left of the text (ADR-0058): it is taken where the text can be read and stands alone. Anywhere else a word of the
    /// current language, and everywhere one of another enabled language, is a blocked word (ADR-0066): it is taken only for a text of another script that
    /// leads it as <see cref="DecideBlocked"/> asks, with the <c>pair</c> set's Margin. Two letters that are a word of the current language alone join a conversion to another
    /// language of their script by <see cref="Thresholds.TwinPairOf"/>, anywhere (ADR-0078), and so does a longer such word, by <c>normal.verified</c> (ADR-0080); the labels of the
    /// twins taken do not count against them, and the conversion's label takes their place. The words passed between the word and what the conversion replaces (<c>passed</c>) join the plan as they are.
    /// </summary>
    /// <returns>Whether the word was taken: the conversion and the choice are then the extended ones, and as they were otherwise.</returns>
    private bool TakesWord(
        ref Decision.Convert conversion, ref ScoreChoice.Convert choice, Token previous, string passed, int distance, Source source, IReadOnlyList<LayoutInfo> installed, FocusSnapshot focus, AppProfile profile, IReadOnlyList<string> contextHistory, bool provenOnly)
    {
        // (a) complete, or incomplete only until the text read proves its place (ADR-0058).
        bool followsDeletion = previous.IsIncomplete && previous.FollowsDeletion;
        Token shortWord = followsDeletion ? previous.AsComplete() : previous;
        ReadOnlySpan<Keystroke> keys = previous.Keys;
        if (previous.Boundary != BoundaryKind.Space
            || previous.IsManual
            || previous.IsUndone
            || previous.IsConverted // (a) unconverted: a listed short word converted on its own already (ADR-0049).
            || (previous.IsUnproved && !focus.CanReadText) // It may join other text, and no reading will tell (ADR-0045).
            || keys.IsEmpty
            || !shortWord.IsAutoConvertibleIn(source.Layout.Map) // An incomplete token is not either.
            || Segmentation.Interpret(keys, source.Layout.Map) is not { } own)
        {
            return false;
        }

        string asTypedCore = Rendering.Render(keys[own.Core], source.Layout.Map)!;

        // (d) no word of the current language, but at a sentence start (ADR-0056), nor of another enabled one, unless it is led far enough (ADR-0066).
        bool word = IsWordOf(source, asTypedCore);
        bool longer = !IsShort(asTypedCore);
        bool twin = (longer ? word : IsShortTwin(source, asTypedCore))
            && IsAnotherLanguageOfTheScript(choice.TargetLanguage, source)
            && MayGiveWay(source.Layout.Language, asTypedCore, focus, profile);
        if (longer && !twin)
        {
            return false;
        }

        bool blocked = !twin && ((word && previous.SentenceStart == SentenceStart.No) || IsWordOfAnotherEnabledLanguage(source.Layout.Language, asTypedCore));
        ScoredReading[]? otherReadings = [];
        if (blocked && (!MayGiveWay(source.Layout.Language, asTypedCore, focus, profile) || (otherReadings = OtherReadingsOf(source, asTypedCore)) is null))
        {
            return false;
        }

        string asTyped = Rendering.Render(keys, source.Layout.Map)!;
        var filter = new TokenFilter(keys, source.Layout.Map, PacksOf(installed));
        List<TextCandidate> texts = [];
        foreach (LayoutInfo layout in installed)
        {
            // A word of the current language gives way only to a text of the same keys: `it.` never becomes `шею`.
            if (CandidateOf(layout, keys, source, asTyped) is { } candidate
                && (!word || candidate.AsTypedCore == asTypedCore)
                && (!blocked || IsOfAnotherScript(candidate, source, asTypedCore))
                && filter.Judge(layout.Map, candidate.Pack.Facts) is null
                && Judge(candidate, keys, source, shortWord: true, mayBeWord: word, mayBeOtherWord: blocked) is null)
            {
                AddTo(texts, candidate);
            }
        }

        if (PairTextOf(texts, choice, contextHistory) is not { } pair)
        {
            return false;
        }

        // Its Evidence and Margin on the scores' terms, which the observer sees too (ticket 052). Where the conversion names its
        // language, a text of another language only is no rival (ADR-0056).
        string? language = choice.TargetLanguage;
        var scored = new ScoredPair(
            source.Layout.Language,
            language,
            AsTypedTermsOf(asTypedCore, source, texts),
            Array.FindAll(ScoredLayoutsOf(pair), layout => language is null || layout.Language == language),
            [.. pair.Candidates.Select(candidate => candidate.Layout.Id)],
            [.. texts.Where(other => !ReferenceEquals(other, pair)
                && (language is null || other.Candidates.Exists(candidate => candidate.Layout.Language == language))).Select(ScoredLayoutsOf)])
        {
            IsBlocked = blocked,
            IsTwin = twin,
            IsLonger = longer,
            Distance = distance,
            OwnLabels = conversion.LabelsReplaced + (previous.IsLabelled ? 1 : 0),
            OtherReadings = otherReadings,
        };
        if (blocked || twin)
        {
            scored = scored with { Pair = WithoutBoost(scored.Pair) };
        }

        _pairs.Add(scored);
        ThresholdSet blockedPair = Thresholds.BlockedOf(_thresholds.ShortVerified, _thresholds.Pair);
        if (!scored.Passes(_thresholds.Weights, twin ? scored.TwinSetOf(_thresholds.NormalVerified) : blocked ? blockedPair : _thresholds.Pair, contextHistory))
        {
            return false;
        }

        // Only the start of a line lets a word of the current language join, unless it would join anywhere as a blocked word (ADR-0066).
        // A longer twin that may join other text leaves the conversion without it (ADR-0080), as one typed after a deletion does.
        bool mayJoin = followsDeletion || (longer && previous.IsUnproved);
        bool first = word && !blocked && !twin && previous.SentenceStart == SentenceStart.WhereNothingIsBefore
            && !(MayGiveWay(source.Layout.Language, asTypedCore, focus, profile)
                && IsOfAnotherScript(pair.Candidates[0], source, asTypedCore)
                && (scored with { Pair = WithoutBoost(scored.Pair) }).Passes(_thresholds.Weights, blockedPair, contextHistory));
        if (provenOnly && (first || mayJoin))
        {
            return false;
        }

        List<UndoException> exceptions = [.. conversion.Pair?.UndoExceptions ?? []];
        foreach (Candidate candidate in pair.Candidates)
        {
            if (!Holds(exceptions, keys[candidate.Reading.Core], candidate.Layout.Language))
            {
                exceptions.Add(new UndoException(keys[candidate.Reading.Core].ToArray(), source.Layout.Language, candidate.Layout.Language));
            }
        }

        ReplacementPlan plan = conversion.Plan;
        choice = scored.Narrow(choice);
        conversion = conversion with
        {
            TargetLanguage = choice.TargetLanguage,
            Plan = new ReplacementPlan(
                asTyped.Length + 1 + passed.Length + plan.Backspaces, $"{pair.Text} {passed}{plan.Text}", plan.Boundary, TargetLayoutOf(choice), $"{asTyped} {passed}{plan.ExpectedText}"),
            Pair = new RetroactivePair(conversion.TokenText, exceptions, (conversion.Pair?.Words ?? 0) + 1, previous.IsUnproved),
            LabelsReplaced = scored.OwnLabels,
            Otherwise = first || mayJoin ? conversion : conversion.Otherwise,
            Place = first ? RequiredPlace.StartsALine : RequiredPlace.StandsAlone,
        };
        return true;
    }

    /// <summary>
    /// The short word's text that may convert with the token (step 9). Where the conversion names its target language: the one
    /// every layout it left types. Where it names none (ADR-0055): the short word's best text, if every layout the conversion
    /// left types it, or if it is of a single language and every layout left of that language, one or more, types it.
    /// </summary>
    private TextCandidate? PairTextOf(List<TextCandidate> texts, ScoreChoice.Convert choice, IReadOnlyList<string> contextHistory)
    {
        if (choice.TargetLanguage is not null)
        {
            return texts.Find(text => Array.TrueForAll(choice.Layouts, layout => Types(text, layout)));
        }

        var context = new ScoreContext(_thresholds.Weights, contextHistory);
        if (texts.MaxBy(text => context.ScoreOf(ScoredLayoutsOf(text))) is not { } best)
        {
            return null;
        }

        string language = best.Candidates[0].Layout.Language;
        ScoredLayout[] left = best.Candidates.TrueForAll(candidate => candidate.Layout.Language == language)
            ? Array.FindAll(choice.Layouts, layout => layout.Language == language)
            : choice.Layouts;
        return left.Length > 0 && Array.TrueForAll(left, layout => Types(best, layout)) ? best : null;

        static bool Types(TextCandidate text, ScoredLayout layout) => text.Candidates.Exists(candidate => candidate.Layout.Id == layout.Layout);
    }

    /// <summary>
    /// The typo stage (ARCHITECTURE §5.7 steps 1–2, ADR-0035, tickets 081 and 083), where §5.4 left a token alone after its
    /// preconditions held: the typo candidates of the current layout's language (<see cref="TypoCandidates"/>) and the combined
    /// candidates of each candidate layout no exception keeps from the token's keys, or the rule that rules them out
    /// (<see cref="TypoReason"/>). The focus must have positive evidence of no password field, whatever the profile allows.
    /// Then, for the current layout and each candidate layout, in this order: the as-typed core and the layout's rendering of
    /// its core have 5 letters or more; the token filter passes the layout; the as-typed core and the layout's core keys
    /// rendered in the current layout are no word of the current language nor of an enabled one with a pack (lexicon at any
    /// frequency, or user lexicon); the layout's rendering of its core with one apostrophe inserted is no word of its language
    /// (ADR-0042); §5.4 left no text candidate; a rendering in Title case follows a known sentence start, the
    /// token before rendered in that layout; no typo exception names the as-typed word in the current language. Where no
    /// layout has a candidate, the reason is the latest any layout reached, in the order of <see cref="TypoReason"/>. §5.4's
    /// token filter and its veto's verdict (<c>word</c>: a word at the veto's frequency) are reused. <c>combinedLayouts</c>
    /// gets the candidate layout of each combined candidate, in the stage's order.
    /// </summary>
    private TypoStage TypoStageOf(
        ReadOnlySpan<Keystroke> keys,
        string asTypedCore,
        Source source,
        TokenFilter filter,
        FocusSnapshot focus,
        bool word,
        bool exactCandidate,
        Token previous,
        List<Candidate> candidates,
        List<Candidate> combinedLayouts,
        bool caseRule = true)
    {
        if (focus.PasswordStatus != PasswordStatus.NotPassword)
        {
            return new TypoStage(TypoReason.NotNotPassword, []);
        }

        string language = source.Layout.Language;
        var token = new TypoToken(asTypedCore, source, exactCandidate) { AsTypedWord = word ? true : null };
        TypoReason? latest = TypoReasonOf(token, filter, previous, source.Layout, source.Pack.Facts, source.Pack.Lexicon, asTypedCore, asTypedCore, caseRule);
        IReadOnlyList<TypoCandidate> own = [];
        if (latest is null)
        {
            own = GeneratorOf(language, source.Pack.Facts).Of(asTypedCore, source.Pack.Lexicon, _userData, language);
            latest = own.Count == 0 ? TypoReason.NoTypoCandidate : null;
        }

        // Combined candidates (ticket 083): each candidate layout's rendering of its core, edited in its language.
        List<CombinedTypoCandidate> combined = [];
        foreach (Candidate candidate in candidates)
        {
            if (_userData.HasException(keys[candidate.Reading.Core], language, candidate.Layout.Language))
            {
                continue;
            }

            string target = candidate.Layout.Language;
            TypoReason? reason = TypoReasonOf(token, filter, previous, candidate.Layout, candidate.Pack.Facts, candidate.Pack.Lexicon, candidate.Word, candidate.AsTypedCore, caseRule);
            if (reason is null)
            {
                IReadOnlyList<TypoCandidate> found = GeneratorOf(target, candidate.Pack.Facts).Of(candidate.Word, candidate.Pack.Lexicon, _userData, target);
                foreach (TypoCandidate typo in found)
                {
                    combined.Add(new CombinedTypoCandidate(candidate.Layout.Id, typo));
                    combinedLayouts.Add(candidate);
                }

                reason = found.Count == 0 ? TypoReason.NoTypoCandidate : null;
            }

            if (latest is { } before && (reason is null || reason > before))
            {
                latest = reason;
            }
        }

        return own.Count == 0 && combined.Count == 0
            ? new TypoStage(latest!.Value, [])
            : new TypoStage(null, own) { Combined = combined };
    }

    /// <summary>
    /// The first rule of the typo stage that rules out one layout's typo candidates (ticket 083), in the order of
    /// <see cref="TypoReason"/>: the token's own rules (its as-typed core's length and words, an exact candidate, a typo
    /// exception) and the layout's (its core's length, the token filter, its core keys' word as typed, a left-out apostrophe in
    /// its core (ADR-0042), Title case at a sentence
    /// start read in that layout); <see langword="null"/> where none does. The token's answers are kept for the next layout.
    /// </summary>
    /// <param name="token">The token's own rules.</param>
    /// <param name="filter">§5.4's token filter.</param>
    /// <param name="previous">The token before, for the sentence start.</param>
    /// <param name="layout">The layout whose rendering is edited.</param>
    /// <param name="facts">Its language's pack facts.</param>
    /// <param name="lexicon">Its language's lexicon, for a left-out apostrophe (ADR-0042).</param>
    /// <param name="core">Its rendering of its core.</param>
    /// <param name="coreAsTyped">Its core keys rendered in the current layout.</param>
    /// <param name="caseRule">Whether the case rule applies: not to the conversion cycle's typo texts (ADR-0035, ticket 085).</param>
    private TypoReason? TypoReasonOf(
        TypoToken token, TokenFilter filter, Token previous, LayoutInfo layout, ILanguageInfo facts, ILexicon lexicon, string core, string coreAsTyped, bool caseRule)
    {
        string asTypedCore = token.AsTypedCore;
        if (Scalars(asTypedCore) < TypoMinLetters || Scalars(core) < TypoMinLetters)
        {
            return TypoReason.TooShort;
        }

        if (filter.Judge(layout.Map, facts) is not null)
        {
            return TypoReason.Filtered;
        }

        token.AsTypedWord ??= IsWordOfAnyEnabledLanguage(token.Source, asTypedCore);
        if (token.AsTypedWord.Value || (coreAsTyped != asTypedCore && IsWordOfAnyEnabledLanguage(token.Source, coreAsTyped)))
        {
            return TypoReason.WordOfEnabledLanguage;
        }

        if (LeftOutApostrophe.In(core, facts, form => lexicon.TryGetFrequency(form, out _) || _userData.ContainsWord(layout.Language, form)))
        {
            return TypoReason.LeftOutApostrophe;
        }

        if (token.ExactCandidate)
        {
            return TypoReason.ExactCandidate;
        }

        if (caseRule && IsTitleCase(core) && !IsSentenceStart(previous, layout.Map))
        {
            return TypoReason.TitleCaseNotAtSentenceStart;
        }

        token.TypoException ??= _userData.HasTypoException(token.Source.Layout.Language, asTypedCore);
        return token.TypoException.Value ? TypoReason.TypoException : null;
    }

    /// <summary>The typo candidates' generator of a language, for its pack's facts (ticket 081).</summary>
    private TypoCandidates GeneratorOf(string language, ILanguageInfo facts)
    {
        if (!_typoCandidates.TryGetValue(language, out TypoCandidates? generator) || !ReferenceEquals(generator.Facts, facts))
        {
            generator = new TypoCandidates(facts);
            _typoCandidates[language] = generator;
        }

        return generator;
    }

    /// <summary>A core's length in Unicode scalars, as typo correction counts letters (ADR-0035).</summary>
    private static int Scalars(string core) => core.EnumerateRunes().Count();

    /// <summary>
    /// Whether a core is a word of the current language or of an enabled language with a pack, at any frequency of its
    /// lexicon or in its user lexicon (ADR-0035): typo correction never edits one.
    /// </summary>
    private bool IsWordOfAnyEnabledLanguage(Source source, string core)
    {
        if (source.Pack.Lexicon.TryGetFrequency(core, out _) || _userData.ContainsWord(source.Layout.Language, core))
        {
            return true;
        }

        foreach (string other in enabledLanguages)
        {
            if (other != source.Layout.Language
                && PackOf(other) is { } pack
                && (pack.Lexicon.TryGetFrequency(core, out _) || _userData.ContainsWord(other, core)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A core in Title case: its first letter a capital, and a small letter among the others (ALL CAPS is no name).</summary>
    private static bool IsTitleCase(string core)
    {
        bool first = true;
        bool capital = false;
        foreach (char character in core)
        {
            if (!char.IsLetter(character))
            {
                continue;
            }

            if (first)
            {
                capital = char.IsUpper(character);
                first = false;
            }
            else if (char.IsLower(character))
            {
                return capital;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the token before follows a known sentence start (ADR-0035): it was ended by Enter, or, complete, its keys
    /// rendered in the current layout (the text the engine knows to be before the token) end in <c>.</c>, <c>!</c>, <c>?</c>
    /// or <c>…</c>. With no token before (session start, a buffer reset), none is known.
    /// </summary>
    private static bool IsSentenceStart(Token previous, LayoutMap current) =>
        previous.Boundary == BoundaryKind.Enter
        || (previous.Boundary != BoundaryKind.None
            && !previous.IsIncomplete
            && Rendering.Render(previous.Keys, current) is { Length: > 0 } text
            && text[^1] is '.' or '!' or '?' or '…');

    /// <summary>
    /// The exceptions an undo of a conversion records (ADR-0025, ticket 027; decision of 2026-12-04): for each eligible
    /// candidate of the token that types the text the conversion typed, its core keys from the current language to its
    /// language, once for each language and core, whichever of the text's layouts the tie-break picked: the user rejected the
    /// text, so no layout of it may type it again. Asked on the token, layouts and text of a conversion the policy decided.
    /// </summary>
    /// <param name="token">The token converted.</param>
    /// <param name="current">The layout it was typed in.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <param name="text">The text the conversion typed.</param>
    /// <returns>The exceptions, in the order of the installed layouts.</returns>
    internal IReadOnlyList<UndoException> UndoExceptionsFor(Token token, LayoutId current, IReadOnlyList<LayoutInfo> installed, string text)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;
        if (installed.FirstOrDefault(layout => layout.Id == current) is not { } currentLayout
            || PackOf(currentLayout.Language) is not { } currentPack
            || Rendering.Render(keys, currentLayout.Map) is not { } asTyped)
        {
            return [];
        }

        var source = new Source(currentLayout, currentPack);
        var filter = new TokenFilter(keys, currentLayout.Map, PacksOf(installed));

        // A short word converted by its list: the length rule did not keep it (ADR-0049, ADR-0056). A word of the current language that converted gave way (ADR-0056, ADR-0063, ADR-0066, ADR-0070), one of another enabled language only to a text of another script (ADR-0066).
        bool shortWord = Segmentation.Interpret(keys, currentLayout.Map) is { } own && IsShort(Rendering.Render(keys[own.Core], currentLayout.Map)!);
        List<UndoException> exceptions = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, keys, source, asTyped) is { } candidate
                && candidate.Rendering == text
                && filter.Judge(layout.Map, candidate.Pack.Facts) is null
                && Judge(candidate, keys, source, shortWord, mayBeWord: true, mayBeOtherWord: candidate.Pack.Facts.Script != currentPack.Facts.Script) is null
                && !Holds(exceptions, keys[candidate.Reading.Core], layout.Language))
            {
                exceptions.Add(new UndoException(keys[candidate.Reading.Core].ToArray(), currentLayout.Language, layout.Language));
            }
        }

        return exceptions;
    }

    /// <summary>
    /// The texts a manual conversion cycles through (ADR-0014, ADR-0025, ticket 028; decisions of 2026-12-04): for each other
    /// installed layout of an enabled language that interprets the token and types other text than the text on screen, its
    /// rendering, best score first; identical renderings are one text, in the layout that scores best (the first installed
    /// of equal ones). A language without a pack cannot be scored: its texts come after the others, in installed order
    /// (ticket 031, decision of 2026-12-04: manual conversion still works in <c>Degraded</c>). Every automatic rule is bypassed: length, token filter, veto, exceptions, eligibility (OOV
    /// texts allowed) and thresholds. A text scores as its core's rendering in its layout's language, with that language's
    /// context prior.
    /// </summary>
    /// <param name="token">The token converted.</param>
    /// <param name="shown">The layout whose rendering of the token is on screen.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <param name="contextHistory">The languages of the labels of the context history of the token's focus, oldest first.</param>
    /// <param name="typos">
    /// Where the cycle may have typo texts (ADR-0035, ticket 085), the focus and app profile of the token: at most 3 typo
    /// texts (<see cref="TypoTextsFor"/>) take their place among the layout texts by score; none by default.
    /// </param>
    /// <returns>The texts, best first; none when no layout types other text and no typo text is found.</returns>
    internal IReadOnlyList<ManualTarget> ManualTargetsFor(
        Token token, LayoutInfo shown, IReadOnlyList<LayoutInfo> installed, IReadOnlyList<string> contextHistory, ManualTypos? typos = null)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;
        if (Rendering.Render(keys, shown.Map) is not { } onScreen)
        {
            return [];
        }

        var context = new ScoreContext(_thresholds.Weights, contextHistory);
        List<(ManualTarget Target, double Score)> texts = [];
        foreach (LayoutInfo layout in installed)
        {
            if (layout.Id == shown.Id
                || !enabledLanguages.Contains(layout.Language)
                || Segmentation.Interpret(keys, layout.Map) is not { } reading)
            {
                continue;
            }

            string rendering = Rendering.Render(keys, layout.Map)!;
            if (rendering == onScreen)
            {
                continue;
            }

            ReadOnlySpan<Keystroke> core = keys[reading.Core];
            string word = Rendering.Render(core, layout.Map)!;

            // A language without a pack cannot be scored: its texts come after every text that scores (ticket 031).
            double score = PackOf(layout.Language) is { } pack
                ? Score(word, layout.Language, pack, context.PriorOf(layout.Language))
                : double.NegativeInfinity;
            int same = texts.FindIndex(text => text.Target.Text == rendering);
            if (same < 0)
            {
                texts.Add((new ManualTarget(rendering, layout, core.ToArray(), word), score));
            }
            else if (score > texts[same].Score)
            {
                texts[same] = (new ManualTarget(rendering, layout, core.ToArray(), word), score);
            }
        }

        // Typo texts after the layout texts, so that a layout text keeps its place among equal scores.
        if (typos is { } typo)
        {
            foreach ((ManualTarget target, double score) in TypoTextsFor(token, shown, installed, typo.Focus, typo.Profile, contextHistory))
            {
                if (!texts.Exists(text => text.Target.Text == target.Text))
                {
                    texts.Add((target, score));
                }
            }
        }

        // Stable: equal scores keep the installed order; a score that is not a number comes last.
        return [.. texts.OrderByDescending(text => text.Score).Select(text => text.Target)];
    }

    /// <summary>
    /// The typo texts of a manual conversion's cycle (ADR-0035, ARCHITECTURE §5.7 step 7, ticket 085; decision of the user,
    /// 2026-12-15): the typo stage's hard rules hold, the case rule aside, and no threshold does; at most the 3 texts that score
    /// best. None where the profile's mode in the application is <see cref="TypoMode.Off"/>, the focus has no positive
    /// evidence of no password field, the application is disabled, or the token is incomplete or has a dead key. A text
    /// scores as its best typo candidate, its word in its layout's language with that language's context prior plus
    /// <c>w5</c> times its edit term, and is typed in that candidate's layout. The policy's sink counts what §5.4's rules
    /// count on the way (the token filter's reasons): the engine asks a policy that counts nothing, as the cycle decides
    /// nothing.
    /// </summary>
    private List<(ManualTarget Target, double Score)> TypoTextsFor(
        Token token, LayoutInfo shown, IReadOnlyList<LayoutInfo> installed, FocusSnapshot focus, AppProfile profile, IReadOnlyList<string> contextHistory)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;
        if (profile.TypoModeFor(_typoMode) == TypoMode.Off
            || profile.IsDisabled
            || focus.PasswordStatus != PasswordStatus.NotPassword
            || token.IsIncomplete
            || !token.IsAutoConvertibleIn(shown.Map)
            || PackOf(shown.Language) is not { } pack
            || Segmentation.Interpret(keys, shown.Map) is not { } own)
        {
            return [];
        }

        string asTypedCore = Rendering.Render(keys[own.Core], shown.Map)!;
        var source = new Source(shown, pack);
        var filter = new TokenFilter(keys, shown.Map, PacksOf(installed));
        List<Candidate> candidates = [];
        _ = DecideRendered(
            token, asTypedCore, source, filter, installed, focus, profile, contextHistory, _noManualLayouts, previous: default, earlier: [], candidates, out bool word, out bool exactCandidate);
        List<Candidate> combinedLayouts = [];
        TypoStage stage = TypoStageOf(keys, asTypedCore, source, filter, focus, word, exactCandidate, previous: default, candidates, combinedLayouts, caseRule: false);
        if (stage.Reason is not null)
        {
            return [];
        }

        // The cycle offers its texts by score alone: no rivals.
        TypoTexts typos = TypoTextsOf(stage, combinedLayouts, keys, own, asTypedCore, source, installed: []);
        var context = new ScoreContext(_thresholds.Weights, contextHistory);
        var typoWord = new TypoWord(shown.Language, asTypedCore);
        List<(ManualTarget Target, double Score)> texts = [];
        for (int i = 0; i < typos.Texts.Count; i++)
        {
            int best = 0;
            double bestScore = double.NegativeInfinity;
            for (int j = 0; j < typos.Scored[i].Count; j++)
            {
                ScoredTypo scored = typos.Scored[i][j];
                double score = context.ScoreOf(scored.Layout.Terms, scored.Layout.Language) + (context.Weights.Edit * scored.Edit);
                if (score > bestScore)
                {
                    (best, bestScore) = (j, score);
                }
            }

            TypoText candidate = typos.Candidates[i][best];
            texts.Add((new ManualTarget(typos.Texts[i], candidate.Layout, keys[candidate.Core].ToArray(), candidate.Word, typoWord), bestScore));
        }

        // Stable: equal scores keep the stage's order.
        return [.. texts.OrderByDescending(text => text.Score).Take(MaxCycleTypoTexts)];
    }

    /// <summary>
    /// The texts a selection's conversion cycles through (ADR-0025, ticket 029; decisions of 2026-12-04): for each enabled
    /// language with a pack and an installed layout, the whole selection with its words converted to that language,
    /// best score first; a text the same as the selection is none, and identical texts are one, in the language that scores
    /// best (the first installed of equal ones). Every automatic rule is bypassed, as for a token's manual conversion.
    /// </summary>
    /// <remarks>
    /// A word (<see cref="SelectionConversion.Words"/>) converts where its source layout is known and its script is not the
    /// target's: each letter is typed with the source layout's key and rendered in the target layout; a character between
    /// its letters is rendered too where that key types letters in the target layout, and stays otherwise; its edges, the
    /// white space and every other character stay. A word with a letter the target layout does not render stays whole.
    /// The target layout of a language is the current layout where it is of that language, else the last manual layout of
    /// its script where that is of that language, else its first installed layout. A text scores as the sum of the scores of
    /// its converted words in its language, with that language's context prior.
    /// </remarks>
    /// <param name="selection">The selected text.</param>
    /// <param name="current">The layout active before the first press.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <param name="contextHistory">The languages of the labels of the context history of the focus, oldest first.</param>
    /// <param name="lastManualLayouts">The last manual layout of each script, by the script's name.</param>
    /// <returns>The texts, best first; none for a selection that does not convert (<see cref="SelectionConversion.IsConvertible"/>) or with nothing to convert.</returns>
    internal IReadOnlyList<SelectionTarget> SelectionTargetsFor(
        string selection,
        LayoutInfo current,
        IReadOnlyList<LayoutInfo> installed,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (!SelectionConversion.IsConvertible(selection))
        {
            return [];
        }

        Dictionary<LayoutId, Dictionary<char, Keystroke>> keys = installed.ToDictionary(layout => layout.Id, layout => SelectionConversion.KeysOf(layout.Map));
        List<SourcedWord> words = [];
        foreach (Range word in SelectionConversion.Words(selection))
        {
            if (SourceOf(selection.AsSpan()[word], current, installed, keys, lastManualLayouts) is { } source)
            {
                words.Add(source with { Range = word });
            }
        }

        var context = new ScoreContext(_thresholds.Weights, contextHistory);
        List<(SelectionTarget Target, double Score)> texts = [];
        foreach (string language in installed.Select(layout => layout.Language).Distinct(StringComparer.Ordinal))
        {
            if (!enabledLanguages.Contains(language) || PackOf(language) is not { } pack)
            {
                continue;
            }

            LayoutInfo target = TargetLayoutOf(language, pack.Facts.Script, current, installed, lastManualLayouts);
            var text = new StringBuilder(selection.Length);
            double score = 0;
            int copied = 0;
            foreach (SourcedWord word in words)
            {
                if (word.Script == pack.Facts.Script || Converted(selection.AsSpan()[word.Range], word.Keys, target.Map) is not { } converted)
                {
                    continue;
                }

                (int start, int length) = word.Range.GetOffsetAndLength(selection.Length);
                text.Append(selection, copied, start - copied).Append(converted);
                copied = start + length;
                score += Score(converted, language, pack, context.PriorOf(language));
            }

            string result = text.Append(selection, copied, selection.Length - copied).ToString();
            if (result == selection)
            {
                continue;
            }

            int same = texts.FindIndex(existing => existing.Target.Text == result);
            if (same < 0)
            {
                texts.Add((new SelectionTarget(result, target), score));
            }
            else if (score > texts[same].Score)
            {
                texts[same] = (new SelectionTarget(result, target), score);
            }
        }

        // Stable: equal scores keep the installed order; a score that is not a number comes last.
        return [.. texts.OrderByDescending(text => text.Score).Select(text => text.Target)];
    }

    /// <summary>
    /// The source layout of a selection's word (CONTEXT): of the installed layouts of a language with pack facts whose
    /// alphabet has every letter of the word, and which type every letter, the current layout, else the last manual layout
    /// of their script, else any of them where they all type the word with the same keys. The languages must share one
    /// script. <see langword="null"/> when the source is unknown: no such layout, or several that disagree.
    /// </summary>
    private SourcedWord? SourceOf(
        ReadOnlySpan<char> word,
        LayoutInfo current,
        IReadOnlyList<LayoutInfo> installed,
        Dictionary<LayoutId, Dictionary<char, Keystroke>> keys,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        string? script = null;
        List<LayoutInfo> sources = [];
        foreach (LayoutInfo layout in installed)
        {
            if (lexicons.LanguageInfoFor(layout.Language) is not { } facts || !TypesEveryLetter(word, facts, keys[layout.Id]))
            {
                continue;
            }

            if (script is not null && script != facts.Script)
            {
                return null;
            }

            script = facts.Script;
            sources.Add(layout);
        }

        if (script is null)
        {
            return null;
        }

        LayoutInfo? source = sources.FirstOrDefault(layout => layout.Id == current.Id)
            ?? (lastManualLayouts.TryGetValue(script, out ManualLayout manual) ? sources.FirstOrDefault(layout => layout.Id == manual.Layout) : null);
        if (source is null)
        {
            Keystroke?[] first = KeysOf(word, keys[sources[0].Id]);
            foreach (LayoutInfo other in sources)
            {
                if (!KeysOf(word, keys[other.Id]).SequenceEqual(first))
                {
                    return null;
                }
            }

            source = sources[0];
        }

        return new SourcedWord(default, script, KeysOf(word, keys[source.Id]));
    }

    /// <summary>Whether a language's alphabet has every letter of a word, and a layout of it types each one.</summary>
    private static bool TypesEveryLetter(ReadOnlySpan<char> word, ILanguageInfo facts, Dictionary<char, Keystroke> keys)
    {
        foreach (char c in word)
        {
            if (char.IsLetter(c) && (!facts.Alphabet.Contains(SelectionConversion.Lower(c)) || !keys.ContainsKey(c)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The keys that type each character of a word in a layout; null for a character it does not type.</summary>
    private static Keystroke?[] KeysOf(ReadOnlySpan<char> word, Dictionary<char, Keystroke> keys)
    {
        var typed = new Keystroke?[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            typed[i] = keys.TryGetValue(word[i], out Keystroke key) ? key : null;
        }

        return typed;
    }

    /// <summary>
    /// A word rendered in a target layout: each letter's key, and each other character's key where it types letters
    /// there (else the character stays). <see langword="null"/> where the layout does not render a letter's key.
    /// </summary>
    private static string? Converted(ReadOnlySpan<char> word, Keystroke?[] keys, LayoutMap target)
    {
        var converted = new StringBuilder(word.Length);
        for (int i = 0; i < word.Length; i++)
        {
            LayoutMapEntry? entry = keys[i] is { } key ? target.Lookup(key.Code, key.Modifiers) : null;
            if (char.IsLetter(word[i]))
            {
                if (entry is not { IsDeadKey: false } letter)
                {
                    return null;
                }

                converted.Append(letter.Text);
            }
            else if (entry is { IsDeadKey: false } other && SelectionConversion.IsLetters(other.Text))
            {
                converted.Append(other.Text);
            }
            else
            {
                converted.Append(word[i]);
            }
        }

        return converted.ToString();
    }

    /// <summary>
    /// The layout a selection's conversion to a language switches to: the current layout where it is of that language,
    /// else the last manual layout of the language's script where it is installed and of that language, else the first
    /// installed layout of the language.
    /// </summary>
    private static LayoutInfo TargetLayoutOf(
        string language, string script, LayoutInfo current, IReadOnlyList<LayoutInfo> installed, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
    {
        if (current.Language == language)
        {
            return current;
        }

        if (lastManualLayouts.TryGetValue(script, out ManualLayout manual)
            && installed.FirstOrDefault(layout => layout.Id == manual.Layout && layout.Language == language) is { } manualLayout)
        {
            return manualLayout;
        }

        return installed.First(layout => layout.Language == language);
    }

    /// <summary>Whether the exceptions hold one for a core to a language already.</summary>
    private static bool Holds(List<UndoException> exceptions, ReadOnlySpan<Keystroke> core, string language)
    {
        foreach (UndoException exception in exceptions)
        {
            if (exception.ToLanguage == language && core.SequenceEqual(exception.CoreKeys))
            {
                return true;
            }
        }

        return false;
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
    /// A token as the scores see it (steps 6 to 8, ticket 052): the terms of the as-typed text's readings in the current
    /// language, its own core first, and of each text candidate's layouts.
    /// </summary>
    private ScoredToken ScoredTokenOf(string asTypedCore, Source source, List<TextCandidate> texts, ThresholdSetId set) =>
        new(source.Layout.Language, AsTypedTermsOf(asTypedCore, source, texts), [.. texts.Select(ScoredLayoutsOf)], set);

    /// <summary>
    /// The terms of the as-typed text's readings in the current language (step 6): its own as-typed core, and each eligible
    /// candidate's, so that a reading that is a word of the current language weighs against every text candidate.
    /// </summary>
    private ScoreTerms[] AsTypedTermsOf(string asTypedCore, Source source, List<TextCandidate> texts) =>
        [
            TermsOf(asTypedCore, source.Layout.Language, source.Pack),
            .. texts.SelectMany(text => text.Candidates).Select(candidate => TermsOf(candidate.AsTypedCore, source.Layout.Language, source.Pack)),
        ];

    /// <summary>A text candidate's layouts as the scores see them: each with the terms of its core's rendering in its language.</summary>
    private ScoredLayout[] ScoredLayoutsOf(TextCandidate text) =>
        [.. text.Candidates.Select(candidate => new ScoredLayout(
            candidate.Layout.Id, candidate.Layout.Language, candidate.Pack.Facts.Script, TermsOf(candidate.Word, candidate.Layout.Language, candidate.Pack)))];

    /// <summary>
    /// Converts to a text candidate (ADR-0026): the whole token is replaced with its text. The layout is switched where the
    /// choice left one of its layouts; the decision names the language converted to where those left share one.
    /// </summary>
    private static Decision.Convert ConvertTo(TextCandidate text, ScoreChoice.Convert choice, string asTyped, BoundaryKind boundary, ThresholdSetId set) =>
        new(
            choice.TargetLanguage,
            new ReplacementPlan(asTyped.Length, text.Text, boundary, TargetLayoutOf(choice), expectedText: asTyped),
            set);

    /// <summary>The layout a choice switches to: the one it left, if it left one.</summary>
    private static LayoutId? TargetLayoutOf(ScoreChoice.Convert choice) => choice.Layouts is [var only] ? only.Layout : null;

    private ScoreTerms TermsOf(string word, string language, Pack pack) => _scorer.Terms(word, language, pack.Lexicon, pack.CharModel);

    private double Score(string word, string language, Pack pack, double prior) => _scorer.Score(word, language, pack.Lexicon, pack.CharModel, prior);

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
    /// the current layout, by the length rule (step 2), the veto (step 4) and the test of a word of another enabled language
    /// (ADR-0036); then the exceptions, on its core keys, and eligibility, on its core's rendering (step 5).
    /// </summary>
    /// <param name="candidate">The candidate.</param>
    /// <param name="keys">The token's keys.</param>
    /// <param name="source">The current layout.</param>
    /// <param name="shortWord">
    /// Whether the token is a short word the retroactive pair rule or a pack's list judges (tickets 030, 039): the length rule is not applied.
    /// </param>
    /// <param name="mayBeWord">Whether its as-typed core may be a word of the current language: at a sentence start (ADR-0056), or a blocked word (ADR-0066).</param>
    /// <param name="mayBeOtherWord">Whether it may be a word of another enabled language: a blocked word (ADR-0066).</param>
    /// <returns>Why the candidate is dropped; <see langword="null"/> when it is eligible.</returns>
    private NoActionReason? Judge(Candidate candidate, ReadOnlySpan<Keystroke> keys, Source source, bool shortWord = false, bool mayBeWord = false, bool mayBeOtherWord = false)
    {
        if (!shortWord && IsShort(candidate.AsTypedCore))
        {
            return NoActionReason.ShortWord;
        }

        if (!mayBeWord && IsWordOf(source, candidate.AsTypedCore))
        {
            return VetoOf(source, candidate.AsTypedCore);
        }

        if (!mayBeOtherWord && IsWordOfAnotherEnabledLanguage(source.Layout.Language, candidate.AsTypedCore))
        {
            return NoActionReason.OtherLanguageWord;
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
    /// The reason a word of the current language stays as typed (step 4): a shared word where it is also a word of another
    /// enabled language (ADR-0038), which records no context-history label; else the veto.
    /// </summary>
    private NoActionReason VetoOf(Source source, string core) =>
        IsWordOfAnotherEnabledLanguage(source.Layout.Language, core) ? NoActionReason.SharedWord : NoActionReason.Veto;

    /// <summary>
    /// The unseen twins of a token (ADR-0038): the languages of its candidate layouts, other than the current one, that no
    /// text candidate has a layout of (their renderings are no words of their languages, or a rule dropped them), each once.
    /// </summary>
    private static ScoredTwin[] TwinsOf(List<ScoredTwin> candidateLanguages, List<TextCandidate> texts) =>
        [.. candidateLanguages
            .Where(twin => !texts.Exists(text => text.Candidates.Exists(candidate => candidate.Layout.Language == twin.Language)))
            .Distinct()];

    /// <summary>
    /// The veto's test (ADR-0005): whether a core is a word of the current language, in its lexicon at the minimum veto
    /// frequency or more, or in its user lexicon.
    /// </summary>
    private bool IsWordOf(Source source, string core) => IsWordOf(source.Layout.Language, source.Pack, core);

    /// <summary>
    /// Whether a core is a word of an enabled language with a pack other than the one given (ADR-0036): the test of
    /// <see cref="IsWordOf(string, Pack, string)"/> in each of them. With <c>language</c> the current language, a core
    /// that passes stays as typed; typo correction never edits a word of any enabled language (ADR-0035) by this test and
    /// the veto's.
    /// </summary>
    private bool IsWordOfAnotherEnabledLanguage(string language, string core)
    {
        foreach (string other in enabledLanguages)
        {
            if (other != language && PackOf(other) is { } pack && IsWordOf(other, pack, core))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The language a telling word tells (CONTEXT, ADR-0079, ticket 138): that of a token that stays as a word of another enabled language (ADR-0036), where its core is a word of exactly one,
    /// one of the current layout's script with an installed layout, longer than a short word, not in ALL CAPS and no name, one its lexicon has capitalised only; a word of the user lexicon, which has no case, tells all the same.
    /// </summary>
    /// <param name="keys">The token's keys.</param>
    /// <param name="current">The layout it was typed in.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <returns>The language; <see langword="null"/> where it tells none.</returns>
    internal string? LanguageToldBy(ReadOnlySpan<Keystroke> keys, LayoutInfo current, IReadOnlyList<LayoutInfo> installed)
    {
        if (PackOf(current.Language) is not { } own || Segmentation.Interpret(keys, current.Map) is not { } reading)
        {
            return null;
        }

        string core = Rendering.Render(keys[reading.Core], current.Map)!;
        if (IsShort(core) || TokenFilter.IsAllCaps(core))
        {
            return null;
        }

        string[] others = [.. enabledLanguages.Where(other => other != current.Language && PackOf(other) is { } pack && IsWordOf(other, pack, core))];
        return others is [var told]
            && PackOf(told) is { } toldBy
            && toldBy.Facts.Script == own.Facts.Script
            && installed.Any(layout => layout.Language == told)
            && IsWordOf(told, toldBy, core.ToLowerInvariant())
                ? told
                : null;
    }

    /// <summary>
    /// The word test of one language (ADR-0005): a core in its lexicon at its pack's minimum veto frequency or more, or in
    /// its user lexicon.
    /// </summary>
    private bool IsWordOf(string language, Pack pack, string core) =>
        (pack.Lexicon.TryGetFrequency(core, out byte frequencyClass) && frequencyClass >= pack.Facts.MinVetoFreq)
        || _userData.ContainsWord(language, core);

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

    /// <summary>
    /// The token as the typo stage judges it for every layout (ticket 083): its as-typed core, the current layout with its pack,
    /// whether §5.4 left a text candidate, and the answers of its own rules once asked.
    /// </summary>
    private sealed class TypoToken(string asTypedCore, Source source, bool exactCandidate)
    {
        internal string AsTypedCore { get; } = asTypedCore;

        internal Source Source { get; } = source;

        internal bool ExactCandidate { get; } = exactCandidate;

        /// <summary>Whether the as-typed core is a word of an enabled language; not asked yet where <see langword="null"/>.</summary>
        internal bool? AsTypedWord { get; set; }

        /// <summary>Whether a typo exception names the as-typed word; not asked yet where <see langword="null"/>.</summary>
        internal bool? TypoException { get; set; }
    }

    /// <summary>A selection's word with a known source layout: its range, its script, and the source layout's key of each character (null where it types none).</summary>
    private sealed record SourcedWord(Range Range, string Script, Keystroke?[] Keys);

    /// <summary>The rendering of one or more eligible candidates (ADR-0026: text candidate).</summary>
    private sealed record TextCandidate(string Text, List<Candidate> Candidates);

    /// <summary>Where a conversion cycle may have typo texts (ticket 085): the token's focus and its app profile.</summary>
    internal readonly record struct ManualTypos(FocusSnapshot Focus, AppProfile Profile);

    /// <summary>
    /// One typo candidate of a typo text (ticket 085): the layout that types the text, the core of its interpretation there,
    /// the word it edits to, and, for a combined candidate, its candidate layout (null for a typo of the current language).
    /// </summary>
    private sealed record TypoText(LayoutInfo Layout, Range Core, string Word, Candidate? Combined);

    /// <summary>A token's typo texts (tickets 082, 083, 085): each text, its candidates' scores' terms and its candidates.</summary>
    private sealed class TypoTexts
    {
        internal List<string> Texts { get; } = [];

        internal List<List<ScoredTypo>> Scored { get; } = [];

        internal List<List<TypoText>> Candidates { get; } = [];

        /// <summary>The fixes in another language whose layout types the same letters (ADR-0074), none of them one of the texts.</summary>
        internal List<ScoredTypo> Rivals { get; } = [];

        internal void Add(string text, ScoredTypo scored, TypoText candidate)
        {
            int at = Texts.IndexOf(text);
            if (at < 0)
            {
                Texts.Add(text);
                Scored.Add([]);
                Candidates.Add([]);
                at = Texts.Count - 1;
            }

            Scored[at].Add(scored);
            Candidates[at].Add(candidate);
        }
    }
}
