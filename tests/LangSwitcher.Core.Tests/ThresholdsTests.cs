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
          "format": 8,
          "weights": { "lexiconFrequency": 1.5, "charModel": 2.5, "contextPrior": 3.5, "userLexicon": 4.5, "edit": 5.5, "length": 6.5, "capital": 7.5, "together": 8.5 },
          "normal": {
            "verified": { "act": 10, "margin": 2 },
            "unverified": { "act": 11, "margin": 3 }
          },
          "strict": {
            "verified": { "act": 12, "margin": 4 },
            "unverified": { "act": 13, "margin": 5 }
          },
          "pair": { "act": 14, "margin": 6 },
          "short": {
            "verified": { "act": 21, "margin": 13 }
          },
          "typo": {
            "hint": { "act": 15, "margin": 7 },
            "auto": {
              "verified": { "act": 16, "margin": 8 },
              "unverified": { "act": 17, "margin": 9 }
            }
          },
          "combined": {
            "hint": { "act": 18, "margin": 10 },
            "next": { "act": 18.5, "margin": 10.5 },
            "auto": {
              "verified": { "act": 19, "margin": 11 },
              "unverified": { "act": 20, "margin": 12 }
            }
          },
          "space": {
            "auto": { "act": 22, "margin": 14 }
          }
        }
        """;

    [Fact]
    public void AValidDocument_IsRead()
    {
        Thresholds thresholds = Thresholds.Parse(Valid);

        Assert.Equal(new ScoringWeights(LexiconFrequency: 1.5, CharModel: 2.5, ContextPrior: 3.5, UserLexicon: 4.5, Edit: 5.5, Length: 6.5, Capital: 7.5, Together: 8.5), thresholds.Weights);
        Assert.Equal(new ThresholdSet(Act: 10, Margin: 2), thresholds.NormalVerified);
        Assert.Equal(new ThresholdSet(Act: 11, Margin: 3), thresholds.NormalUnverified);
        Assert.Equal(new ThresholdSet(Act: 12, Margin: 4), thresholds.StrictVerified);
        Assert.Equal(new ThresholdSet(Act: 13, Margin: 5), thresholds.StrictUnverified);
        Assert.Equal(new ThresholdSet(Act: 14, Margin: 6), thresholds.Pair);
        Assert.Equal(new ThresholdSet(Act: 21, Margin: 13), thresholds.ShortVerified);
        Assert.Equal(new ThresholdSet(Act: 15, Margin: 7), thresholds.Typo.Hint);
        Assert.Equal(new ThresholdSet(Act: 16, Margin: 8), thresholds.Typo.AutoVerified);
        Assert.Equal(new ThresholdSet(Act: 17, Margin: 9), thresholds.Typo.AutoUnverified);
        Assert.Equal(new ThresholdSet(Act: 18, Margin: 10), thresholds.Combined.Hint);
        Assert.Equal(new ThresholdSet(Act: 18.5, Margin: 10.5), thresholds.CombinedNext);
        Assert.Equal(new ThresholdSet(Act: 19, Margin: 11), thresholds.Combined.AutoVerified);
        Assert.Equal(new ThresholdSet(Act: 20, Margin: 12), thresholds.Combined.AutoUnverified);
        Assert.Equal(new ThresholdSet(Act: 22, Margin: 14), thresholds.SpaceAuto);
    }

    [Fact]
    public void EachThresholdSet_IsFoundByItsId()
    {
        Thresholds thresholds = Thresholds.Parse(Valid);

        Assert.Equal(thresholds.NormalVerified, thresholds[ThresholdSetId.NormalVerified]);
        Assert.Equal(thresholds.ShortVerified, thresholds[ThresholdSetId.ShortVerified]);
        Assert.Equal(thresholds.NormalUnverified, thresholds[ThresholdSetId.NormalUnverified]);
        Assert.Equal(thresholds.StrictVerified, thresholds[ThresholdSetId.StrictVerified]);
        Assert.Equal(thresholds.StrictUnverified, thresholds[ThresholdSetId.StrictUnverified]);
        Assert.Equal(thresholds.Typo.AutoVerified, thresholds[ThresholdSetId.TypoAutoVerified]);
        Assert.Equal(thresholds.Typo.AutoUnverified, thresholds[ThresholdSetId.TypoAutoUnverified]);
        Assert.Equal(thresholds.Combined.AutoVerified, thresholds[ThresholdSetId.CombinedAutoVerified]);
        Assert.Equal(thresholds.Combined.AutoUnverified, thresholds[ThresholdSetId.CombinedAutoUnverified]);
        Assert.Equal(thresholds.SpaceAuto, thresholds[ThresholdSetId.SpaceAuto]);
    }

    [Fact]
    public void TheCommittedThresholds_AreValid()
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"));

        Thresholds thresholds = Thresholds.Parse(json);

        Assert.Equal(Thresholds.FormatVersion, JsonNode.Parse(json)!["format"]!.GetValue<int>());
        Assert.Equal(TestThresholds.Committed.Weights, thresholds.Weights);
        Assert.NotNull(thresholds.Provenance);

        // Ticket 082 committed provisional typo values; ticket 084 calibrates them, and the provenance says so.
        Assert.StartsWith("calibrated by 117.1 (ticket 117", thresholds.Provenance.Typo, StringComparison.Ordinal);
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
    [InlineData("weights.edit")]
    [InlineData("weights.length")]
    [InlineData("weights.capital")]
    [InlineData("weights.together")]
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
    [InlineData("short")]
    [InlineData("short.verified")]
    [InlineData("short.verified.act")]
    [InlineData("short.verified.margin")]
    [InlineData("typo")]
    [InlineData("typo.hint")]
    [InlineData("typo.auto")]
    [InlineData("typo.auto.verified")]
    [InlineData("typo.auto.unverified")]
    [InlineData("typo.hint.act")]
    [InlineData("typo.auto.verified.margin")]
    [InlineData("typo.auto.unverified.act")]
    [InlineData("combined")]
    [InlineData("combined.hint")]
    [InlineData("space")]
    [InlineData("space.auto")]
    [InlineData("space.auto.act")]
    [InlineData("combined.next")]
    [InlineData("combined.next.margin")]
    [InlineData("combined.auto")]
    [InlineData("combined.auto.verified")]
    [InlineData("combined.auto.unverified")]
    [InlineData("combined.hint.margin")]
    [InlineData("combined.auto.verified.act")]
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
    [InlineData("short.verified.act", 9.5, "normal.verified.act")]
    [InlineData("short.verified.margin", 1.5, "normal.verified.margin")]
    public void AShortThresholdBelowItsNormalVerifiedOne_IsRejected(string path, double value, string normal)
    {
        // ADR-0049: a listed short word decides with a set at least as strict as normal.verified.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{path} ({value}) is below {normal}"), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ThresholdsBuiltInMemory_TakeNormalVerifiedAsTheShortSet_UnlessGiven()
    {
        var weights = new ScoringWeights(1, 1, 1, 1, 1);
        var set = new ThresholdSet(5, 2);
        var typo = new TypoThresholdSets(set, set, set);

        Assert.Equal(set, new Thresholds(weights, set, set, set, set, set, typo, typo).ShortVerified);
        Assert.Equal(new ThresholdSet(6, 3), new Thresholds(weights, set, set, set, set, set, typo, typo).WithShortVerified(new ThresholdSet(6, 3)).ShortVerified);
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set, set, set, set, typo, typo, shortVerified: set with { Act = 4 }));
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

    [Theory]
    [InlineData("typo.auto.verified.act", 14.5, "typo.hint.act")]
    [InlineData("typo.auto.verified.margin", 6.5, "typo.hint.margin")]
    [InlineData("typo.auto.unverified.act", 15.5, "typo.auto.verified.act")]
    [InlineData("typo.auto.unverified.margin", 7.5, "typo.auto.verified.margin")]
    public void ATypoSetBelowItsFloor_IsRejected(string path, double value, string floor)
    {
        // Ticket 082 (ADR-0035): an auto set is at least the hint set, an unverified set at least its verified set.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{path} ({value}) is below {floor}"), error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("combined.hint.act", 14.5, "typo.hint.act")]
    [InlineData("combined.hint.margin", 6.5, "typo.hint.margin")]
    [InlineData("combined.auto.verified.act", 15.5, "typo.auto.verified.act")]
    [InlineData("combined.auto.verified.margin", 7.5, "typo.auto.verified.margin")]
    [InlineData("combined.auto.unverified.act", 16.5, "typo.auto.unverified.act")]
    [InlineData("combined.auto.unverified.margin", 8.5, "typo.auto.unverified.margin")]
    public void ACombinedSetBelowItsTypoSet_IsRejected(string path, double value, string floor)
    {
        // Ticket 083 (ADR-0035): each combined set is at least the typo set of the same use. The values stay above the
        // combined set's own floors, so that only this rule is broken.
        string json = With(Valid, document =>
        {
            document["combined"] = JsonNode.Parse("""
                {
                  "hint": { "act": 15, "margin": 7 },
                  "next": { "act": 15, "margin": 7 },
                  "auto": { "verified": { "act": 16, "margin": 8 }, "unverified": { "act": 17, "margin": 9 } }
                }
                """);
        });

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(json, path, value)));

        Assert.Contains(Invariant($"{path} ({value}) is below {floor}"), error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("combined.next.act", 17.5, "combined.hint.act")]
    [InlineData("combined.next.margin", 9.5, "combined.hint.margin")]
    [InlineData("combined.auto.verified.act", 18.2, "combined.next.act")]
    [InlineData("combined.auto.verified.margin", 10.2, "combined.next.margin")]
    [InlineData("combined.auto.verified.act", 17.5, "combined.hint.act")]
    [InlineData("combined.auto.unverified.margin", 10.5, "combined.auto.verified.margin")]
    public void ACombinedSetBelowItsOwnFloor_IsRejected(string path, double value, string floor)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, value)));

        Assert.Contains(Invariant($"{path} ({value}) is below {floor}"), error.Message, StringComparison.Ordinal);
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
    [InlineData("weights.edit", 0)]
    [InlineData("typo.hint.act", -1)]
    [InlineData("typo.auto.unverified.margin", 0)]
    [InlineData("combined.hint.act", 0)]
    [InlineData("combined.next.margin", 0)]
    [InlineData("space.auto.act", 0)]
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
    public void WithoutASetForTheNextWord_ItIsTheOneOfACorrectionByItself()
    {
        // ADR-0072: thresholds built in memory, the calibrator's among them, name combined.next only where they want it lower.
        var weights = new ScoringWeights(1, 1, 1, 1, 1);
        var set = new ThresholdSet(5, 2);
        var next = new ThresholdSet(6, 3);
        var typo = new TypoThresholdSets(set, set with { Act = 9, Margin = 9 }, set with { Act = 9, Margin = 9 });

        Assert.Equal(typo.AutoVerified, new Thresholds(weights, set, set, set, set, set, typo, typo).CombinedNext);
        Assert.Equal(next, new Thresholds(weights, set, set, set, set, set, typo, typo, combinedNext: next).WithShortVerified(set).CombinedNext);
    }

    [Fact]
    public void ThresholdsBuiltInMemory_AreValidatedAsTheFileIs()
    {
        // Tests and tools build thresholds in memory; they keep the rules of the file.
        var weights = new ScoringWeights(1, 1, 1, 1, 1);
        var set = new ThresholdSet(5, 2);
        var typo = new TypoThresholdSets(set, set, set);

        Assert.Throws<ArgumentException>(() => new Thresholds(weights with { CharModel = double.NaN }, set, set, set, set, set, typo, typo));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights with { Edit = -1 }, set, set, set, set, set, typo, typo));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set, set, set, set with { Act = double.PositiveInfinity }, typo, typo));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set with { Margin = 1 }, set, set, set, typo, typo));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set, set, set, set, typo with { AutoUnverified = set with { Act = 4 } }, typo));
        Assert.Throws<ArgumentException>(() => new Thresholds(weights, set, set, set, set, set, typo, typo with { Hint = set with { Margin = 1 } }));
    }

    [Theory]
    [InlineData("weights.length")]
    [InlineData("weights.capital")]
    [InlineData("weights.together")]
    public void TheWeightsOfAMistypedWordsShape_MayBeZero_AndNotLess(string path)
    {
        // ADR-0074, ADR-0075: 0 leaves the term out, as no other weight can.
        Assert.NotNull(Thresholds.Parse(Set(Valid, path, 0)));
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, path, -1)));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    // The format.

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(9)]
    public void AnotherFormatVersion_IsRejected(int format)
    {
        // Format 8 (ticket 131) is the only one read: formats 1 and 2 have no typo sets, 3 no short set, 4 no combined.next, 5 no weights of a typo's length and capital, 6 none of keys pressed together, 7 no set for a moved Space, and the next one is not known.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(Valid, "format", format)));

        Assert.Contains(Invariant($"format {format} is not supported"), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFormat2Document_WithoutTheTypoMembers_IsRejected()
    {
        // The calibrated file of tickets 052 to 081, as it was.
        string json = With(ValidCalibrated, document =>
        {
            document["format"] = 2;
            document.Remove("typo");
            document.Remove("combined");
            document["weights"]!.AsObject().Remove("edit");
            document["provenance"]!.AsObject().Remove("typo");
        });

        Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));
    }

    [Fact]
    public void AFormat3Document_WithoutTheShortSet_IsRejected()
    {
        // The calibrated file of tickets 082 to 038, as it was.
        string json = With(ValidCalibrated, document =>
        {
            document["format"] = 3;
            document.Remove("short");
        });

        Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));
    }

    // The provenance (ticket 052): calibrated values say where they come from; ticket 082 adds where the typo values do.

    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary><see cref="Valid"/> with a provenance: calibrated values.</summary>
    private static string ValidCalibrated => With(Valid, document =>
    {
        document["provenance"] = new JsonObject
        {
            ["harness"] = "052.1",
            ["split"] = "calibration",
            ["packs"] = new JsonObject { ["ru"] = Hash.Replace('0', 'f'), ["en"] = Hash },
            ["corpora"] = new JsonObject { ["corpus"] = Hash.Replace('1', 'e') },
            ["typo"] = "provisional",
        };
    });

    [Fact]
    public void ACalibratedDocument_IsRead_WithItsProvenance()
    {
        Thresholds thresholds = Thresholds.Parse(ValidCalibrated);

        Assert.Equal(new ThresholdSet(14, 6), thresholds.Pair);
        ThresholdsProvenance provenance = Assert.IsType<ThresholdsProvenance>(thresholds.Provenance);
        Assert.Equal(("052.1", "calibration"), (provenance.Harness, provenance.Split));
        Assert.Equal(["en", "ru"], provenance.Packs.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Hash.Replace('0', 'f'), provenance.Packs["ru"]);
        Assert.Equal(Hash.Replace('1', 'e'), provenance.Corpora["corpus"]);
        Assert.Equal("provisional", provenance.Typo);
    }

    [Fact]
    public void ADocumentWithoutAProvenance_IsUncalibrated() => Assert.Null(Thresholds.Parse(Valid).Provenance);

    [Theory]
    [InlineData("provenance.harness")]
    [InlineData("provenance.split")]
    [InlineData("provenance.packs")]
    [InlineData("provenance.corpora")]
    [InlineData("provenance.typo")]
    public void AMissingProvenanceMember_IsRejected_ByItsPath(string path)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Without(ValidCalibrated, path)));

        Assert.Contains($"{path} is missing", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("provenance.harness", "")]
    [InlineData("provenance.split", " ")]
    [InlineData("provenance.typo", "")]
    [InlineData("provenance.packs.en", "0123")]
    [InlineData("provenance.packs.en", "0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("provenance.corpora.corpus", "g123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public void AProvenanceValueThatBreaksItsRule_IsRejected_ByItsPath(string path, string value)
    {
        // Names are not blank; a hash is a SHA-256 in lowercase hex.
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(ValidCalibrated, path, value)));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("provenance.packs")]
    [InlineData("provenance.corpora")]
    public void AnEmptyProvenanceMap_IsRejected(string path)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(Set(ValidCalibrated, path, new JsonObject())));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownProvenanceMember_IsRejected()
    {
        string json = With(ValidCalibrated, document => document["provenance"]!["date"] = "2026-12-05");

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Thresholds.Parse(json));

        Assert.Contains("date", error.Message, StringComparison.Ordinal);
    }

    // The writer.

    [Fact]
    public void ThresholdsWritten_AreReadBackTheSame_InTheirFormat()
    {
        foreach (string json in (string[])[Valid, ValidCalibrated])
        {
            Thresholds thresholds = Thresholds.Parse(json);

            string written = thresholds.ToJson();
            Thresholds read = Thresholds.Parse(written);

            Assert.Equal(thresholds.Weights, read.Weights);
            Assert.Equal(
                [thresholds.NormalVerified, thresholds.NormalUnverified, thresholds.StrictVerified, thresholds.StrictUnverified, thresholds.Pair],
                [read.NormalVerified, read.NormalUnverified, read.StrictVerified, read.StrictUnverified, read.Pair]);
            Assert.Equal(thresholds.ShortVerified, read.ShortVerified);
            Assert.Equal(thresholds.Typo, read.Typo);
            Assert.Equal(thresholds.Combined, read.Combined);
            Assert.Equal(thresholds.CombinedNext, read.CombinedNext);
            Assert.Equal(thresholds.Provenance?.Typo, read.Provenance?.Typo);
            Assert.Equal(thresholds.Provenance?.Packs.Count, read.Provenance?.Packs.Count);
            Assert.Equal(written, read.ToJson());
        }
    }

    [Fact]
    public void ThresholdsAreWritten_AsTheReadmeLaysThemOut()
    {
        string written = Thresholds.Parse(With(ValidCalibrated, document => document["weights"]!["charModel"] = 0.1 + 0.2)).ToJson();

        Assert.Equal(
            """
            {
              "format": 8,
              "weights": {
                "lexiconFrequency": 1.5,
                "charModel": 0.30000000000000004,
                "contextPrior": 3.5,
                "userLexicon": 4.5,
                "edit": 5.5,
                "length": 6.5,
                "capital": 7.5,
                "together": 8.5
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
              "short": {
                "verified": { "act": 21, "margin": 13 }
              },
              "typo": {
                "hint": { "act": 15, "margin": 7 },
                "auto": {
                  "verified": { "act": 16, "margin": 8 },
                  "unverified": { "act": 17, "margin": 9 }
                }
              },
              "combined": {
                "hint": { "act": 18, "margin": 10 },
                "next": { "act": 18.5, "margin": 10.5 },
                "auto": {
                  "verified": { "act": 19, "margin": 11 },
                  "unverified": { "act": 20, "margin": 12 }
                }
              },
              "space": {
                "auto": { "act": 22, "margin": 14 }
              },
              "provenance": {
                "harness": "052.1",
                "split": "calibration",
                "packs": {
                  "en": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                  "ru": "f123456789abcdeff123456789abcdeff123456789abcdeff123456789abcdef"
                },
                "corpora": {
                  "corpus": "0e23456789abcdef0e23456789abcdef0e23456789abcdef0e23456789abcdef"
                },
                "typo": "provisional"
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
