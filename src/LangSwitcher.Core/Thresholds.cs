using System.Globalization;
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
    /// <summary>The version of the format <see cref="Parse"/> reads.</summary>
    public const int FormatVersion = 1;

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
    /// <exception cref="ArgumentException">A weight or threshold breaks a rule; the message names it by its path in the file.</exception>
    internal Thresholds(
        ScoringWeights weights,
        ThresholdSet normalVerified,
        ThresholdSet normalUnverified,
        ThresholdSet strictVerified,
        ThresholdSet strictUnverified,
        ThresholdSet pair)
    {
        if (RuleBrokenBy(weights, normalVerified, normalUnverified, strictVerified, strictUnverified, pair) is { } error)
        {
            throw new ArgumentException(error);
        }

        Weights = weights;
        NormalVerified = normalVerified;
        NormalUnverified = normalUnverified;
        StrictVerified = strictVerified;
        StrictUnverified = strictUnverified;
        Pair = pair;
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
            Required(weights.UserLexicon, "weights.userLexicon"));
        ProfileModeDocument normal = Required(document.Normal, "normal");
        ThresholdSet normalVerified = SetOf(normal.Verified, "normal.verified");
        ThresholdSet normalUnverified = SetOf(normal.Unverified, "normal.unverified");
        ProfileModeDocument strict = Required(document.Strict, "strict");
        ThresholdSet strictVerified = SetOf(strict.Verified, "strict.verified");
        ThresholdSet strictUnverified = SetOf(strict.Unverified, "strict.unverified");
        ThresholdSet pair = SetOf(document.Pair, "pair");
        try
        {
            return new Thresholds(scoringWeights, normalVerified, normalUnverified, strictVerified, strictUnverified, pair);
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
