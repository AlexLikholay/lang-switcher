using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Decides what to do with a token at a held boundary (ARCHITECTURE §5.4). Ticket 014's tracer rule, which M2 replaces
/// step by step with the full algorithm (tickets 021–025): convert iff the as-typed text is not in the current
/// language's lexicon and exactly one other installed layout's rendering is in the lexicon of that layout's language;
/// else no action. Whatever cannot be told for sure is no action: a current layout that is not installed or whose
/// language has no pack, a token that is not auto-convertible there (incomplete, or with a dead key: ticket 021), keys
/// it does not render, a candidate whose language has no pack, two candidates.
/// </summary>
/// <param name="lexicons">The lexicons of the languages that have a pack.</param>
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
            || Rendering.Render(keys, currentLayout.Map) is not { } asTyped
            || currentLexicon.TryGetFrequency(asTyped, out _))
        {
            return new Decision.NoAction();
        }

        LayoutInfo? target = null;
        string? targetText = null;
        foreach (LayoutInfo candidate in installed)
        {
            if (candidate.Id == current
                || Rendering.Render(keys, candidate.Map) is not { } rendering
                || lexicons.LexiconFor(candidate.Language) is not { } lexicon
                || !lexicon.TryGetFrequency(rendering, out _))
            {
                continue;
            }

            if (target is not null)
            {
                return new Decision.NoAction();
            }

            (target, targetText) = (candidate, rendering);
        }

        return target is null || targetText is null
            ? new Decision.NoAction()
            : new Decision.Convert(new ReplacementPlan(asTyped.Length, targetText, token.Boundary, target.Id, expectedText: asTyped));
    }
}
