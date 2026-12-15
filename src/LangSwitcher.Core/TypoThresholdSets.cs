namespace LangSwitcher.Core;

/// <summary>
/// The threshold sets of typo correction (ARCHITECTURE §5.7 step 4, ADR-0035, ticket 082): what the best typo candidate must
/// reach to be shown as a typo hint, and to be applied as a correction on the verified or the unverified path (ALL CAPS
/// takes the unverified one). Each auto set is at least the hint set, the unverified one at least the verified one.
/// </summary>
/// <param name="Hint"><c>typo.hint</c>: a typo hint.</param>
/// <param name="AutoVerified"><c>typo.auto.verified</c>: a correction where the text before the caret can be read.</param>
/// <param name="AutoUnverified"><c>typo.auto.unverified</c>: a correction where it cannot, or for an as-typed core in ALL CAPS.</param>
internal readonly record struct TypoThresholdSets(ThresholdSet Hint, ThresholdSet AutoVerified, ThresholdSet AutoUnverified);
