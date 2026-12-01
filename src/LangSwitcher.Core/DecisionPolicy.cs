using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Decides what to do with a token at a held boundary (ARCHITECTURE §5.4). Ticket 014's tracer rule, which M2 replaces
/// step by step with the full algorithm (tickets 021–025): convert iff the as-typed text is not in the current
/// language's lexicon and exactly one candidate's rendering is in the lexicon of that layout's language; else no
/// action. The candidates are the other installed layouts whose language has a pack and that render the keys; the token
/// filter judges them first (step 3, ticket 022), and when it blocks every one the reason is
/// <see cref="NoActionReason.Filtered"/>. Whatever cannot be told for sure is no action: a current layout that is not
/// installed or whose language has no pack, a token that is not auto-convertible there (incomplete, or with a dead key:
/// ticket 021), keys it does not render, two candidates.
/// </summary>
/// <param name="lexicons">The lexicons and pack facts of the languages that have a pack.</param>
internal sealed class DecisionPolicy(ILexiconProvider lexicons)
{
    /// <summary>Decides on a token.</summary>
    /// <param name="token">The token a boundary ended; a correction re-emits that boundary.</param>
    /// <param name="current">The active layout, under which the keys were typed.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <returns>The decision.</returns>
    internal Decision Decide(Token token, LayoutId current, IReadOnlyList<LayoutInfo> installed)
    {
        ReadOnlySpan<Keystroke> keys = token.Keys;
        LayoutInfo? currentLayout = installed.FirstOrDefault(layout => layout.Id == current);
        if (currentLayout is null
            || !token.IsAutoConvertibleIn(currentLayout.Map)
            || lexicons.LexiconFor(currentLayout.Language) is not { } currentLexicon
            || Rendering.Render(keys, currentLayout.Map) is not { } asTyped)
        {
            return new Decision.NoAction(NoActionReason.Unspecified);
        }

        // The token filter (step 3) before the veto: the shape rules on the as-typed core, the character rules per candidate.
        var filter = new TokenFilter(keys, currentLayout.Map, PacksOf(installed));
        bool anyCandidate = false;
        List<Candidate> passed = [];
        foreach (LayoutInfo layout in installed)
        {
            if (layout.Id == current
                || lexicons.LexiconFor(layout.Language) is not { } lexicon
                || lexicons.LanguageInfoFor(layout.Language) is not { } language
                || Rendering.Render(keys, layout.Map) is not { } rendering)
            {
                continue;
            }

            anyCandidate = true;
            if (filter.Judge(layout.Map, language) is null)
            {
                passed.Add(new Candidate(layout, lexicon, rendering));
            }
        }

        if (anyCandidate && passed.Count == 0)
        {
            return new Decision.NoAction(NoActionReason.Filtered);
        }

        // The tracer's veto and eligibility, which ticket 023 replaces.
        if (currentLexicon.TryGetFrequency(asTyped, out _))
        {
            return new Decision.NoAction(NoActionReason.Unspecified);
        }

        Candidate? target = null;
        foreach (Candidate candidate in passed)
        {
            if (!candidate.Lexicon.TryGetFrequency(candidate.Rendering, out _))
            {
                continue;
            }

            if (target is not null)
            {
                return new Decision.NoAction(NoActionReason.Unspecified);
            }

            target = candidate;
        }

        return target is not { } chosen
            ? new Decision.NoAction(NoActionReason.Unspecified)
            : new Decision.Convert(new ReplacementPlan(asTyped.Length, chosen.Rendering, token.Boundary, chosen.Layout.Id, expectedText: asTyped));
    }

    /// <summary>The packs of the installed layouts' languages.</summary>
    private IEnumerable<ILanguageInfo> PacksOf(IReadOnlyList<LayoutInfo> installed) =>
        installed.Select(layout => lexicons.LanguageInfoFor(layout.Language)).OfType<ILanguageInfo>();

    /// <summary>A candidate layout that passed the token filter, with its language's lexicon and its rendering of the keys.</summary>
    private readonly record struct Candidate(LayoutInfo Layout, ILexicon Lexicon, string Rendering);
}
