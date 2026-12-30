using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LangSwitcher.Core;

/// <summary>
/// The scoring weights and threshold sets of the decision policy (ARCHITECTURE §5.4 steps 6 and 7, ADR-0023, ticket 024),
/// as a thresholds document holds them: data/thresholds/thresholds.json, whose format data/thresholds/README.md
/// describes. Valid by construction: every weight and threshold is a positive finite number, but for the weights of a mistyped word's length and
/// capital and keys pressed together, which may be 0 (ADR-0074, ADR-0075), each threshold of an
/// unverified set is at least that of its mode's verified set, and each threshold of a strict set at least that of the
/// normal set of its path; of the typo sets (ticket 082), each auto set's at least the hint set's and the unverified one's
/// at least the verified one's; of the combined sets (ticket 083) the same, and each at least the typo set of its use. Immutable, so safe to share between threads.
/// </summary>
public sealed class Thresholds
{
    /// <summary>
    /// The version of the format (ticket 131, ADR-0076): format 7's members (ticket 129, ADR-0075: format 6's members (ticket 117, ADR-0074: format 5's members (ticket 116: format 4's with <c>combined.next</c>; ticket 039: format 3's, the edit
    /// weight, the typo and the combined sets, and a provenance where the values are calibrated, with <c>short.verified</c>) with
    /// <c>weights.length</c> and <c>weights.capital</c>) with <c>weights.together</c>) with <c>space.auto</c>.
    /// <see cref="Parse"/> reads it alone.
    /// </summary>
    public const int FormatVersion = 8;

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
    /// <param name="typo">The sets of typo correction (§5.7 step 4, ticket 082).</param>
    /// <param name="combined">The sets of combined correction (§5.7 step 4, ticket 083).</param>
    /// <param name="provenance">Where calibrated values come from (ticket 052); none for values not calibrated.</param>
    /// <param name="shortVerified"><c>short.verified</c> (ADR-0049); <paramref name="normalVerified"/> by default.</param>
    /// <param name="combinedNext"><c>combined.next</c> (ADR-0072); <c>combined.auto.verified</c> by default.</param>
    /// <param name="spaceAuto"><c>space.auto</c> (ADR-0076); by default one no score reaches, so that no Space is moved.</param>
    /// <exception cref="ArgumentException">A weight or threshold breaks a rule; the message names it by its path in the file.</exception>
    internal Thresholds(
        ScoringWeights weights,
        ThresholdSet normalVerified,
        ThresholdSet normalUnverified,
        ThresholdSet strictVerified,
        ThresholdSet strictUnverified,
        ThresholdSet pair,
        TypoThresholdSets typo,
        TypoThresholdSets combined,
        ThresholdsProvenance? provenance = null,
        ThresholdSet? shortVerified = null,
        ThresholdSet? combinedNext = null,
        ThresholdSet? spaceAuto = null)
    {
        ThresholdSet shortSet = shortVerified ?? normalVerified;
        ThresholdSet nextSet = combinedNext ?? combined.AutoVerified;
        ThresholdSet spaceSet = spaceAuto ?? new ThresholdSet(double.MaxValue, double.MaxValue);
        if ((RuleBrokenBy(weights, normalVerified, normalUnverified, strictVerified, strictUnverified, pair, typo, combined, shortSet, nextSet, spaceSet) ?? RuleBrokenBy(provenance)) is { } error)
        {
            throw new ArgumentException(error);
        }

        Weights = weights;
        NormalVerified = normalVerified;
        NormalUnverified = normalUnverified;
        StrictVerified = strictVerified;
        StrictUnverified = strictUnverified;
        Pair = pair;
        ShortVerified = shortSet;
        Typo = typo;
        Combined = combined;
        CombinedNext = nextSet;
        SpaceAuto = spaceSet;
        Provenance = provenance;
    }

    /// <summary>
    /// The thresholds of an app whose thresholds file is missing or invalid (ticket 090, decision of the user, 2026-12-17):
    /// every weight 1 and every threshold <see cref="double.MaxValue"/>, which no score reaches, so nothing is corrected
    /// and no typo hint is shown automatically, while manual conversion, which reads no threshold, still works. An engine
    /// given them is <see cref="EngineState.Degraded"/> (ARCHITECTURE §4.2).
    /// </summary>
    public static Thresholds Unavailable { get; } = CreateUnavailable();

    /// <summary>Whether these are <see cref="Unavailable"/>.</summary>
    public bool IsUnavailable { get; private init; }

    private static Thresholds CreateUnavailable()
    {
        var never = new ThresholdSet(double.MaxValue, double.MaxValue);
        var sets = new TypoThresholdSets(never, never, never);
        return new Thresholds(new ScoringWeights(1, 1, 1, 1, 1), never, never, never, never, never, sets, sets) { IsUnavailable = true };
    }

    /// <summary>These thresholds with another <c>short.verified</c> (ADR-0049), by tests and the calibration.</summary>
    /// <param name="shortVerified">The set.</param>
    /// <returns>The thresholds.</returns>
    /// <exception cref="ArgumentException">The set is below <c>normal.verified</c>.</exception>
    internal Thresholds WithShortVerified(ThresholdSet shortVerified) =>
        new(Weights, NormalVerified, NormalUnverified, StrictVerified, StrictUnverified, Pair, Typo, Combined, Provenance, shortVerified, CombinedNext, SpaceAuto);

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

    /// <summary><c>pair</c>: the set of the retroactive pair (ARCHITECTURE §5.4 step 9).</summary>
    internal ThresholdSet Pair { get; }

    /// <summary><c>short.verified</c>: a listed short word converted on its own (ADR-0049, ARCHITECTURE §5.4 step 2).</summary>
    internal ThresholdSet ShortVerified { get; }

    /// <summary>The sets of typo correction (ARCHITECTURE §5.7 step 4, ticket 082).</summary>
    internal TypoThresholdSets Typo { get; }

    /// <summary>The sets of combined correction (ARCHITECTURE §5.7 step 4, ticket 083).</summary>
    internal TypoThresholdSets Combined { get; }

    /// <summary>
    /// <c>combined.next</c> (ADR-0072): a mistyped word corrected with the word after it, which converted exactly. Between
    /// <c>combined.hint</c> and <c>combined.auto.verified</c>.
    /// </summary>
    internal ThresholdSet CombinedNext { get; }

    /// <summary><c>space.auto</c> (ADR-0076): a Space typed one key early or late, moved.</summary>
    internal ThresholdSet SpaceAuto { get; }

    /// <summary>Where calibrated values come from (ticket 052); <see langword="null"/> for values not calibrated.</summary>
    internal ThresholdsProvenance? Provenance { get; }

    /// <summary>
    /// The thresholds as a document of the format data/thresholds/README.md describes, with their provenance where they have
    /// one. Deterministic: members in the order of the format, the provenance's maps in ordinal order, two-space
    /// indents, LF line ends and a final line end; numbers in their shortest form that reads back the same.
    /// </summary>
    /// <returns>The document.</returns>
    internal string ToJson()
    {
        var json = new StringBuilder();
        json.Append("{\n");
        json.Append(Invariant($"  \"format\": {FormatVersion},\n"));
        json.Append("  \"weights\": {\n");
        json.Append(Invariant($"    \"lexiconFrequency\": {Number(Weights.LexiconFrequency)},\n"));
        json.Append(Invariant($"    \"charModel\": {Number(Weights.CharModel)},\n"));
        json.Append(Invariant($"    \"contextPrior\": {Number(Weights.ContextPrior)},\n"));
        json.Append(Invariant($"    \"userLexicon\": {Number(Weights.UserLexicon)},\n"));
        json.Append(Invariant($"    \"edit\": {Number(Weights.Edit)},\n"));
        json.Append(Invariant($"    \"length\": {Number(Weights.Length)},\n"));
        json.Append(Invariant($"    \"capital\": {Number(Weights.Capital)},\n"));
        json.Append(Invariant($"    \"together\": {Number(Weights.Together)}\n"));
        json.Append("  },\n");
        foreach ((string mode, ThresholdSet verified, ThresholdSet unverified) in (ReadOnlySpan<(string, ThresholdSet, ThresholdSet)>)
            [("normal", NormalVerified, NormalUnverified), ("strict", StrictVerified, StrictUnverified)])
        {
            json.Append(Invariant($"  \"{mode}\": {{\n"));
            json.Append(Invariant($"    \"verified\": {SetJson(verified)},\n"));
            json.Append(Invariant($"    \"unverified\": {SetJson(unverified)}\n"));
            json.Append("  },\n");
        }

        json.Append(Invariant($"  \"pair\": {SetJson(Pair)},\n"));
        json.Append(Invariant($"  \"short\": {{\n    \"verified\": {SetJson(ShortVerified)}\n  }},\n"));
        json.Append("  \"typo\": {\n");
        json.Append(Invariant($"    \"hint\": {SetJson(Typo.Hint)},\n"));
        json.Append("    \"auto\": {\n");
        json.Append(Invariant($"      \"verified\": {SetJson(Typo.AutoVerified)},\n"));
        json.Append(Invariant($"      \"unverified\": {SetJson(Typo.AutoUnverified)}\n"));
        json.Append("    }\n  },\n");
        json.Append("  \"combined\": {\n");
        json.Append(Invariant($"    \"hint\": {SetJson(Combined.Hint)},\n"));
        json.Append(Invariant($"    \"next\": {SetJson(CombinedNext)},\n"));
        json.Append("    \"auto\": {\n");
        json.Append(Invariant($"      \"verified\": {SetJson(Combined.AutoVerified)},\n"));
        json.Append(Invariant($"      \"unverified\": {SetJson(Combined.AutoUnverified)}\n"));
        json.Append("    }\n  },\n");
        json.Append(Invariant($"  \"space\": {{\n    \"auto\": {SetJson(SpaceAuto)}\n  }}"));
        if (Provenance is { } provenance)
        {
            json.Append(",\n  \"provenance\": {\n");
            json.Append(Invariant($"    \"harness\": {Text(provenance.Harness)},\n"));
            json.Append(Invariant($"    \"split\": {Text(provenance.Split)},\n"));
            AppendHashes(json, "packs", provenance.Packs);
            json.Append(",\n");
            AppendHashes(json, "corpora", provenance.Corpora);
            json.Append(Invariant($",\n    \"typo\": {Text(provenance.Typo)}"));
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

    /// <summary>
    /// The thresholds a blocked word gives way under (ADR-0066): the act of <c>short.verified</c>, at least the other set's own, and the
    /// other set's margin.
    /// </summary>
    /// <param name="shortVerified">The <c>short.verified</c> set.</param>
    /// <param name="other"><c>normal.verified</c> for a word on its own, <c>pair</c> for a short word of the retroactive pair.</param>
    internal static ThresholdSet BlockedOf(ThresholdSet shortVerified, ThresholdSet other) => new(Math.Max(shortVerified.Act, other.Act), other.Margin);

    /// <summary>
    /// The thresholds a short twin joins the word after it under (ADR-0078): two texts of one kind, told apart by the margin of <c>normal.verified</c> alone.
    /// </summary>
    /// <param name="normalVerified">The <c>normal.verified</c> set.</param>
    internal static ThresholdSet TwinPairOf(ThresholdSet normalVerified) => new(normalVerified.Margin, normalVerified.Margin);

    /// <summary>A threshold set a decision picks (<see cref="AppProfile.ThresholdSetFor"/>).</summary>
    /// <param name="id">The set.</param>
    internal ThresholdSet this[ThresholdSetId id] => id switch
    {
        ThresholdSetId.NormalVerified or ThresholdSetId.ShortAtSentenceStart or ThresholdSetId.LeadingLetterKey or ThresholdSetId.TwinWord => NormalVerified,
        ThresholdSetId.ShortVerified => ShortVerified,
        ThresholdSetId.BlockedWord => BlockedOf(ShortVerified, NormalVerified),
        ThresholdSetId.NormalUnverified => NormalUnverified,
        ThresholdSetId.StrictVerified => StrictVerified,
        ThresholdSetId.StrictUnverified => StrictUnverified,
        ThresholdSetId.TypoAutoVerified => Typo.AutoVerified,
        ThresholdSetId.TypoAutoUnverified => Typo.AutoUnverified,
        ThresholdSetId.CombinedAutoVerified => Combined.AutoVerified,
        ThresholdSetId.CombinedAutoUnverified => Combined.AutoUnverified,
        ThresholdSetId.SpaceAuto => SpaceAuto,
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
        if (format != FormatVersion)
        {
            throw new InvalidDataException(Invariant($"Thresholds format {format} is not supported; this reader reads format {FormatVersion}."));
        }

        // In the order of the document, so that the first member missing is the one reported.
        ScoringWeightsDocument weights = Required(document.Weights, "weights");
        var scoringWeights = new ScoringWeights(
            Required(weights.LexiconFrequency, "weights.lexiconFrequency"),
            Required(weights.CharModel, "weights.charModel"),
            Required(weights.ContextPrior, "weights.contextPrior"),
            Required(weights.UserLexicon, "weights.userLexicon"),
            Required(weights.Edit, "weights.edit"),
            Required(weights.Length, "weights.length"),
            Required(weights.Capital, "weights.capital"),
            Required(weights.Together, "weights.together"));
        ProfileModeDocument normal = Required(document.Normal, "normal");
        ThresholdSet normalVerified = SetOf(normal.Verified, "normal.verified");
        ThresholdSet normalUnverified = SetOf(normal.Unverified, "normal.unverified");
        ProfileModeDocument strict = Required(document.Strict, "strict");
        ThresholdSet strictVerified = SetOf(strict.Verified, "strict.verified");
        ThresholdSet strictUnverified = SetOf(strict.Unverified, "strict.unverified");
        ThresholdSet pair = SetOf(document.Pair, "pair");
        ThresholdSet shortVerified = SetOf(Required(document.Short, "short").Verified, "short.verified");
        TypoSetsDocument typoSets = Required(document.Typo, "typo");
        ThresholdSet hint = SetOf(typoSets.Hint, "typo.hint");
        TypoAutoSetsDocument auto = Required(typoSets.Auto, "typo.auto");
        var typo = new TypoThresholdSets(hint, SetOf(auto.Verified, "typo.auto.verified"), SetOf(auto.Unverified, "typo.auto.unverified"));
        CombinedSetsDocument combinedSets = Required(document.Combined, "combined");
        ThresholdSet combinedHint = SetOf(combinedSets.Hint, "combined.hint");
        ThresholdSet combinedNext = SetOf(combinedSets.Next, "combined.next");
        TypoAutoSetsDocument combinedAuto = Required(combinedSets.Auto, "combined.auto");
        var combined = new TypoThresholdSets(
            combinedHint, SetOf(combinedAuto.Verified, "combined.auto.verified"), SetOf(combinedAuto.Unverified, "combined.auto.unverified"));
        ThresholdSet spaceAuto = SetOf(Required(document.Space, "space").Auto, "space.auto");
        ThresholdsProvenance? provenance = document.Provenance is { } present ? ProvenanceOf(present) : null;
        try
        {
            return new Thresholds(scoringWeights, normalVerified, normalUnverified, strictVerified, strictUnverified, pair, typo, combined, provenance, shortVerified, combinedNext, spaceAuto);
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException("Not valid thresholds: " + e.Message, e);
        }
    }

    /// <summary>
    /// The first rule the weights and sets break, as a message that names the member at fault by its path in the file;
    /// <see langword="null"/> when they keep every rule. Each number first, in the order of the file; then the order of
    /// the sets, act before margin: an unverified set at least its verified set, a strict set at least its normal set, <c>short.verified</c> at least <c>normal.verified</c>, a typo
    /// auto set at least the hint set and the unverified one at least the verified one; the same of the combined sets, and each
    /// combined set at least the typo set of the same use (ticket 083); <c>combined.next</c> between <c>combined.hint</c> and
    /// <c>combined.auto.verified</c> (ADR-0072).
    /// </summary>
    private static string? RuleBrokenBy(
        ScoringWeights weights,
        ThresholdSet normalVerified,
        ThresholdSet normalUnverified,
        ThresholdSet strictVerified,
        ThresholdSet strictUnverified,
        ThresholdSet pair,
        TypoThresholdSets typo,
        TypoThresholdSets combined,
        ThresholdSet shortVerified,
        ThresholdSet combinedNext,
        ThresholdSet spaceAuto)
    {
        // A threshold of 0 would convert a text that scores no higher than the as-typed text, or than another text.
        (string Path, double Value)[] numbers =
        [
            ("weights.lexiconFrequency", weights.LexiconFrequency),
            ("weights.charModel", weights.CharModel),
            ("weights.contextPrior", weights.ContextPrior),
            ("weights.userLexicon", weights.UserLexicon),
            ("weights.edit", weights.Edit),
            .. Numbers("normal.verified", normalVerified),
            .. Numbers("normal.unverified", normalUnverified),
            .. Numbers("strict.verified", strictVerified),
            .. Numbers("strict.unverified", strictUnverified),
            .. Numbers("pair", pair),
            .. Numbers("short.verified", shortVerified),
            .. Numbers("typo.hint", typo.Hint),
            .. Numbers("typo.auto.verified", typo.AutoVerified),
            .. Numbers("typo.auto.unverified", typo.AutoUnverified),
            .. Numbers("combined.hint", combined.Hint),
            .. Numbers("combined.next", combinedNext),
            .. Numbers("combined.auto.verified", combined.AutoVerified),
            .. Numbers("combined.auto.unverified", combined.AutoUnverified),
            .. Numbers("space.auto", spaceAuto),
        ];
        foreach ((string path, double value) in numbers)
        {
            if (!(double.IsFinite(value) && value > 0))
            {
                return Invariant($"{path} is {value}; it must be a positive finite number.");
            }
        }

        foreach ((string path, double value) in (ReadOnlySpan<(string, double)>)[("weights.length", weights.Length), ("weights.capital", weights.Capital), ("weights.together", weights.Together)])
        {
            if (!(double.IsFinite(value) && value >= 0))
            {
                return Invariant($"{path} is {value}; it must be a finite number, 0 or more.");
            }
        }

        (string Path, ThresholdSet Set, string FloorPath, ThresholdSet Floor)[] orders =
        [
            ("normal.unverified", normalUnverified, "normal.verified", normalVerified),
            ("strict.unverified", strictUnverified, "strict.verified", strictVerified),
            ("strict.verified", strictVerified, "normal.verified", normalVerified),
            ("strict.unverified", strictUnverified, "normal.unverified", normalUnverified),
            ("short.verified", shortVerified, "normal.verified", normalVerified),
            ("typo.auto.verified", typo.AutoVerified, "typo.hint", typo.Hint),
            ("typo.auto.unverified", typo.AutoUnverified, "typo.auto.verified", typo.AutoVerified),
            ("combined.auto.verified", combined.AutoVerified, "combined.hint", combined.Hint),
            ("combined.auto.unverified", combined.AutoUnverified, "combined.auto.verified", combined.AutoVerified),
            ("combined.next", combinedNext, "combined.hint", combined.Hint),
            ("combined.auto.verified", combined.AutoVerified, "combined.next", combinedNext),
            ("combined.hint", combined.Hint, "typo.hint", typo.Hint),
            ("combined.auto.verified", combined.AutoVerified, "typo.auto.verified", typo.AutoVerified),
            ("combined.auto.unverified", combined.AutoUnverified, "typo.auto.unverified", typo.AutoUnverified),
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

        if (string.IsNullOrWhiteSpace(provenance.Typo))
        {
            return "provenance.typo is blank.";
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
            HashesOf(Required(provenance.Corpora, "provenance.corpora"), "provenance.corpora"),
            Required(provenance.Typo, "provenance.typo"));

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
