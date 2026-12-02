using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Decides what to do with a token at a held boundary (ARCHITECTURE §5.4): the hard rules before scoring (ticket 023), on
/// the token's interpretations (step 1, ticket 021). Each rule that leaves nothing to convert ends in its
/// <see cref="NoActionReason"/>:
/// <list type="number">
/// <item>
/// The preconditions: the current layout is installed, the token is complete and has no dead key there, the current
/// language has a pack, and the current layout types every key.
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
/// The eligible candidates that type the same text are one text candidate with a set of layouts (ADR-0026). Until scoring
/// and the same-script tie-break (tickets 024, 025), one text candidate converts: the whole token is replaced with its
/// rendering, edges included, and the layout is switched only when the text candidate has a single layout. Text candidates
/// of different texts are <see cref="NoActionReason.Ambiguous"/>.
/// </item>
/// </list>
/// When every candidate the filter passed is dropped, the reason is the latest of theirs, in the order of
/// <see cref="NoActionReason"/>. The rules on the as-typed core come first in their steps, so a word of the current
/// language is vetoed even where a candidate's core is short.
/// </summary>
/// <param name="lexicons">The lexicons and pack facts of the languages that have a pack.</param>
/// <param name="userData">The user's own data: user lexicon and exceptions.</param>
/// <param name="enabledLanguages">The languages enabled in the settings: only their layouts are candidates.</param>
internal sealed class DecisionPolicy(ILexiconProvider lexicons, IUserStore userData, IReadOnlySet<string> enabledLanguages)
{
    /// <summary>The longest short word, in characters (ADR-0006).</summary>
    private const int ShortWordLength = 2;

    /// <summary>Decides on a token.</summary>
    /// <param name="token">The token a boundary ended; a correction re-emits that boundary.</param>
    /// <param name="current">The active layout, under which the keys were typed.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <returns>The decision.</returns>
    internal Decision Decide(Token token, LayoutId current, IReadOnlyList<LayoutInfo> installed)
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

        if (lexicons.LexiconFor(currentLayout.Language) is not { } currentLexicon
            || lexicons.LanguageInfoFor(currentLayout.Language) is not { } currentPack)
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

        var source = new Source(currentLayout, currentLexicon, currentPack.MinVetoFreq);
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
            if (filter.Judge(layout.Map, candidate.Pack) is not null)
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

        return texts switch
        {
            [] => NoAction(lastStepReached!.Value),
            [var text] => new Decision.Convert(
                new ReplacementPlan(asTyped.Length, text.Text, token.Boundary, text.Layouts is [var only] ? only.Id : null, expectedText: asTyped)),
            _ => NoAction(NoActionReason.Ambiguous),
        };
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
                text.Layouts.Add(candidate.Layout);
                return;
            }
        }

        texts.Add(new TextCandidate(candidate.Rendering, [candidate.Layout]));
    }

    /// <summary>
    /// A layout as a candidate: another installed layout of a language enabled in the settings and with a pack, which types
    /// every key and other text than the as-typed text; converting to a layout that types the same text would change only
    /// the layout. <see langword="null"/> for any other layout.
    /// </summary>
    private Candidate? CandidateOf(LayoutInfo layout, ReadOnlySpan<Keystroke> keys, Source source, string asTyped)
    {
        if (layout.Id == source.Layout.Id
            || !enabledLanguages.Contains(layout.Language)
            || lexicons.LexiconFor(layout.Language) is not { } lexicon
            || lexicons.LanguageInfoFor(layout.Language) is not { } pack
            || Segmentation.Interpret(keys, layout.Map) is not { } reading)
        {
            return null;
        }

        string rendering = Rendering.Render(keys, layout.Map)!;
        return rendering == asTyped ? null : new Candidate(layout, lexicon, pack, reading, rendering);
    }

    /// <summary>
    /// Judges a candidate the token filter passed, in the order of the steps: its as-typed core, its core keys rendered in
    /// the current layout, by the length rule (step 2) and the veto (step 4); then the exceptions, on its core keys, and
    /// eligibility, on its core's rendering (step 5).
    /// </summary>
    /// <returns>Why the candidate is dropped; <see langword="null"/> when it is eligible.</returns>
    private NoActionReason? Judge(Candidate candidate, ReadOnlySpan<Keystroke> keys, Source source)
    {
        ReadOnlySpan<Keystroke> core = keys[candidate.Reading.Core];
        string asTypedCore = Rendering.Render(core, source.Layout.Map)!;
        if (IsShort(asTypedCore))
        {
            return NoActionReason.ShortWord;
        }

        if (IsWordOf(source, asTypedCore))
        {
            return NoActionReason.Veto;
        }

        if (userData.HasException(core, source.Layout.Language, candidate.Layout.Language))
        {
            return NoActionReason.Exception;
        }

        string word = Rendering.Render(core, candidate.Layout.Map)!;
        return candidate.Lexicon.TryGetFrequency(word, out _) || userData.ContainsWord(candidate.Layout.Language, word)
            ? null
            : NoActionReason.NotEligible;
    }

    /// <summary>
    /// The veto's test (ADR-0005): whether a core is a word of the current language, in its lexicon at the minimum veto
    /// frequency or more, or in its user lexicon.
    /// </summary>
    private bool IsWordOf(Source source, string core) =>
        (source.Lexicon.TryGetFrequency(core, out byte frequencyClass) && frequencyClass >= source.MinVetoFreq)
        || userData.ContainsWord(source.Layout.Language, core);

    /// <summary>The packs of the installed layouts' languages.</summary>
    private IEnumerable<ILanguageInfo> PacksOf(IReadOnlyList<LayoutInfo> installed) =>
        installed.Select(layout => lexicons.LanguageInfoFor(layout.Language)).OfType<ILanguageInfo>();

    /// <summary>The current layout, the layout the token was typed in, with its language's lexicon and minimum veto frequency.</summary>
    private readonly record struct Source(LayoutInfo Layout, ILexicon Lexicon, byte MinVetoFreq);

    /// <summary>A candidate layout with its language's lexicon and pack facts, its interpretation and its rendering of the keys.</summary>
    private readonly record struct Candidate(LayoutInfo Layout, ILexicon Lexicon, ILanguageInfo Pack, Interpretation Reading, string Rendering);

    /// <summary>The rendering of one or more eligible candidates, with their layouts (ADR-0026: text candidate).</summary>
    private sealed record TextCandidate(string Text, List<LayoutInfo> Layouts);
}
