namespace LangSwitcher.Core;

/// <summary>
/// The threshold sets a decision picks from (ARCHITECTURE §5.4 steps 7 and 10, ADR-0023; <see cref="AppProfile.ThresholdSetFor"/>):
/// the app profile's mode on the verified or the unverified path; and the auto sets of typo correction on either path
/// (§5.7 step 4, ticket 082). The pair set of the retroactive pair (step 9) and the hint set of typo correction convert
/// nothing on a path of their own, so they are not here.
/// </summary>
internal enum ThresholdSetId
{
    /// <summary><c>normal.verified</c>: the normal mode where the text before the caret can be read.</summary>
    NormalVerified,

    /// <summary><c>normal.unverified</c>: the normal mode where it cannot, or for an as-typed core in ALL CAPS.</summary>
    NormalUnverified,

    /// <summary><c>strict.verified</c>: the strict mode where the text before the caret can be read.</summary>
    StrictVerified,

    /// <summary><c>strict.unverified</c>: the strict mode where it cannot, or for an as-typed core in ALL CAPS.</summary>
    StrictUnverified,

    /// <summary><c>typo.auto.verified</c>: a typo correction where the text before the caret can be read (ticket 082).</summary>
    TypoAutoVerified,

    /// <summary><c>typo.auto.unverified</c>: a typo correction where it cannot, or for an as-typed core in ALL CAPS (ticket 082).</summary>
    TypoAutoUnverified,

    /// <summary><c>combined.auto.verified</c>: a combined correction where the text before the caret can be read (ticket 083).</summary>
    CombinedAutoVerified,

    /// <summary><c>combined.auto.unverified</c>: a combined correction where it cannot, or for an as-typed core in ALL CAPS (ticket 083).</summary>
    CombinedAutoUnverified,

    /// <summary><c>short.verified</c>: a listed short word converted on its own, where the text can be read (ADR-0049).</summary>
    ShortVerified,

    /// <summary><c>normal.verified</c>, for a sentence-start word converted on its own, where the text can be read (ADR-0056), and a listed short word that wins over a word of the current language there (ADR-0063).</summary>
    ShortAtSentenceStart,

    /// <summary>
    /// The act of <c>short.verified</c> with the margin of <c>normal.verified</c>: a blocked word that gives way to a text of another
    /// script, where the text can be read (ADR-0066; <see cref="Thresholds.BlockedOf"/>), and a short rest after a leading letter key typed with Shift (ADR-0067).
    /// </summary>
    BlockedWord,

    /// <summary><c>normal.verified</c>, for a token whose leading letter key is the first letter of the word in a layout of another script, where the text can be read (ADR-0067).</summary>
    LeadingLetterKey,

    /// <summary><c>normal.verified</c>, for a word of the current language that gives way to its twin in a message of the twin's language, where the text can be read (ADR-0070).</summary>
    TwinWord,

    /// <summary><c>space.auto</c>: a Space typed one key early or late moved to its place, where the text can be read (ADR-0076).</summary>
    SpaceAuto,
}
