using System.Text.Json.Serialization;

namespace LangSwitcher.Core;

/// <summary>
/// The JSON document of <see cref="Thresholds"/> (format 8, data/thresholds/README.md). Every member is nullable,
/// so that a missing or null one is reported by its path.
/// </summary>
internal sealed class ThresholdsDocument
{
    public int? Format { get; init; }

    public ScoringWeightsDocument? Weights { get; init; }

    public ProfileModeDocument? Normal { get; init; }

    public ProfileModeDocument? Strict { get; init; }

    public ThresholdSetDocument? Pair { get; init; }

    public ShortSetsDocument? Short { get; init; }

    public TypoSetsDocument? Typo { get; init; }

    public CombinedSetsDocument? Combined { get; init; }

    public SpaceSetsDocument? Space { get; init; }

    public ProvenanceDocument? Provenance { get; init; }
}

/// <summary>The <c>space</c> sets of a thresholds document (ADR-0076): <c>auto</c> alone.</summary>
internal sealed class SpaceSetsDocument
{
    public ThresholdSetDocument? Auto { get; init; }
}

/// <summary>The <c>combined</c> sets of a thresholds document (ticket 083), with <c>next</c> (ADR-0072).</summary>
internal sealed class CombinedSetsDocument
{
    public ThresholdSetDocument? Hint { get; init; }

    public ThresholdSetDocument? Next { get; init; }

    public TypoAutoSetsDocument? Auto { get; init; }
}

/// <summary>The <c>typo</c> sets of a thresholds document (ticket 082).</summary>
internal sealed class TypoSetsDocument
{
    public ThresholdSetDocument? Hint { get; init; }

    public TypoAutoSetsDocument? Auto { get; init; }
}

/// <summary>The <c>typo.auto</c> sets of a thresholds document (ticket 082), and the <c>combined.auto</c> sets alike (ticket 083).</summary>
internal sealed class TypoAutoSetsDocument
{
    public ThresholdSetDocument? Verified { get; init; }

    public ThresholdSetDocument? Unverified { get; init; }
}

/// <summary>The <c>provenance</c> of calibrated thresholds (ticket 052).</summary>
internal sealed class ProvenanceDocument
{
    public string? Harness { get; init; }

    public string? Split { get; init; }

    public Dictionary<string, string?>? Packs { get; init; }

    public Dictionary<string, string?>? Corpora { get; init; }

    public string? Typo { get; init; }
}

/// <summary>The <c>weights</c> of a thresholds document.</summary>
internal sealed class ScoringWeightsDocument
{
    public double? LexiconFrequency { get; init; }

    public double? CharModel { get; init; }

    public double? ContextPrior { get; init; }

    public double? UserLexicon { get; init; }

    public double? Edit { get; init; }

    public double? Length { get; init; }

    public double? Capital { get; init; }

    public double? Together { get; init; }
}

/// <summary>The threshold sets of a profile mode, <c>normal</c> or <c>strict</c>, in a thresholds document.</summary>
internal sealed class ProfileModeDocument
{
    public ThresholdSetDocument? Verified { get; init; }

    public ThresholdSetDocument? Unverified { get; init; }
}

/// <summary>The listed short words' sets of a thresholds document (ADR-0049): <c>verified</c> alone.</summary>
internal sealed class ShortSetsDocument
{
    public ThresholdSetDocument? Verified { get; init; }
}

/// <summary>A threshold set of a thresholds document.</summary>
internal sealed class ThresholdSetDocument
{
    public double? Act { get; init; }

    public double? Margin { get; init; }
}

/// <summary>Source-generated serialization of <see cref="ThresholdsDocument"/> (Core is trimmable and AOT-compatible, ADR-0020).</summary>
[JsonSerializable(typeof(ThresholdsDocument))]
internal sealed partial class ThresholdsJsonContext : JsonSerializerContext;
