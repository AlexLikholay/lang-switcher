namespace LangSwitcher.Core;

/// <summary>
/// The left-out apostrophe rule of the typo stage (ADR-0042, ticket 089): a layout's core rendering that becomes a word of
/// its language when one apostrophe is inserted between two of its characters (<c>thats</c> → <c>that's</c>, uk
/// <c>память</c> → <c>пам'ять</c>) gets no typo candidate. Only where the pack's in-word characters include an apostrophe
/// form; the hyphen is never inserted. The apostrophe is inserted as <see cref="LexiconForms.Apostrophe"/>, which the
/// lookup forms unify every apostrophe form into.
/// </summary>
internal static class LeftOutApostrophe
{
    /// <summary>Whether a form is a word of the language: its lexicon at any frequency, or its user lexicon.</summary>
    internal delegate bool IsWord(ReadOnlySpan<char> form);

    /// <summary>Cores up to this length are edited on the stack.</summary>
    private const int StackLength = 128;

    /// <summary>Whether a core is a word of its language with an apostrophe left out.</summary>
    /// <param name="core">The layout's core rendering.</param>
    /// <param name="facts">Its language's pack facts.</param>
    /// <param name="isWord">Whether a form is a word of the language: its lexicon at any frequency, or its user lexicon.</param>
    internal static bool In(string core, ILanguageInfo facts, IsWord isWord)
    {
        if (!HasApostrophe(facts) || core.Length < 2 || core.Length > StackLength)
        {
            return false;
        }

        Span<char> form = stackalloc char[core.Length + 1];
        for (int position = 1; position < core.Length; position++)
        {
            if (char.IsLowSurrogate(core[position]))
            {
                continue;
            }

            core.AsSpan(0, position).CopyTo(form);
            form[position] = LexiconForms.Apostrophe;
            core.AsSpan(position).CopyTo(form[(position + 1)..]);
            if (isWord(form))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasApostrophe(ILanguageInfo facts)
    {
        foreach (char character in facts.InWordChars)
        {
            if (LexiconForms.Canonical(character) == LexiconForms.Apostrophe)
            {
                return true;
            }
        }

        return false;
    }
}
