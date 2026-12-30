namespace LangSwitcher.Core;

/// <summary>
/// Why the decision policy left a token as it is (ARCHITECTURE §5.4): content-free, so that reasons can be counted for
/// diagnostics and EvalHarness (ADR-0011, ADR-0023). Declared in the order of the steps. Some are reasons to drop a
/// candidate: when the token filter passed candidates and every one of them was dropped, the decision's reason is the
/// latest of theirs (ticket 023).
/// </summary>
internal enum NoActionReason
{
    /// <summary>
    /// The engine was neither <c>Active</c> nor <c>Degraded</c> (ARCHITECTURE §4.2, ticket 031): paused by the user, an
    /// excluded application, an elevated window or a password field. Only a boundary held before the gate learnt of the
    /// state gets here; the decision policy says so too for a profile that disables the application.
    /// </summary>
    NotActive,

    /// <summary>
    /// The focus has no positive evidence of no password field (<c>PasswordStatus.Unknown</c>) and its app profile does not
    /// allow automatic correction there (<c>passwordUnknown: block</c>, the default; ADR-0024, ticket 031).
    /// </summary>
    PasswordUnknown,

    /// <summary>The current layout is not among the installed layouts: what was typed is unknown.</summary>
    UnknownLayout,

    /// <summary>The token is incomplete (CONTEXT): the buffer did not see it whole (ticket 021).</summary>
    Incomplete,

    /// <summary>
    /// The user converted the token manually (ticket 028; decision of 2026-12-04): the text on screen is the user's choice.
    /// </summary>
    ManuallyConverted,

    /// <summary>
    /// The user undid a correction of the token (ADR-0050, ticket 105), and the setting that would correct it again is off:
    /// the as-typed text is the user's choice.
    /// </summary>
    Undone,

    /// <summary>A key of the token is a dead key in the current layout (ADR-0003, ticket 021).</summary>
    DeadKey,

    /// <summary>
    /// The current layout's language has no pack (lexicon, facts and character model): the as-typed text can be neither
    /// ruled out as a word of it (RISKS R21) nor scored (ticket 024).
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
    /// A shared word (step 4, ADR-0038, ticket 059): the as-typed core, or a candidate's core keys rendered in the current
    /// layout, are a word of the current language, as the veto finds it, and a word of another enabled language with a pack,
    /// as ADR-0036 finds it. The text on screen is a word, as with the veto, but of either language: nothing is recorded in
    /// the context history.
    /// </summary>
    SharedWord,

    /// <summary>
    /// A word of another enabled language (step 4, ADR-0036, ticket 055): the as-typed core, or a candidate's core keys
    /// rendered in the current layout, are no word of the current language but a word of another enabled language with a
    /// pack, in its lexicon at its pack's minimum veto frequency or more, or in its user lexicon. The text on screen is a
    /// word; unlike the veto, it is no sign of the current language; a telling word labels the context history with its own (ADR-0079).
    /// </summary>
    OtherLanguageWord,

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
    /// The app profile requires verification and the focus does not let the text before the caret be read (step 7,
    /// ADR-0024, ticket 024): there were eligible candidates, but no threshold set may decide on them.
    /// </summary>
    VerificationRequired,

    /// <summary>
    /// The best text candidate's Evidence, its score less the as-typed text's, is below the threshold set's <c>T_act</c>
    /// (steps 6 and 7, ADR-0005, ticket 024), or that of the text the same-script tie-break tells (step 8, ticket 025): the
    /// as-typed text may be what was meant.
    /// </summary>
    InsufficientEvidence,

    /// <summary>
    /// The best text candidate's Margin, its score less the second text candidate's, is below the threshold set's
    /// <c>T_margin</c> (step 7, ADR-0026, ticket 024), and the same-script tie-break (step 8, ticket 025) tells neither of
    /// the two, or the one it tells scores less than <c>T_margin</c> over a third text: which text is meant cannot be told.
    /// </summary>
    Ambiguous,

    /// <summary>
    /// Verification (ARCHITECTURE §5.5 step 2, ADR-0008, ticket 026): the text before the caret does not end with the
    /// as-typed text, e.g. the application corrected it itself. Nothing is replaced.
    /// </summary>
    VerifyMismatch,

    /// <summary>
    /// Verification could not tell (no text access, or no answer within 30 ms) where the verified threshold set decided
    /// (ARCHITECTURE §5.5 step 2, ticket 026): only the stricter unverified set may decide without it.
    /// </summary>
    VerifyUnavailable,

    /// <summary>
    /// The gate watchdog force-opened the closing before the plan was injected (ADR-0021, ticket 026): the closing key and
    /// the keys after it reached the target unchanged, so nothing is replaced.
    /// </summary>
    GateTimeout,

    /// <summary>
    /// A fault while the engine handled an engine input (ADR-0016, ticket 026): the gate was opened with what it held, and
    /// the engine goes on with the next input.
    /// </summary>
    InternalError,
}
