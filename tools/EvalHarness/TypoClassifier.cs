using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// Whether a token with a synthetic typo is a *correctable typo token* (ADR-0035, CONTEXT *Typo corpus*), and if not, the
/// first hard rule of typo correction (ARCHITECTURE §5.7 steps 1–2) that rules it out, in the policy's order.
/// </summary>
public enum TypoCorrectability
{
    /// <summary>Typo correction can fix it: every hard rule lets it through, and its original is a word of its lexicon.</summary>
    Correctable,

    /// <summary>Combined mode only: its keys type the same text in the layout it was typed in as in its own.</summary>
    NotBroken,

    /// <summary>A key of it is a dead key in the layout it was typed in.</summary>
    DeadKey,

    /// <summary>The layout it was typed in or its own does not render a key of it, or reads no word in it.</summary>
    NotRendered,

    /// <summary>Its as-typed core, or its core in its own layout, has fewer than 5 letters (ADR-0035).</summary>
    ShortWord,

    /// <summary>The token filter blocks its own layout.</summary>
    Filtered,

    /// <summary>Its as-typed core, or its own core's keys rendered as typed, is a word of the language typed in.</summary>
    Veto,

    /// <summary>Its as-typed core, or its own core's keys rendered as typed, is a word of another enabled language.</summary>
    OtherLanguageWord,

    /// <summary>Its own core with one apostrophe inserted between two characters is a word of its language (ADR-0042).</summary>
    LeftOutApostrophe,

    /// <summary>A layout other than the one typed in types an eligible word with its keys: the exact conversion comes first.</summary>
    ExactConversion,

    /// <summary>Its core is in Title case and not at a known sentence start: probably a name (ADR-0035).</summary>
    NotSentenceStart,

    /// <summary>Its original's core is no word of its language's lexicon.</summary>
    NotEligible,
}

/// <summary>
/// Classifies typo tokens (ticket 080) as the decision policy will judge them (ARCHITECTURE §5.7), with the engine's own
/// stages (segmentation, rendering, the token filter): a token typed with its own layout's keys, in that layout (typo mode)
/// or in another (combined mode). Its as-typed core and its own core must have 5 letters or more; the token filter must let
/// its own layout through; neither its as-typed core nor its own core's keys rendered as typed may be a word of any enabled
/// language (the installed layouts' languages, lexicon at any frequency); its own core with one apostrophe inserted may not
/// be a word of its language (ADR-0042); no other layout may convert it exactly (a
/// correctable token of ADR-0023 with that layout as the truth); a Title-case core must be at a known sentence start; and
/// its original's core must be a word of its language. There is no user data and no typo exception.
/// </summary>
internal static class TypoClassifier
{
    /// <summary>Classifies a typo token.</summary>
    /// <param name="keys">Its printable key-downs, typed with its own layout's keys.</param>
    /// <param name="typedIn">The layout current while it was typed.</param>
    /// <param name="truth">Its own layout.</param>
    /// <param name="original">The token as its document has it, without the typo.</param>
    /// <param name="sentenceStart">Whether it is at a known sentence start (<see cref="IsSentenceStart"/>).</param>
    /// <param name="installed">The installed layouts.</param>
    /// <param name="lexicons">The packs.</param>
    /// <exception cref="InvalidOperationException">A layout's language has no pack.</exception>
    internal static TypoCorrectability Classify(
        IReadOnlyList<Keystroke> keys, LayoutInfo typedIn, LayoutInfo truth, string original, bool sentenceStart, IReadOnlyList<LayoutInfo> installed, ILexiconProvider lexicons)
    {
        ReadOnlySpan<Keystroke> span = [.. keys];
        string? asTyped = Rendering.Render(span, typedIn.Map);
        string? rendering = Rendering.Render(span, truth.Map);
        if (typedIn != truth && asTyped is not null && asTyped == rendering)
        {
            return TypoCorrectability.NotBroken;
        }

        if (!new Token(span, BoundaryKind.Space, isIncomplete: false).IsAutoConvertibleIn(typedIn.Map))
        {
            return TypoCorrectability.DeadKey;
        }

        if (asTyped is null
            || rendering is null
            || Segmentation.Interpret(span, typedIn.Map) is not { } own
            || Segmentation.Interpret(span, truth.Map) is not { } reading)
        {
            return TypoCorrectability.NotRendered;
        }

        ILanguageInfo truthFacts = lexicons.LanguageInfoFor(truth.Language) ?? throw NoPack(truth.Language);
        ILexicon truthLexicon = lexicons.LexiconFor(truth.Language) ?? throw NoPack(truth.Language);
        string asTypedCore = Rendering.Render(span[own.Core], typedIn.Map)!;
        string trueCore = Rendering.Render(span[reading.Core], truth.Map)!;
        if (Scalars(asTypedCore) < TypoGenerator.MinLetters || Scalars(trueCore) < TypoGenerator.MinLetters)
        {
            return TypoCorrectability.ShortWord;
        }

        var filter = new TokenFilter(span, typedIn.Map, installed.Select(layout => lexicons.LanguageInfoFor(layout.Language)).OfType<ILanguageInfo>());
        if (filter.Judge(truth.Map, truthFacts) is not null)
        {
            return TypoCorrectability.Filtered;
        }

        foreach (string core in new[] { asTypedCore, Rendering.Render(span[reading.Core], typedIn.Map)! })
        {
            if (lexicons.LexiconFor(typedIn.Language) is { } lexicon && lexicon.TryGetFrequency(core, out _))
            {
                return TypoCorrectability.Veto;
            }

            if (installed.Any(layout => layout.Language != typedIn.Language && lexicons.LexiconFor(layout.Language) is { } other && other.TryGetFrequency(core, out _)))
            {
                return TypoCorrectability.OtherLanguageWord;
            }
        }

        if (LeftOutApostrophe.In(trueCore, truthFacts, form => truthLexicon.TryGetFrequency(form, out _)))
        {
            return TypoCorrectability.LeftOutApostrophe;
        }

        if (installed.Any(layout => layout != typedIn
            && CorrectableClassifier.Classify(keys, typedIn, layout, installed, lexicons).Result == Correctability.Correctable))
        {
            return TypoCorrectability.ExactConversion;
        }

        if (IsTitleCase(trueCore) && !sentenceStart)
        {
            return TypoCorrectability.NotSentenceStart;
        }

        return Evaluation.KeysOf(original, truth) is { } originalKeys
            && Segmentation.Interpret(originalKeys, truth.Map) is { } originalReading
            && truthLexicon.TryGetFrequency(original[originalReading.Core], out _)
                ? TypoCorrectability.Correctable
                : TypoCorrectability.NotEligible;
    }

    /// <summary>
    /// Whether a token follows a known sentence start (ADR-0035): the token before it ends in <c>.</c>, <c>!</c>, <c>?</c> or
    /// <c>…</c>. The first token of a document follows none (every boundary the harness types is a Space, never Enter).
    /// </summary>
    /// <param name="previous">The token before, as its document has it; none for the first.</param>
    internal static bool IsSentenceStart(string? previous) => previous is { Length: > 0 } && previous[^1] is '.' or '!' or '?' or '…';

    /// <summary>A core in Title case: its first letter upper case, and not every letter (ALL CAPS is no name).</summary>
    private static bool IsTitleCase(string core) =>
        core.FirstOrDefault(char.IsLetter) is char first && char.IsUpper(first) && core.Where(char.IsLetter).Any(char.IsLower);

    /// <summary>A core's length in Unicode scalars, as the policy counts letters.</summary>
    private static int Scalars(string core) => core.EnumerateRunes().Count();

    private static InvalidOperationException NoPack(string language) => new($"The language {language} has no pack.");
}
