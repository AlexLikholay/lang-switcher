namespace LangSwitcher.Core;

/// <summary>
/// Why the decision policy left a token as it is (ARCHITECTURE §5.4): content-free, so that reasons can be counted for
/// diagnostics and EvalHarness (ADR-0011, ADR-0023). Declared in the order of the steps. Some are reasons to drop a
/// candidate: when the token filter passed candidates and every one of them was dropped, the decision's reason is the
/// latest of theirs (ticket 023).
/// </summary>
internal enum NoActionReason
{
    /// <summary>The current layout is not among the installed layouts: what was typed is unknown.</summary>
    UnknownLayout,

    /// <summary>The token is incomplete (CONTEXT): the buffer did not see it whole (ticket 021).</summary>
    Incomplete,

    /// <summary>A key of the token is a dead key in the current layout (ADR-0003, ticket 021).</summary>
    DeadKey,

    /// <summary>
    /// The current layout's language has no pack: the as-typed text cannot be ruled out as a word of it (RISKS R21).
    /// </summary>
    NoPack,

    /// <summary>A key of the token types nothing in the current layout: what is on screen is unknown.</summary>
    NotRendered,

    /// <summary>
    /// A short word (step 2, ADR-0006): the as-typed core, or a candidate's core keys rendered in the current layout, have
    /// at most 2 characters.
    /// </summary>
    ShortWord,

    /// <summary>The token filter blocked every candidate (step 3, ADR-0022, ticket 022).</summary>
    Filtered,

    /// <summary>
    /// The veto (step 4, ADR-0005): the as-typed core, or a candidate's core keys rendered in the current layout, are a word
    /// of the current language, in its lexicon at the minimum veto frequency or more, or in its user lexicon.
    /// </summary>
    Veto,

    /// <summary>
    /// No candidate (step 5): no other installed layout of a language enabled in the settings, with a pack, types every key
    /// and other text than the as-typed text.
    /// </summary>
    NoCandidate,

    /// <summary>An exception forbids a candidate's conversion direction for its core keys (step 5, ADR-0025).</summary>
    Exception,

    /// <summary>
    /// A candidate is not eligible (step 5): the rendering of its core is in neither the lexicon nor the user lexicon of its
    /// language (v1: no OOV targets, ADR-0005).
    /// </summary>
    NotEligible,

    /// <summary>
    /// The eligible candidates have different texts (ADR-0026): until scoring and the same-script tie-break (tickets 024,
    /// 025), which one is meant cannot be told.
    /// </summary>
    Ambiguous,
}
