using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The thresholds file, data/thresholds/thresholds.json (ARCHITECTURE §5.4 steps 6 and 7, ADR-0023, ticket 024): its
/// format, read by <see cref="Thresholds.Parse"/>, and its validation. Every threshold set must be there; each threshold
/// of an unverified set is at least that of its verified set, each of a strict set at least that of its normal set; weights
/// and thresholds are positive finite numbers. A document that breaks a rule is rejected with an
/// <see cref="InvalidDataException"/> that names what is wrong.
/// </summary>
public sealed class ThresholdsTests
{
    /// <summary>A valid document whose numbers all differ, so that a mix-up shows.</summary>
    private const string Valid = """
        {
          "format": 1,
          "weights": { "lexiconFrequency": 1.5, "charModel": 2.5, "contextPrior": 3.5, "userLexicon": 4.5 },
          "normal": {
            "verified": { "act": 10, "margin": 2 },
            "unverified": { "act": 11, "margin": 3 }
          },
          "strict": {
            "verified": { "act": 12, "margin": 4 },
            "unverified": { "act": 13, "margin": 5 }
          },
          "pair": { "act": 14, "margin": 6 }
        }
        """;

    [Fact]
    public void AValidDocument_IsRead()
    {
        Thresholds thresholds = Thresholds.Parse(Valid);

        Assert.Equal(new ScoringWeights(LexiconFrequency: 1.5, CharModel: 2.5, ContextPrior: 3.5, UserLexicon: 4.5), thresholds.Weights);
        Assert.Equal(new ThresholdSet(Act: 10, Margin: 2), thresholds.NormalVerified);
        Assert.Equal(new ThresholdSet(Act: 11, Margin: 3), thresholds.NormalUnverified);
        Assert.Equal(new ThresholdSet(Act: 12, Margin: 4), thresholds.StrictVerified);
        Assert.Equal(new ThresholdSet(Act: 13, Margin: 5), thresholds.StrictUnverified);
        Assert.Equal(new ThresholdSet(Act: 14, Margin: 6), thresholds.Pair);
    }

    [Fact]
    public void EachThresholdSet_IsFoundByItsId()
    {
        Thresholds thresholds = Thresholds.Parse(Valid);

        Assert.Equal(thresholds.NormalVerified, thresholds[ThresholdSetId.NormalVerified]);
        Assert.Equal(thresholds.NormalUnverified, thresholds[ThresholdSetId.NormalUnverified]);
        Assert.Equal(thresholds.StrictVerified, thresholds[ThresholdSetId.StrictVerified]);
        Assert.Equal(thresholds.StrictUnverified, thresholds[ThresholdSetId.StrictUnverified]);
    }

    [Fact]
    public void TheCommittedThresholds_AreValid()
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"));

        Thresholds thresholds = Thresholds.Parse(json);

        Assert.Equal(Thresholds.FormatVersion, JsonNode.Parse(json)!["format"]!.GetValue<int>());
        Assert.Equal(TestThresholds.Committed.Weights, thresholds.Weights);
        Assert.NotNull(thresholds.Provenance);
    }

    [Fact]
    public void TheFixtureThresholds_AreValid_AndUncalibrated()
    {
        // tests/golden/thresholds.json: the values the hand-computed cases were written for (ticket 052 keeps them).
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json"));

        Thresholds thresholds = Thresholds.Parse(json);

        Assert.Null(thresholds.Provenance);
        Assert.Equal(new ThresholdSet(8, 3), thresholds.NormalVerified);
    }

    [Fact]
    public void EqualThresholds_AreValid()
    {
        // At least, not more: an unverified set may equal its verified set, a strict set its normal set.
        string json = With(Valid, document =>
        {
            foreach (string mode in (string[])["normal", "strict"])
            {
                foreach (string path in (string[])["verified", "unverified"])
                {
                    document[mode]![path] = new JsonObject { ["act"] = 10, ["margin"] = 2 };
                }
            }
        });

        Thresholds thresholds = Thresholds.Parse(json);

        Assert.Equal(new ThresholdSet(10, 2), thresholds.StrictUnverified);
    }

    // Every member is required.

    [Theory]
    [InlineData("format")]
    [InlineData("weights")]
    [InlineData("weights.lexiconFrequency")]
    [InlineData("weights.charModel")]
    [InlineData("weights.contextPrior")]
    [InlineData("weights.userLexicon")]
    [InlineData("normal")]
    [InlineData("normal.verified")]
    [InlineData("normal.unverified")]
    [InlineData("strict")]
    [InlineData("strict.verified")]
    [InlineData("strict.unverified")]
    [InlineData("pair")]
    [InlineData("normal.verified.act")]
    [InlineData("normal.unverified.margin")]
    [InlineData("strict.verified.margin")]
    [InlineData("strict.unverified.act")]
    [InlineData("pair.act")]
    [InlineData("pair.margin")]
    public void AMissingMember_IsRejected_ByItsPath(string path)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Without(Valid, path)));

        Assert.Contains($"{path} is missing", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("strict.unverified")]
    [InlineData("weights.charModel")]
    [InlineData("pair.margin")]
    public void ANullMember_IsMissing(string path)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value: null)));

        Assert.Contains($"{path} is missing", error.Message, StringComparison.Ordinal);
    }

    // The order of the sets: an unverified threshold is at least its verified one, a strict threshold at least its normal one.

    [Theory]
    [InlineData("normal.unverified.act", 9.5, "normal.verified.act")]
    [InlineData("normal.unverified.margin", 1.5, "normal.verified.margin")]
    [InlineData("strict.unverified.act", 11.5, "strict.verified.act")]
    [InlineData("strict.unverified.margin", 3.5, "strict.verified.margin")]
    public void AnUnverifiedThresholdBelowItsVerifiedOne_IsRejected(string path, double value, string verified)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{path} ({value}) is below {verified}"), error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("strict.verified.act", 9.5, "normal.verified.act")]
    [InlineData("strict.verified.margin", 1.5, "normal.verified.margin")]
    public void AStrictThresholdBelowItsNormalOne_IsRejected(string path, double value, string normal)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{path} ({value}) is below {normal}"), error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("normal.unverified.act", 13.5, "strict.unverified.act", 13)]
    [InlineData("normal.unverified.margin", 5.5, "strict.unverified.margin", 5)]
    public void AStrictUnverifiedThresholdBelowItsNormalOne_IsRejected(string path, double value, string strict, double strictValue)
    {
        // The normal unverified threshold is raised above the strict one, which stays at least its verified one.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{strict} ({strictValue}) is below {path}"), error.Message, StringComparison.Ordinal);
    }

    // Values.

    [Theory]
    [InlineData("weights.lexiconFrequency", 0)]
    [InlineData("weights.charModel", -1)]
    [InlineData("weights.contextPrior", 0)]
    [InlineData("weights.userLexicon", -0.5)]
    [InlineData("normal.verified.act", 0)]
    [InlineData("normal.verified.margin", -2)]
    [InlineData("pair.act", -1)]
    [InlineData("pair.margin", 0)]
    public void ANumberThatIsNotPositive_IsRejected(string path, double value)
    {
        // A threshold of 0 would convert a candidate that scores no higher than the as-typed text, or than another text.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{path} is {value}"), error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("weights.charModel")]
    [InlineData("strict.unverified.act")]
    [InlineData("pair.margin")]
    public void ANumberTooLargeForADouble_IsRejected(string path)
    {
        Assert.Throws<InvalidDataException>(() => Thresholds.Parse(WithRawNumber(Valid, path, "1e400")));
    }

    [Fact]
    public void ThresholdsBuiltInMemory_AreValidatedAsTheFileIs()
    {
        // Tests and tools build thresholds in memory; they keep the rules of the file.
        var weights = new ScoringWeights(1, 1, 1, 1);
        var set = new ThresholdSet(5, 2);

        Assert.Throws<ArgumentException>(() => new Thresholds(weights with { CharModel = double.NaN }, set, set, set, set, set));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set, set, set, set with { Act = double.PositiveInfinity }));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set with { Margin = 1 }, set, set, set));
    }

    // The format.

    [Fact]
    public void AnotherFormatVersion_IsRejected()
    {
        // Format 2 is read since ticket 052; the next one is not.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, "format", 3)));

        Assert.Contains("format 3 is not supported", error.Message, StringComparison.Ordinal);
    }

    // Format 2 (ticket 052): format 1 with the provenance of calibrated values.

    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary><see cref="Valid"/> in format 2, with a provenance.</summary>
    private static string ValidFormat2 => With(Valid, document =>
    {
        document["format"] = 2;
        document["provenance"] = new JsonObject
        {
            ["harness"] = "052.1",
            ["split"] = "calibration",
            ["packs"] = new JsonObject { ["ru"] = Hash.Replace('0', 'f'), ["en"] = Hash },
            ["corpora"] = new JsonObject { ["corpus"] = Hash.Replace('1', 'e') },
        };
    });

    [Fact]
    public void AFormat2Document_IsRead_WithItsProvenance()
    {
        Thresholds thresholds = Thresholds.Parse(ValidFormat2);

        Assert.Equal(new ThresholdSet(14, 6), thresholds.Pair);
        ThresholdsProvenance provenance = Assert.IsType<ThresholdsProvenance>(thresholds.Provenance);
        Assert.Equal(("052.1", "calibration"), (provenance.Harness, provenance.Split));
        Assert.Equal(["en", "ru"], provenance.Packs.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Hash.Replace('0', 'f'), provenance.Packs["ru"]);
        Assert.Equal(Hash.Replace('1', 'e'), provenance.Corpora["corpus"]);
    }

    [Fact]
    public void AFormat1Document_HasNoProvenance() => Assert.Null(Thresholds.Parse(Valid).Provenance);

    [Fact]
    public void Format2WithoutAProvenance_IsRejected()
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Without(ValidFormat2, "provenance")));

        Assert.Contains("provenance is missing", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Format1WithAProvenance_IsRejected()
    {
        // Format 1 has no provenance: a document that has one says it is format 2.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(ValidFormat2, "format", 1)));

        Assert.Contains("provenance", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("provenance.harness")]
    [InlineData("provenance.split")]
    [InlineData("provenance.packs")]
    [InlineData("provenance.corpora")]
    public void AMissingProvenanceMember_IsRejected_ByItsPath(string path)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Without(ValidFormat2, path)));

        Assert.Contains($"{path} is missing", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("provenance.harness", "")]
    [InlineData("provenance.split", " ")]
    [InlineData("provenance.packs.en", "0123")]
    [InlineData("provenance.packs.en", "0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("provenance.corpora.corpus", "g123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public void AProvenanceValueThatBreaksItsRule_IsRejected_ByItsPath(string path, string value)
    {
        // Names are not blank; a hash is a SHA-256 in lowercase hex.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(ValidFormat2, path, value)));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("provenance.packs")]
    [InlineData("provenance.corpora")]
    public void AnEmptyProvenanceMap_IsRejected(string path)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(ValidFormat2, path, new JsonObject())));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownProvenanceMember_IsRejected()
    {
        string json = With(ValidFormat2, document => document["provenance"]!["date"] = "2026-12-05");

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));

        Assert.Contains("date", error.Message, StringComparison.Ordinal);
    }

    // The writer.

    [Fact]
    public void ThresholdsWritten_AreReadBackTheSame_InTheirFormat()
    {
        foreach (string json in (string[])[Valid, ValidFormat2])
        {
            Thresholds thresholds = Thresholds.Parse(json);

            string written = thresholds.ToJson();
            Thresholds read = Thresholds.Parse(written);

            Assert.Equal(thresholds.Weights, read.Weights);
            Assert.Equal(
                [thresholds.NormalVerified, thresholds.NormalUnverified, thresholds.StrictVerified, thresholds.StrictUnverified, thresholds.Pair],
                [read.NormalVerified, read.NormalUnverified, read.StrictVerified, read.StrictUnverified, read.Pair]);
            Assert.Equal(JsonNode.Parse(json)!["format"]!.GetValue<int>(), JsonNode.Parse(written)!["format"]!.GetValue<int>());
            Assert.Equal(thresholds.Provenance?.Packs.Count, read.Provenance?.Packs.Count);
            Assert.Equal(written, read.ToJson());
        }
    }

    [Fact]
    public void ThresholdsAreWritten_AsTheReadmeLaysThemOut()
    {
        string written = Thresholds.Parse(With(ValidFormat2, document => document["weights"]!["charModel"] = 0.1 + 0.2)).ToJson();

        Assert.Equal(
            """
            {
              "format": 2,
              "weights": {
                "lexiconFrequency": 1.5,
                "charModel": 0.30000000000000004,
                "contextPrior": 3.5,
                "userLexicon": 4.5
              },
              "normal": {
                "verified": { "act": 10, "margin": 2 },
                "unverified": { "act": 11, "margin": 3 }
              },
              "strict": {
                "verified": { "act": 12, "margin": 4 },
                "unverified": { "act": 13, "margin": 5 }
              },
              "pair": { "act": 14, "margin": 6 },
              "provenance": {
                "harness": "052.1",
                "split": "calibration",
                "packs": {
                  "en": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                  "ru": "f123456789abcdeff123456789abcdeff123456789abcdeff123456789abcdef"
                },
                "corpora": {
                  "corpus": "0e23456789abcdef0e23456789abcdef0e23456789abcdef0e23456789abcdef"
                }
              }
            }

            """.ReplaceLineEndings("\n"),
            written);
    }

    [Theory]
    [InlineData("verifed")]
    [InlineData("comment")]
    public void AnUnknownMember_IsRejected(string member)
    {
        // A misspelt member would otherwise leave its set missing, or be silently ignored.
        string json = With(Valid, document => document["normal"]![member] = 1);

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));

        Assert.Contains(member, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADuplicateMember_IsRejected()
    {
        // The second act would otherwise win unseen.
        string json = Valid.Replace("\"act\": 14,", "\"act\": 14, \"act\": 1,", StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ \"format\": \"1\" }")]
    public void ADocumentThatIsNoThresholdsObject_IsRejected(string json) =>
        Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));

    [Fact]
    public void ANumberWrittenAsAString_IsRejected()
    {
        string json = Valid.Replace("\"act\": 10", "\"act\": \"10\"", StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));
    }

    [Fact]
    public void ANullDocument_IsRefused() => Assert.Throws<ArgumentNullException>(() => Thresholds.Parse(null!));

    /// <summary>The document with the member at a dotted path removed.</summary>
    private static string Without(string json, string path) => With(json, document =>
    {
        (JsonObject parent, string name) = Parent(document, path);
        Assert.True(parent.Remove(name));
    });

    /// <summary>The document with the member at a dotted path set to a value.</summary>
    private static string Set(string json, string path, JsonNode? value) => With(json, document =>
    {
        (JsonObject parent, string name) = Parent(document, path);
        Assert.True(parent.ContainsKey(name));
        parent[name] = value;
    });

    /// <summary>The document with the number at a dotted path written as the text given, which a JSON node cannot hold.</summary>
    private static string WithRawNumber(string json, string path, string number)
    {
        (JsonObject parent, string name) = Parent(JsonNode.Parse(json)!.AsObject(), path);
        string member = $"\"{name}\": {parent[name]!.ToJsonString()}";
        Assert.Single(Regex.Matches(json, Regex.Escape(member)));
        return json.Replace(member, $"\"{name}\": {number}", StringComparison.Ordinal);
    }

    /// <summary>Numbers as the messages write them, whatever the culture.</summary>
    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string With(string json, Action<JsonObject> change)
    {
        JsonObject document = JsonNode.Parse(json)!.AsObject();
        change(document);
        return document.ToJsonString();
    }

    private static (JsonObject Parent, string Name) Parent(JsonObject document, string path)
    {
        string[] names = path.Split('.');
        JsonObject parent = document;
        foreach (string name in names[..^1])
        {
            parent = parent[name]!.AsObject();
        }

        return (parent, names[^1]);
    }
}
