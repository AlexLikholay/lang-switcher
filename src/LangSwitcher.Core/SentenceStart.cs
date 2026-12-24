namespace LangSwitcher.Core;

/// <summary>Whether a token is at a sentence start (CONTEXT; ADR-0056), as far as the token buffer can tell.</summary>
internal enum SentenceStart
{
    /// <summary>It is not: another token is before it, which ends no sentence.</summary>
    No,

    /// <summary>It is: the token before it was ended by Enter, or its text on screen ends in <c>.</c>, <c>!</c>, <c>?</c> or <c>…</c>.</summary>
    Yes,

    /// <summary>The buffer has no token before it: it is only where nothing is before it in its line (ADR-0064), which reading the text tells.</summary>
    WhereNothingIsBefore,
}
