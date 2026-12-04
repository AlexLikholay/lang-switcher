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
/// none of the current language, and it meets the <c>pair</c> threshold set.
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
/// <param name="retroactivePair">Whether the retroactive pair correction is on (step 9, ticket 030); off by default.</param>
internal sealed class DecisionPolicy(
    ILexiconProvider lexicons,
    IUserStore userData,
    IReadOnlySet<string> enabledLanguages,
    Thresholds thresholds,
    IDiagnosticsSink diagnostics,
    bool retroactivePair = false)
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
    /// <returns>The decision.</returns>
    internal Decision Decide(
        Token token,
        LayoutId current,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, LayoutId> lastManualLayouts,
        Token previous = default)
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
            if (filter.Judge(layout.Map, candidate.Pack.Facts) is { } blocked)
            {
                _diagnostics.Count(blocked);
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

        var context = new TieBreakContext(contextHistory, lastManualLayouts);
        Decision decision = Choose(texts, ScoreOfAsTyped(asTypedCore, source, texts, context), set, context, asTyped, token.Boundary);
        return decision is Decision.Convert conversion && _retroactivePair
            ? WithPair(conversion, texts.First(text => text.Text == conversion.Plan.Text), previous, source, installed, context)
            : decision;
    }

    /// <summary>
    /// Step 9, the retroactive pair correction (ADR-0006, ticket 030), where the setting is on: extends a conversion to the
    /// token before, the previous token before the boundary ended this one, when it is a short word that (a) is complete
    /// and was not converted manually, (b) ended at a Space, the buffer having kept it while only keys of this token
    /// followed (no edit or reset between them), (c) renders, in each layout the conversion left, as one text that is a
    /// word of the target language's lexicon or user lexicon and that no exception forbids, which the token filter passes,
    /// and (d) whose as-typed core, and that text's core keys rendered in the current layout, are no word of the current
    /// language; and (e) that text meets the <c>pair</c> threshold set: its score in the target language less the as-typed
    /// text's (scored as for a token), and less every other eligible text's of the short word. The conversion must name its
    /// target language, so that the direction is known. One plan then replaces the short word, its Space and the token.
    /// </summary>
    /// <returns>The conversion extended, or as it was.</returns>
    private Decision.Convert WithPair(
        Decision.Convert conversion, TextCandidate converted, Token previous, Source source, IReadOnlyList<LayoutInfo> installed, TieBreakContext context)
    {
        ReadOnlySpan<Keystroke> keys = previous.Keys;
        if (conversion.TargetLanguage is not { } target
            || previous.Boundary != BoundaryKind.Space
            || previous.IsManual
            || keys.IsEmpty
            || !previous.IsAutoConvertibleIn(source.Layout.Map) // An incomplete token is not either.
            || Segmentation.Interpret(keys, source.Layout.Map) is not { } own)
        {
            return conversion;
        }

        string asTypedCore = Rendering.Render(keys[own.Core], source.Layout.Map)!;
        if (!IsShort(asTypedCore) || IsWordOf(source, asTypedCore))
        {
            return conversion;
        }

        string asTyped = Rendering.Render(keys, source.Layout.Map)!;
        var filter = new TokenFilter(keys, source.Layout.Map, PacksOf(installed));
        List<TextCandidate> texts = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, keys, source, asTyped) is { } candidate
                && filter.Judge(layout.Map, candidate.Pack.Facts) is null
                && Judge(candidate, keys, source, shortWord: true) is null)
            {
                AddTo(texts, candidate);
            }
        }

        // The layouts the conversion left: its target layout, else those of its text of the target language.
        List<Candidate> layouts = converted.Candidates.FindAll(candidate => conversion.Plan.TargetLayout is LayoutId layout
            ? candidate.Layout.Id == layout
            : candidate.Layout.Language == target);
        if (texts.Find(text => layouts.TrueForAll(layout => text.Candidates.Exists(candidate => candidate.Layout.Id == layout.Layout.Id))) is not { } pair)
        {
            return conversion;
        }

        ThresholdSet set = _thresholds.Pair;
        double score = double.NegativeInfinity;
        foreach (Candidate candidate in pair.Candidates.FindAll(candidate => candidate.Layout.Language == target))
        {
            score = Math.Max(score, Score(candidate.Word, target, candidate.Pack, context.PriorOf(target)));
        }

        // As MarginOf: +∞ with no other text, and Math.Min keeps a NaN.
        double margin = double.PositiveInfinity;
        foreach (TextCandidate other in texts)
        {
            if (!ReferenceEquals(other, pair))
            {
                margin = Math.Min(margin, score - ScoreOf(other, context));
            }
        }

        if (!(score - ScoreOfAsTyped(asTypedCore, source, texts, context) >= set.Act) || !(margin >= set.Margin))
        {
            return conversion;
        }

        List<UndoException> exceptions = [];
        foreach (Candidate candidate in pair.Candidates)
        {
            if (!Holds(exceptions, keys[candidate.Reading.Core], candidate.Layout.Language))
            {
                exceptions.Add(new UndoException(keys[candidate.Reading.Core].ToArray(), source.Layout.Language, candidate.Layout.Language));
            }
        }

        ReplacementPlan plan = conversion.Plan;
        return conversion with
        {
            Plan = new ReplacementPlan(
                asTyped.Length + 1 + plan.Backspaces, $"{pair.Text} {plan.Text}", plan.Boundary, plan.TargetLayout, $"{asTyped} {plan.ExpectedText}"),
            Pair = new RetroactivePair(plan.Text, exceptions),
        };
    }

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
        List<UndoException> exceptions = [];
        foreach (LayoutInfo layout in installed)
        {
            if (CandidateOf(layout, keys, source, asTyped) is { } candidate
                && candidate.Rendering == text
                && filter.Judge(layout.Map, candidate.Pack.Facts) is null
                && Judge(candidate, keys, source) is null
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
    /// <returns>The texts, best first; none when no layout types other text.</returns>
    internal IReadOnlyList<ManualTarget> ManualTargetsFor(
        Token token, LayoutInfo shown, IReadOnlyList<LayoutInfo> installed, IReadOnlyList<string> contextHistory)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;
        if (Rendering.Render(keys, shown.Map) is not { } onScreen)
        {
            return [];
        }

        var context = new TieBreakContext(contextHistory, new Dictionary<string, LayoutId>());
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

        // Stable: equal scores keep the installed order; a score that is not a number comes last.
        return [.. texts.OrderByDescending(text => text.Score).Select(text => text.Target)];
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
        IReadOnlyDictionary<string, LayoutId> lastManualLayouts)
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

        var context = new TieBreakContext(contextHistory, lastManualLayouts);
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
        IReadOnlyDictionary<string, LayoutId> lastManualLayouts)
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
            ?? (lastManualLayouts.TryGetValue(script, out LayoutId manual) ? sources.FirstOrDefault(layout => layout.Id == manual) : null);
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
        string language, string script, LayoutInfo current, IReadOnlyList<LayoutInfo> installed, IReadOnlyDictionary<string, LayoutId> lastManualLayouts)
    {
        if (current.Language == language)
        {
            return current;
        }

        if (lastManualLayouts.TryGetValue(script, out LayoutId manual)
            && installed.FirstOrDefault(layout => layout.Id == manual && layout.Language == language) is { } manualLayout)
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
    /// Steps 6 to 8: scores the text candidates, and converts to the best when its Evidence over the as-typed text reaches
    /// the set's <c>T_act</c> and its Margin over every other text the set's <c>T_margin</c>. Otherwise the same-script
    /// tie-break may pick the best text or the second, when the two share a script; the text it picks must then reach
    /// <c>T_act</c> itself and score at least <c>T_margin</c> over every text but the one it tied with. The comparisons
    /// are written so that a score that is not a number fails them, and a Margin that is not a number is no tie to break.
    /// </summary>
    private Decision Choose(List<TextCandidate> texts, double asTypedScore, ThresholdSetId setId, TieBreakContext context, string asTyped, BoundaryKind boundary)
    {
        ThresholdSet set = _thresholds[setId];
        double[] scores = [.. texts.Select(text => ScoreOf(text, context))];
        int best = IndexOfBest(scores);
        if (!(scores[best] - asTypedScore >= set.Act))
        {
            return NoAction(NoActionReason.InsufficientEvidence);
        }

        double margin = MarginOf(scores, best, besides: best);
        if (margin >= set.Margin)
        {
            return ConvertTo(texts[best], context, asTyped, boundary, setId);
        }

        if (double.IsNaN(margin))
        {
            return NoAction(NoActionReason.Ambiguous);
        }

        int second = IndexOfBest(scores, besides: best);
        if (Pick(texts[best], texts[second], context) is not { } pickedBest)
        {
            return NoAction(NoActionReason.Ambiguous);
        }

        (int picked, int tiedWith) = pickedBest ? (best, second) : (second, best);
        if (!(scores[picked] - asTypedScore >= set.Act))
        {
            return NoAction(NoActionReason.InsufficientEvidence);
        }

        return MarginOf(scores, picked, besides: tiedWith) >= set.Margin
            ? ConvertTo(texts[picked], context, asTyped, boundary, setId)
            : NoAction(NoActionReason.Ambiguous);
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
    /// layout of it; else the one with the last manual layout of their script. Texts of different scripts are no tie it
    /// breaks.
    /// </summary>
    /// <returns>Whether it picks the first text, the second; <see langword="null"/> when it cannot tell.</returns>
    private static bool? Pick(TextCandidate first, TextCandidate second, TieBreakContext context)
    {
        if (ScriptOf(first) is not { } script || ScriptOf(second) != script)
        {
            return null;
        }

        if (context.PreferredAmong([.. first.Candidates, .. second.Candidates]) is { } language)
        {
            bool inFirst = first.Candidates.Exists(candidate => candidate.Layout.Language == language);
            if (inFirst != second.Candidates.Exists(candidate => candidate.Layout.Language == language))
            {
                return inFirst;
            }
        }

        if (context.LastManualLayouts.TryGetValue(script, out LayoutId manual))
        {
            if (first.Candidates.Exists(candidate => candidate.Layout.Id == manual))
            {
                return true;
            }

            if (second.Candidates.Exists(candidate => candidate.Layout.Id == manual))
            {
                return false;
            }
        }

        return null;
    }

    /// <summary>The script of a text candidate's layouts' languages; <see langword="null"/> when they are of several.</summary>
    private static string? ScriptOf(TextCandidate text)
    {
        string script = text.Candidates[0].Pack.Facts.Script;
        return text.Candidates.TrueForAll(candidate => candidate.Pack.Facts.Script == script) ? script : null;
    }

    /// <summary>
    /// Converts to a text candidate (ADR-0026): the whole token is replaced with its text. The layout is switched where it
    /// has one layout, or where the tie-break tells which of its layouts: those of the language with more labels in the
    /// context history, if one has more, and of those the last manual layout of its script, if it is one of them. The
    /// decision names the language converted to where the layouts left share one.
    /// </summary>
    private static Decision.Convert ConvertTo(TextCandidate text, TieBreakContext context, string asTyped, BoundaryKind boundary, ThresholdSetId set)
    {
        List<Candidate> layouts = text.Candidates;
        if (context.PreferredAmong(layouts) is { } language)
        {
            layouts = layouts.FindAll(candidate => candidate.Layout.Language == language);
        }

        if (layouts.FindAll(context.IsLastManualLayout) is [var manual])
        {
            layouts = [manual];
        }

        string targetLanguage = layouts[0].Layout.Language;
        return new Decision.Convert(
            layouts.TrueForAll(candidate => candidate.Layout.Language == targetLanguage) ? targetLanguage : null,
            new ReplacementPlan(asTyped.Length, text.Text, boundary, layouts is [var only] ? only.Layout.Id : null, expectedText: asTyped),
            set);
    }

    /// <summary>
    /// The as-typed text's score (step 6): the best of its readings in the current language, its own as-typed core and
    /// each eligible candidate's, so that a reading that is a word of the current language weighs against every text
    /// candidate; each with the current language's context prior. Math.Max keeps a NaN.
    /// </summary>
    private double ScoreOfAsTyped(string asTypedCore, Source source, List<TextCandidate> texts, TieBreakContext context)
    {
        double prior = context.PriorOf(source.Layout.Language);
        double score = Score(asTypedCore, source.Layout.Language, source.Pack, prior);
        foreach (TextCandidate text in texts)
        {
            foreach (Candidate candidate in text.Candidates)
            {
                score = Math.Max(score, Score(candidate.AsTypedCore, source.Layout.Language, source.Pack, prior));
            }
        }

        return score;
    }

    /// <summary>
    /// A text candidate's score (step 6): the best of its layouts, its core's rendering in each one's language, with that
    /// language's context prior. Math.Max keeps a NaN.
    /// </summary>
    private double ScoreOf(TextCandidate text, TieBreakContext context)
    {
        double score = double.NegativeInfinity;
        foreach (Candidate candidate in text.Candidates)
        {
            score = Math.Max(score, Score(candidate.Word, candidate.Layout.Language, candidate.Pack, context.PriorOf(candidate.Layout.Language)));
        }

        return score;
    }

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
    /// the current layout, by the length rule (step 2) and the veto (step 4); then the exceptions, on its core keys, and
    /// eligibility, on its core's rendering (step 5).
    /// </summary>
    /// <param name="candidate">The candidate.</param>
    /// <param name="keys">The token's keys.</param>
    /// <param name="source">The current layout.</param>
    /// <param name="shortWord">
    /// Whether the token is a short word the retroactive pair rule judges (ticket 030): the length rule is not applied.
    /// </param>
    /// <returns>Why the candidate is dropped; <see langword="null"/> when it is eligible.</returns>
    private NoActionReason? Judge(Candidate candidate, ReadOnlySpan<Keystroke> keys, Source source, bool shortWord = false)
    {
        if (!shortWord && IsShort(candidate.AsTypedCore))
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

    /// <summary>A selection's word with a known source layout: its range, its script, and the source layout's key of each character (null where it types none).</summary>
    private sealed record SourcedWord(Range Range, string Script, Keystroke?[] Keys);

    /// <summary>The rendering of one or more eligible candidates (ADR-0026: text candidate).</summary>
    private sealed record TextCandidate(string Text, List<Candidate> Candidates);

    /// <summary>
    /// What the context prior and the same-script tie-break read (ticket 025): the languages of the labels of the context
    /// history of the focus the token was typed in, and the last manual layout of each script, by the script's name.
    /// </summary>
    private readonly record struct TieBreakContext(IReadOnlyList<string> History, IReadOnlyDictionary<string, LayoutId> LastManualLayouts)
    {
        /// <summary>A language's context prior: the share of its labels among the history's, from 0 to 1; 0 without a history.</summary>
        internal double PriorOf(string language) => History.Count == 0 ? 0 : (double)LabelsOf(language) / History.Count;

        /// <summary>
        /// Of the languages of the candidates given, the one with more labels in the history than each other one;
        /// <see langword="null"/> when none has (none has a label, or the most labels are two languages' alike).
        /// </summary>
        internal string? PreferredAmong(List<Candidate> candidates)
        {
            string? preferred = null;
            int most = 0;
            foreach (string language in candidates.Select(candidate => candidate.Layout.Language).Distinct(StringComparer.Ordinal))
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

        /// <summary>Whether a candidate's layout is the last manual layout of its language's script.</summary>
        internal bool IsLastManualLayout(Candidate candidate) =>
            LastManualLayouts.TryGetValue(candidate.Pack.Facts.Script, out LayoutId manual) && manual == candidate.Layout.Id;

        private int LabelsOf(string language)
        {
            int labels = 0;
            foreach (string label in History)
            {
                labels += label == language ? 1 : 0;
            }

            return labels;
        }
    }
}
