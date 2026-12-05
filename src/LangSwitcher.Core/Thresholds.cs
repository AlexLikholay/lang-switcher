using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LangSwitcher.Core;

/// <summary>
/// The scoring weights and threshold sets of the decision policy (ARCHITECTURE §5.4 steps 6 and 7, ADR-0023, ticket 024),
/// as a thresholds document holds them: data/thresholds/thresholds.json, whose format data/thresholds/README.md
/// describes. Valid by construction: every weight and threshold is a positive finite number, each threshold of an
/// unverified set is at least that of its mode's verified set, and each threshold of a strict set at least that of the
/// normal set of its path. Immutable, so safe to share between threads.
/// </summary>
public sealed class Thresholds
{
    /// <summary>
    /// The version of the format of calibrated thresholds (ticket 052): format 1 with their provenance. <see cref="Parse"/>
    /// reads it and format 1.
    /// </summary>
    public const int FormatVersion = 2;

    /// <summary>The format of thresholds without a provenance, the conservative values before calibration (ticket 024).</summary>
    private const int UncalibratedFormatVersion = 1;

    private static readonly ThresholdsJsonContext _json = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // A misspelt member would leave its value missing or go unread; a repeated one would win unseen.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    });

    /// <summary>Thresholds built in memory, by tests and tools: they keep the rules of the file.</summary>
    /// <param name="weights">The weights of the score's terms.</param>
    /// <param name="normalVerified"><c>normal.verified</c>.</param>
    /// <param name="normalUnverified"><c>normal.unverified</c>.</param>
    /// <param name="strictVerified"><c>strict.verified</c>.</param>
    /// <param name="strictUnverified"><c>strict.unverified</c>.</param>
    /// <param name="pair"><c>pair</c>: the set of the retroactive pair (ARCHITECTURE §5.4 step 9).</param>
    /// <param name="provenance">Where calibrated values come from (format 2, ticket 052); none for values not calibrated.</param>
    /// <exception cref="ArgumentException">A weight or threshold breaks a rule; the message names it by its path in the file.</exception>
    internal Thresholds(
        ScoringWeights weights,
        ThresholdSet normalVerified,
        ThresholdSet normalUnverified,
        ThresholdSet strictVerified,
        ThresholdSet strictUnverified,
        ThresholdSet pair,
        ThresholdsProvenance? provenance = null)
    {
        if ((RuleBrokenBy(weights, normalVerified, normalUnverified, strictVerified, strictUnverified, pair) ?? RuleBrokenBy(provenance)) is { } error)
        {
            throw new ArgumentException(error);
        }

        Weights = weights;
        NormalVerified = normalVerified;
        NormalUnverified = normalUnverified;
        StrictVerified = strictVerified;
        StrictUnverified = strictUnverified;
        Pair = pair;
        Provenance = provenance;
    }

    /// <summary>The weights of the score's terms.</summary>
    internal ScoringWeights Weights { get; }

    /// <summary><c>normal.verified</c>: the normal mode where the text before the caret can be read.</summary>
    internal ThresholdSet NormalVerified { get; }

    /// <summary><c>normal.unverified</c>: the normal mode where it cannot, or for an as-typed core in ALL CAPS.</summary>
    internal ThresholdSet NormalUnverified { get; }

    /// <summary><c>strict.verified</c>: the strict mode where the text before the caret can be read.</summary>
    internal ThresholdSet StrictVerified { get; }

    /// <summary><c>strict.unverified</c>: the strict mode where it cannot, or for an as-typed core in ALL CAPS.</summary>
    internal ThresholdSet StrictUnverified { get; }

    /// <summary><c>pair</c>: the set of the retroactive pair (ARCHITECTURE §5.4 step 9), which no ticket uses yet.</summary>
    internal ThresholdSet Pair { get; }

    /// <summary>Where calibrated values come from (format 2, ticket 052); <see langword="null"/> for a format 1 document.</summary>
    internal ThresholdsProvenance? Provenance { get; }

    /// <summary>
    /// The thresholds as a document of the format data/thresholds/README.md describes: format 2 with their provenance, else
    /// format 1. Deterministic: members in the order of the format, the provenance's maps in ordinal order, two-space
    /// indents, LF line ends and a final line end; numbers in their shortest form that reads back the same.
    /// </summary>
    /// <returns>The document.</returns>
    internal string ToJson()
    {
        var json = new StringBuilder();
        json.Append("{\n");
        json.Append(Invariant($"  \"format\": {(Provenance is null ? UncalibratedFormatVersion : FormatVersion)},\n"));
        json.Append("  \"weights\": {\n");
        json.Append(Invariant($"    \"lexiconFrequency\": {Number(Weights.LexiconFrequency)},\n"));
        json.Append(Invariant($"    \"charModel\": {Number(Weights.CharModel)},\n"));
        json.Append(Invariant($"    \"contextPrior\": {Number(Weights.ContextPrior)},\n"));
        json.Append(Invariant($"    \"userLexicon\": {Number(Weights.UserLexicon)}\n"));
        json.Append("  },\n");
        foreach ((string mode, ThresholdSet verified, ThresholdSet unverified) in (ReadOnlySpan<(string, ThresholdSet, ThresholdSet)>)
            [("normal", NormalVerified, NormalUnverified), ("strict", StrictVerified, StrictUnverified)])
        {
            json.Append(Invariant($"  \"{mode}\": {{\n"));
            json.Append(Invariant($"    \"verified\": {SetJson(verified)},\n"));
            json.Append(Invariant($"    \"unverified\": {SetJson(unverified)}\n"));
            json.Append("  },\n");
        }

        json.Append(Invariant($"  \"pair\": {SetJson(Pair)}"));
        if (Provenance is { } provenance)
        {
            json.Append(",\n  \"provenance\": {\n");
            json.Append(Invariant($"    \"harness\": {Text(provenance.Harness)},\n"));
            json.Append(Invariant($"    \"split\": {Text(provenance.Split)},\n"));
            AppendHashes(json, "packs", provenance.Packs);
            json.Append(",\n");
            AppendHashes(json, "corpora", provenance.Corpora);
            json.Append("\n  }");
        }

        return json.Append("\n}\n").ToString();

        static string SetJson(ThresholdSet set) => Invariant($"{{ \"act\": {Number(set.Act)}, \"margin\": {Number(set.Margin)} }}");

        static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        static string Text(string value) => "\"" + JsonEncodedText.Encode(value).ToString() + "\"";

        static void AppendHashes(StringBuilder json, string name, IReadOnlyDictionary<string, string> hashes)
        {
            json.Append(Invariant($"    \"{name}\": {{\n"));
            json.AppendJoin(",\n", hashes.OrderBy(hash => hash.Key, StringComparer.Ordinal).Select(hash => $"      {Text(hash.Key)}: {Text(hash.Value)}"));
            json.Append("\n    }");
        }
    }

    /// <summary>A threshold set a decision picks (<see cref="AppProfile.ThresholdSetFor"/>).</summary>
    /// <param name="id">The set.</param>
    internal ThresholdSet this[ThresholdSetId id] => id switch
    {
        ThresholdSetId.NormalVerified => NormalVerified,
        ThresholdSetId.NormalUnverified => NormalUnverified,
        ThresholdSetId.StrictVerified => StrictVerified,
        ThresholdSetId.StrictUnverified => StrictUnverified,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "An unknown threshold set."),
    };

    /// <summary>Reads a thresholds document (data/thresholds/README.md).</summary>
    /// <param name="json">The document.</param>
    /// <returns>The thresholds.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="InvalidDataException">
    /// The document is not a thresholds document of this format version, or a weight or threshold in it is missing or
    /// breaks a rule; the message names the member at fault.
    /// </exception>
    public static Thresholds Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        ThresholdsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, _json.ThresholdsDocument);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("Not a thresholds document: " + e.Message, e);
        }

        if (document is null)
        {
            throw new InvalidDataException("Not a thresholds document: the document is null.");
        }

        int format = Required(document.Format, "format");
        if (format is not (UncalibratedFormatVersion or FormatVersion))
        {
            throw new InvalidDataException(Invariant(
                $"Thresholds format {format} is not supported; this reader reads formats {UncalibratedFormatVersion} and {FormatVersion}."));
        }

        if (format == UncalibratedFormatVersion && document.Provenance is not null)
        {
            throw new InvalidDataException("Not a thresholds document: provenance is not part of format 1; calibrated thresholds are format 2.");
        }

        // In the order of the document, so that the first member missing is the one reported.
        ScoringWeightsDocument weights = Required(document.Weights, "weights");
        var scoringWeights = new ScoringWeights(
            Required(weights.LexiconFrequency, "weights.lexiconFrequency"),
            Required(weights.CharModel, "weights.charModel"),
            Required(weights.ContextPrior, "weights.contextPrior"),
            Required(weights.UserLexicon, "weights.userLexicon"));
        ProfileModeDocument normal = Required(document.Normal, "normal");
        ThresholdSet normalVerified = SetOf(normal.Verified, "normal.verified");
        ThresholdSet normalUnverified = SetOf(normal.Unverified, "normal.unverified");
        ProfileModeDocument strict = Required(document.Strict, "strict");
        ThresholdSet strictVerified = SetOf(strict.Verified, "strict.verified");
        ThresholdSet strictUnverified = SetOf(strict.Unverified, "strict.unverified");
        ThresholdSet pair = SetOf(document.Pair, "pair");
        ThresholdsProvenance? provenance = format == FormatVersion ? ProvenanceOf(Required(document.Provenance, "provenance")) : null;
        try
        {
            return new Thresholds(scoringWeights, normalVerified, normalUnverified, strictVerified, strictUnverified, pair, provenance);
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException("Not valid thresholds: " + e.Message, e);
        }
    }

    /// <summary>
    /// The first rule the weights and sets break, as a message that names the member at fault by its path in the file;
    /// <see langword="null"/> when they keep every rule. Each number first, in the order of the file; then the order of
    /// the sets, act before margin: an unverified set at least its verified set, a strict set at least its normal set.
    /// </summary>
    private static string? RuleBrokenBy(
        ScoringWeights weights,
        ThresholdSet normalVerified,
        ThresholdSet normalUnverified,
        ThresholdSet strictVerified,
        ThresholdSet strictUnverified,
        ThresholdSet pair)
    {
        // A threshold of 0 would convert a text that scores no higher than the as-typed text, or than another text.
        (string Path, double Value)[] numbers =
        [
            ("weights.lexiconFrequency", weights.LexiconFrequency),
            ("weights.charModel", weights.CharModel),
            ("weights.contextPrior", weights.ContextPrior),
            ("weights.userLexicon", weights.UserLexicon),
            .. Numbers("normal.verified", normalVerified),
            .. Numbers("normal.unverified", normalUnverified),
            .. Numbers("strict.verified", strictVerified),
            .. Numbers("strict.unverified", strictUnverified),
            .. Numbers("pair", pair),
        ];
        foreach ((string path, double value) in numbers)
        {
            if (!(double.IsFinite(value) && value > 0))
            {
                return Invariant($"{path} is {value}; it must be a positive finite number.");
            }
        }

        (string Path, ThresholdSet Set, string FloorPath, ThresholdSet Floor)[] orders =
        [
            ("normal.unverified", normalUnverified, "normal.verified", normalVerified),
            ("strict.unverified", strictUnverified, "strict.verified", strictVerified),
            ("strict.verified", strictVerified, "normal.verified", normalVerified),
            ("strict.unverified", strictUnverified, "normal.unverified", normalUnverified),
        ];
        foreach ((string path, ThresholdSet set, string floorPath, ThresholdSet floor) in orders)
        {
            if (set.Act < floor.Act)
            {
                return Invariant($"{path}.act ({set.Act}) is below {floorPath}.act ({floor.Act}).");
            }

            if (set.Margin < floor.Margin)
            {
                return Invariant($"{path}.margin ({set.Margin}) is below {floorPath}.margin ({floor.Margin}).");
            }
        }

        return null;
    }

    /// <summary>
    /// The first rule a provenance breaks (ticket 052), as a message that names the member at fault; <see langword="null"/>
    /// when it keeps every rule or there is none: names that are not blank, maps that are not empty, keys that are not
    /// blank and hashes that are SHA-256s in lowercase hex.
    /// </summary>
    private static string? RuleBrokenBy(ThresholdsProvenance? provenance)
    {
        if (provenance is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(provenance.Harness))
        {
            return "provenance.harness is blank.";
        }

        if (string.IsNullOrWhiteSpace(provenance.Split))
        {
            return "provenance.split is blank.";
        }

        foreach ((string path, IReadOnlyDictionary<string, string> hashes) in (ReadOnlySpan<(string, IReadOnlyDictionary<string, string>)>)
            [("provenance.packs", provenance.Packs), ("provenance.corpora", provenance.Corpora)])
        {
            if (hashes.Count == 0)
            {
                return $"{path} is empty.";
            }

            foreach ((string name, string hash) in hashes)
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    return $"{path} has a blank name.";
                }

                if (hash is not { Length: 64 } || !hash.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f'))
                {
                    return $"{path}.{name} is no SHA-256 in lowercase hex.";
                }
            }
        }

        return null;
    }

    private static ThresholdsProvenance ProvenanceOf(ProvenanceDocument provenance) =>
        new(
            Required(provenance.Harness, "provenance.harness"),
            Required(provenance.Split, "provenance.split"),
            HashesOf(Required(provenance.Packs, "provenance.packs"), "provenance.packs"),
            HashesOf(Required(provenance.Corpora, "provenance.corpora"), "provenance.corpora"));

    private static Dictionary<string, string> HashesOf(Dictionary<string, string?> hashes, string path) =>
        hashes.ToDictionary(hash => hash.Key, hash => Required(hash.Value, $"{path}.{hash.Key}"), StringComparer.Ordinal);

    private static (string Path, double Value)[] Numbers(string path, ThresholdSet set) =>
        [($"{path}.act", set.Act), ($"{path}.margin", set.Margin)];

    private static ThresholdSet SetOf(ThresholdSetDocument? set, string path)
    {
        ThresholdSetDocument present = Required(set, path);
        return new ThresholdSet(Required(present.Act, $"{path}.act"), Required(present.Margin, $"{path}.margin"));
    }

    private static T Required<T>(T? value, string path)
        where T : struct =>
        value ?? throw Missing(path);

    private static T Required<T>(T? value, string path)
        where T : class =>
        value ?? throw Missing(path);

    private static InvalidDataException Missing(string path) => new($"Not a thresholds document: {path} is missing.");

    /// <summary>Numbers as the messages write them, whatever the culture.</summary>
    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
