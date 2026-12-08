using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// Whether a token typed in the wrong layout is a *correctable token* (ADR-0023, CONTEXT), and if not, the first hard rule
/// of the decision policy (ARCHITECTURE §5.4) that rules its true layout out, in the policy's order.
/// </summary>
public enum Correctability
{
    /// <summary>The v1 policy can fix it: every hard rule lets the true layout through as an eligible candidate.</summary>
    Correctable,

    /// <summary>Its keys type the same text in the layout it was typed in as in its true layout: nothing is wrong.</summary>
    NotBroken,

    /// <summary>A key of it is a dead key in the layout it was typed in.</summary>
    DeadKey,

    /// <summary>The layout it was typed in or its true layout does not render a key of it, or reads no word in it.</summary>
    NotRendered,

    /// <summary>The length rule: its as-typed core, or its true core's keys rendered as typed, has at most 2 characters.</summary>
    ShortWord,

    /// <summary>The token filter blocks its true layout.</summary>
    Filtered,

    /// <summary>The veto: its as-typed core, or its true core's keys rendered as typed, is a word of the language typed in.</summary>
    Veto,

    /// <summary>
    /// A word of another enabled language (ADR-0036): its as-typed core, or its true core's keys rendered as typed, is no
    /// word of the language typed in but a word of another language of the installed layouts.
    /// </summary>
    OtherLanguageWord,

    /// <summary>Its true core is no word of its language's lexicon.</summary>
    NotEligible,
}

/// <summary>A token's correctability, with what the report breaks recall down by.</summary>
/// <param name="Result">Its correctability.</param>
/// <param name="LengthRuleCost">
/// Whether only the length rule keeps it from being correctable: a word of three letters or more whose ambiguous edge key
/// makes its as-typed core short (`'nj` for <c>это</c>; ARCHITECTURE §5.4 step 2).
/// </param>
/// <param name="TargetClass">The frequency class of its true core in its language's lexicon, where it is correctable.</param>
internal readonly record struct TokenClass(Correctability Result, bool LengthRuleCost, byte TargetClass);

/// <summary>
/// Classifies the tokens of broken text (ADR-0023): a wrong-layout token is correctable when its rendered length is at least
/// 3, its true-layout rendering is in the target lexicon, its as-typed rendering is no valid word of the source language
/// nor of another enabled language (ADR-0036; the languages of the installed layouts with a pack are the enabled ones),
/// it passes the token filter and it has no dead key. Each rule is judged as the decision policy judges it, with the
/// engine's own stages (segmentation, rendering, the token filter), for the true layout as the candidate; there is no user
/// data and no exception.
/// </summary>
internal static class CorrectableClassifier
{
    /// <summary>Classifies a token.</summary>
    /// <param name="keys">The token's printable key-downs, typed with its true layout's keys.</param>
    /// <param name="typedIn">The layout current while it was typed.</param>
    /// <param name="truth">Its true layout.</param>
    /// <param name="installed">The installed layouts: the token filter knows the letters of their languages' packs.</param>
    /// <param name="lexicons">The packs.</param>
    /// <returns>Its class.</returns>
    /// <exception cref="InvalidOperationException">A layout's language has no pack.</exception>
    internal static TokenClass Classify(
        IReadOnlyList<Keystroke> keys,
        LayoutInfo typedIn,
        LayoutInfo truth,
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider lexicons)
    {
        Correctability result = Judge(keys, typedIn, truth, installed, lexicons, lengthRule: true, out byte targetClass);
        bool cost = result == Correctability.ShortWord
            && Judge(keys, typedIn, truth, installed, lexicons, lengthRule: false, out _) == Correctability.Correctable
            && TrueCoreLength(keys, truth) > 2;
        return new TokenClass(result, cost, targetClass);
    }

    private static Correctability Judge(
        IReadOnlyList<Keystroke> keyList,
        LayoutInfo typedIn,
        LayoutInfo truth,
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider lexicons,
        bool lengthRule,
        out byte targetClass)
    {
        targetClass = 0;
        ReadOnlySpan<Keystroke> keys = [.. keyList];
        string? asTyped = Rendering.Render(keys, typedIn.Map);
        string? rendering = Rendering.Render(keys, truth.Map);
        if (asTyped is not null && asTyped == rendering)
        {
            return Correctability.NotBroken;
        }

        if (!new Token(keys, BoundaryKind.Space, isIncomplete: false).IsAutoConvertibleIn(typedIn.Map))
        {
            return Correctability.DeadKey;
        }

        if (asTyped is null
            || rendering is null
            || Segmentation.Interpret(keys, typedIn.Map) is not { } own
            || Segmentation.Interpret(keys, truth.Map) is not { } reading)
        {
            return Correctability.NotRendered;
        }

        ILexicon source = lexicons.LexiconFor(typedIn.Language) ?? throw NoPack(typedIn.Language);
        ILanguageInfo sourceFacts = lexicons.LanguageInfoFor(typedIn.Language) ?? throw NoPack(typedIn.Language);
        ILexicon target = lexicons.LexiconFor(truth.Language) ?? throw NoPack(truth.Language);
        ILanguageInfo targetFacts = lexicons.LanguageInfoFor(truth.Language) ?? throw NoPack(truth.Language);

        // Step 2 on the as-typed core, then the filter (step 3), the veto (step 4) and a word of another enabled language
        // (ADR-0036) on it, then those rules on the true core's keys rendered as typed, as the policy judges a candidate;
        // eligibility (step 5) last.
        string asTypedCore = Rendering.Render(keys[own.Core], typedIn.Map)!;
        if (lengthRule && IsShort(asTypedCore))
        {
            return Correctability.ShortWord;
        }

        var filter = new TokenFilter(keys, typedIn.Map, installed.Select(layout => lexicons.LanguageInfoFor(layout.Language)).OfType<ILanguageInfo>());
        if (filter.Judge(truth.Map, targetFacts) is not null)
        {
            return Correctability.Filtered;
        }

        if (IsWordOf(source, sourceFacts, asTypedCore))
        {
            return Correctability.Veto;
        }

        if (IsWordOfAnotherLanguage(typedIn.Language, installed, lexicons, asTypedCore))
        {
            return Correctability.OtherLanguageWord;
        }

        string candidateAsTyped = Rendering.Render(keys[reading.Core], typedIn.Map)!;
        if (lengthRule && IsShort(candidateAsTyped))
        {
            return Correctability.ShortWord;
        }

        if (IsWordOf(source, sourceFacts, candidateAsTyped))
        {
            return Correctability.Veto;
        }

        if (IsWordOfAnotherLanguage(typedIn.Language, installed, lexicons, candidateAsTyped))
        {
            return Correctability.OtherLanguageWord;
        }

        return target.TryGetFrequency(Rendering.Render(keys[reading.Core], truth.Map)!, out targetClass)
            ? Correctability.Correctable
            : Correctability.NotEligible;
    }

    /// <summary>The length of a token's core in its true layout, in Unicode scalars.</summary>
    private static int TrueCoreLength(IReadOnlyList<Keystroke> keyList, LayoutInfo truth)
    {
        ReadOnlySpan<Keystroke> keys = [.. keyList];
        return Segmentation.Interpret(keys, truth.Map) is { } reading ? Rendering.Render(keys[reading.Core], truth.Map)!.EnumerateRunes().Count() : 0;
    }

    /// <summary>The length rule (ADR-0006): at most 2 characters, counted as Unicode scalars.</summary>
    private static bool IsShort(string core) => core.EnumerateRunes().Count() <= 2;

    /// <summary>The veto's test without user data: a word of the lexicon at the minimum veto frequency or more.</summary>
    private static bool IsWordOf(ILexicon lexicon, ILanguageInfo facts, string core) =>
        lexicon.TryGetFrequency(core, out byte frequencyClass) && frequencyClass >= facts.MinVetoFreq;

    /// <summary>
    /// The test of a word of another enabled language (ADR-0036) without user data: a word, by the veto's test, of the
    /// language of another installed layout whose pack the policy would use (lexicon, facts and character model).
    /// </summary>
    private static bool IsWordOfAnotherLanguage(string language, IReadOnlyList<LayoutInfo> installed, ILexiconProvider lexicons, string core)
    {
        foreach (string other in installed.Select(layout => layout.Language).Distinct(StringComparer.Ordinal))
        {
            if (other != language
                && lexicons.LexiconFor(other) is { } lexicon
                && lexicons.LanguageInfoFor(other) is { } facts
                && lexicons.CharModelFor(other) is not null
                && IsWordOf(lexicon, facts, core))
            {
                return true;
            }
        }

        return false;
    }

    private static InvalidOperationException NoPack(string language) => new($"The language {language} has no pack.");
}
