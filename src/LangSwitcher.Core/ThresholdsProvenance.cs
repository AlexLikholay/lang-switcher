namespace LangSwitcher.Core;

/// <summary>
/// Where calibrated thresholds come from (data/thresholds/thresholds.json, ticket 052): the calibrator's
/// version, the split it calibrated on, and the SHA-256 of each pack and each corpus it read; and, since format 3 (ticket
/// 082), where the typo sets and the edit weight come from, which the calibrator does not calibrate before ticket 084.
/// Content-free.
/// </summary>
/// <param name="Harness">The calibrator's version.</param>
/// <param name="Split">The corpus split calibrated on.</param>
/// <param name="Packs">The SHA-256 of each pack file (lowercase hex), by language.</param>
/// <param name="Corpora">The SHA-256 of each corpus read (lowercase hex), by name.</param>
/// <param name="Typo">Where the typo sets and the edit weight come from: provisional values, or their calibration.</param>
internal sealed record ThresholdsProvenance(
    string Harness, string Split, IReadOnlyDictionary<string, string> Packs, IReadOnlyDictionary<string, string> Corpora, string Typo);
