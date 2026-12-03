namespace LangSwitcher.Core;

/// <summary>
/// The threshold sets a decision picks from (ARCHITECTURE §5.4 steps 7 and 10, ADR-0023; <see cref="AppProfile.ThresholdSetFor"/>):
/// the app profile's mode on the verified or the unverified path. The pair set of the retroactive pair (step 9) is not
/// picked this way, so it is not here.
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
}
