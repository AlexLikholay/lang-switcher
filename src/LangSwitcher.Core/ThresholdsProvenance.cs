namespace LangSwitcher.Core;

/// <summary>
/// Where calibrated thresholds come from (format 2 of data/thresholds/thresholds.json, ticket 052): the calibrator's
/// version, the split it calibrated on, and the SHA-256 of each pack and each corpus it read. Content-free.
/// </summary>
/// <param name="Harness">The calibrator's version.</param>
/// <param name="Split">The corpus split calibrated on.</param>
/// <param name="Packs">The SHA-256 of each pack file (lowercase hex), by language.</param>
/// <param name="Corpora">The SHA-256 of each corpus read (lowercase hex), by name.</param>
internal sealed record ThresholdsProvenance(
    string Harness, string Split, IReadOnlyDictionary<string, string> Packs, IReadOnlyDictionary<string, string> Corpora);
