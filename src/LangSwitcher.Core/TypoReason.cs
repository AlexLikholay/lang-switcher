namespace LangSwitcher.Core;

/// <summary>
/// Why the typo stage found no typo candidate for a token §5.4 left alone (ARCHITECTURE §5.7 steps 1–2, ticket 081), or why
/// its best one is neither a hint nor a correction (steps 3–4, ticket 082): content-free, counted for diagnostics and
/// EvalHarness. Declared in the order the stage applies its rules; a token gets the reason of the first rule that rules it out. The stage runs only where §5.4's preconditions held (the token is
/// complete, without a dead key, of a layout with a pack, rendered, in an active engine and a focus with no password field).
/// </summary>
public enum TypoReason
{
    /// <summary>The focus has no positive evidence of no password field (a status other than <c>NotPassword</c>), whatever the profile allows.</summary>
    NotNotPassword = 0,

    /// <summary>The as-typed core has fewer than 5 letters (Unicode scalars).</summary>
    TooShort,

    /// <summary>The token filter blocks the current layout (ADR-0022).</summary>
    Filtered,

    /// <summary>The as-typed core is a word of an enabled language or of the current one: its lexicon at any frequency, or its user lexicon.</summary>
    WordOfEnabledLanguage,

    /// <summary>
    /// Inserting one apostrophe between two characters of the layout's core rendering gives a word of its language, lexicon
    /// at any frequency or user lexicon: a word whose apostrophe was left out (<c>thats</c>), never a typo (ADR-0042).
    /// </summary>
    LeftOutApostrophe,

    /// <summary>A candidate layout types an eligible word without edits: an exact conversion is never replaced by a typo candidate.</summary>
    ExactCandidate,

    /// <summary>The core is in Title case and does not follow a known sentence start: probably a name.</summary>
    TitleCaseNotAtSentenceStart,

    /// <summary>A typo exception names the as-typed word in the current language.</summary>
    TypoException,

    /// <summary>No word of the lexicon or the user lexicon is one edit away under the rules of the edits.</summary>
    NoTypoCandidate,

    /// <summary>The best typo candidate's Evidence over the as-typed text is below <c>typo.hint</c>'s (ticket 082).</summary>
    InsufficientEvidence,

    /// <summary>The best typo candidate's Margin over the second text is below <c>typo.hint</c>'s: two plausible fixes (ticket 082).</summary>
    Ambiguous,
}
