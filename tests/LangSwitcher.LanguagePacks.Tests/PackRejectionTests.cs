using System.Buffers.Binary;
using System.Text.Json.Nodes;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

public sealed class PackRejectionTests : IDisposable
{
    private const int FormatVersionOffset = 4;

    private readonly TempPacks _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void ACorruptedBody_IsRejectedForItsChecksum()
    {
        byte[] pack = SamplePacks.Write();
        pack[^1] ^= 0x01;

        Assert.Equal(PackRejection.ChecksumMismatch, Rejection(pack));
    }

    [Fact]
    public void ACorruptedSectionTable_IsRejectedForItsChecksum()
    {
        byte[] pack = SamplePacks.Write();
        int bodyStart = BodyStart(pack);
        pack[bodyStart + 3] ^= 0x01;

        Assert.Equal(PackRejection.ChecksumMismatch, Rejection(pack));
    }

    [Fact]
    public void ANextMajorFormatVersion_IsRejected()
    {
        byte[] pack = SamplePacks.Write();
        SetFormatVersion(pack, (byte)(PackFormatVersion.Current.Major + 1), PackFormatVersion.Current.Minor);

        Assert.Equal(PackRejection.UnsupportedFormatVersion, Rejection(pack));
    }

    [Fact]
    public void AnOlderMajorFormatVersion_IsRejected()
    {
        byte[] pack = SamplePacks.Write();
        SetFormatVersion(pack, 0, 0);

        Assert.Equal(PackRejection.UnsupportedFormatVersion, Rejection(pack));
    }

    [Fact]
    public void ANextMinorFormatVersion_IsAccepted()
    {
        byte[] pack = SamplePacks.Write();
        PackFormatVersion next = new(PackFormatVersion.Current.Major, (byte)(PackFormatVersion.Current.Minor + 1));
        SetFormatVersion(pack, next.Major, next.Minor);

        using PackReader reader = PackReader.Open(_packs.Save(pack));

        Assert.Equal(next, reader.FormatVersion);
        Assert.Equal("uk", reader.Manifest.Language);
    }

    [Theory]
    [InlineData("language")]
    [InlineData("script")]
    [InlineData("alphabet")]
    [InlineData("inWordChars")]
    [InlineData("minVetoFreq")]
    [InlineData("sources")]
    [InlineData("licenses")]
    public void AManifestMissingARequiredField_IsRejected(string field)
    {
        JsonObject manifest = SamplePacks.ManifestJson();
        Assert.True(manifest.Remove(field));

        Assert.Equal(PackRejection.ManifestFieldMissing, Rejection(SamplePacks.WriteRaw(manifest)));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("version")]
    [InlineData("license")]
    [InlineData("attribution")]
    public void ASourceMissingARequiredField_IsRejected(string field)
    {
        JsonObject manifest = SamplePacks.ManifestJson();
        Assert.True(manifest["sources"]![0]!.AsObject().Remove(field));

        Assert.Equal(PackRejection.ManifestFieldMissing, Rejection(SamplePacks.WriteRaw(manifest)));
    }

    [Theory]
    [InlineData("script", "")]
    [InlineData("alphabet", "")]
    [InlineData("alphabet", "a😀")]
    [InlineData("inWordChars", "😀")]
    [InlineData("minVetoFreq", 256)]
    [InlineData("minVetoFreq", -1)]
    [InlineData("minVetoFreq", 1.5)]
    [InlineData("minVetoFreq", "3")]
    [InlineData("licenses", "MPL-1.1")]
    public void AManifestWithAnInvalidField_IsRejected(string field, object value)
    {
        JsonObject manifest = SamplePacks.ManifestJson();
        manifest[field] = JsonValue.Create(value);

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(SamplePacks.WriteRaw(manifest)));
    }

    [Fact]
    public void AManifestWithoutSpellingVariants_IsAccepted_WithNone()
    {
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.WriteRaw(SamplePacks.ManifestJson())));

        Assert.Empty(reader.Manifest.SpellingVariants);
    }

    [Theory]
    [InlineData("\"бв\"")]
    [InlineData("[\"б\", \"в\"]")]
    [InlineData("{\"б\": 1}")]
    [InlineData("{\"бв\": \"а\"}")]
    [InlineData("{\"б\": \"\"}")]
    [InlineData("{\"б\": \"ґ\"}")]
    [InlineData("{\"ґ\": \"б\"}")]
    [InlineData("{\"б\": \"б\"}")]
    [InlineData("{\"б\": \"а\", \"б\": \"в\"}")]
    [InlineData("{\"б\": \"а\", \"а\": \"в\"}")]
    public void AManifestWithInvalidSpellingVariants_IsRejected(string variants)
    {
        JsonObject manifest = SamplePacks.ManifestJson();
        string json = manifest.ToJsonString().TrimEnd('}') + ",\"spellingVariants\":" + variants + "}";

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(SamplePacks.WriteRaw(json)));
    }

    [Fact]
    public void AManifestWithoutShortWords_IsAccepted_WithNone()
    {
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.WriteRaw(SamplePacks.ManifestJson())));

        Assert.Empty(reader.Manifest.ShortWords);
    }

    [Theory]
    [InlineData("[\"бв\"]")]
    [InlineData("{\"бв\": \"en\"}")]
    [InlineData("{\"бв\": []}")]
    [InlineData("{\"бв\": [1]}")]
    [InlineData("{\"бв\": [\"\"]}")]
    [InlineData("{\"бв\": [\"uk\"]}")]
    [InlineData("{\"бв\": [\"en\", \"en\"]}")]
    [InlineData("{\"\": [\"en\"]}")]
    [InlineData("{\"Б\": [\"en\"]}")]
    [InlineData("{\"ґ\": [\"en\"]}")]
    [InlineData("{\"бва\": [\"en\"]}")]
    [InlineData("{\"Бв\": [\"en\"]}")]
    [InlineData("{\"бґ\": [\"en\"]}")]
    [InlineData("{\"б-\": [\"en\"]}")]
    [InlineData("{\"бв\": [\"en\"], \"бв\": [\"ru\"]}")]
    public void AManifestWithInvalidShortWords_IsRejected(string shortWords)
    {
        JsonObject manifest = SamplePacks.ManifestJson();
        string json = manifest.ToJsonString().TrimEnd('}') + ",\"shortWords\":" + shortWords + "}";

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(SamplePacks.WriteRaw(json)));
    }

    [Theory]
    [InlineData("\"sentenceStartWords\":{\"бв\": []}")]
    [InlineData("\"sentenceStartWords\":{\"б\": [\"en\"]}")]
    [InlineData("\"shortWords\":{\"бв\": [\"en\"]},\"sentenceStartWords\":{\"бв\": [\"ru\"]}")] // In both lists.
    public void AManifestWithInvalidSentenceStartWords_IsRejected(string fields)
    {
        string json = SamplePacks.ManifestJson().ToJsonString().TrimEnd('}') + "," + fields + "}";

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(SamplePacks.WriteRaw(json)));
    }

    [Fact]
    public void AShortWordOfOneLetter_IsAccepted()
    {
        // ADR-0081.
        string json = SamplePacks.ManifestJson().ToJsonString().TrimEnd('}') + ",\"shortWords\":{\"б\": [\"en\"]}}";
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.WriteRaw(json)));

        Assert.Equal(["en"], Assert.Single(reader.Manifest.ShortWords, word => word.Key == "б").Value);
    }

    [Fact]
    public void ASentenceStartWordOfThreeLetters_IsAccepted()
    {
        // ADR-0069.
        string json = SamplePacks.ManifestJson().ToJsonString().TrimEnd('}') + ",\"sentenceStartWords\":{\"абв\": [\"en\"]}}";
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.WriteRaw(json)));

        Assert.Equal(["en"], Assert.Single(reader.Manifest.SentenceStartWords, word => word.Key == "абв").Value);
    }

    [Theory]
    [InlineData("{\"абв\": []}")]
    [InlineData("{\"аб\": [\"en\"]}")] // Two letters are a short word's.
    [InlineData("{\"абґ\": [\"en\"]}")]
    [InlineData("{\"абв\": [\"uk\"]}")]
    public void AManifestWithInvalidPreferredTwins_IsRejected(string twins)
    {
        string json = SamplePacks.ManifestJson().ToJsonString().TrimEnd('}') + ",\"preferredTwins\":" + twins + "}";

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(SamplePacks.WriteRaw(json)));
    }

    [Theory]
    [InlineData("{\"абв\": []}")]
    [InlineData("{\"аб\": [\"en\"]}")]
    [InlineData("{\"абґ\": [\"en\"]}")]
    [InlineData("{\"абв\": [\"uk\"]}")]
    [InlineData("{\"абв\": [\"en\"]}, \"preferredTwins\": {\"абв\": [\"en\"]}")] // A word of both lists.
    public void AManifestWithInvalidDominantTwins_IsRejected(string twins)
    {
        string json = SamplePacks.ManifestJson().ToJsonString().TrimEnd('}') + ",\"dominantTwins\":" + twins + "}";

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(SamplePacks.WriteRaw(json)));
    }

    [Fact]
    public void AManifestThatIsNoJson_IsRejected()
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[PackSectionType.Manifest] = "{ not json"u8.ToArray();
        using MemoryStream stream = new();
        PackWriter.WriteRaw(stream, SamplePacks.PackVersion, "uk", sections);

        Assert.Equal(PackRejection.ManifestInvalid, Rejection(stream.ToArray()));
    }

    [Fact]
    public void AManifestWithUnknownFields_IsAccepted()
    {
        JsonObject manifest = SamplePacks.ManifestJson();
        manifest["addedInALaterMinor"] = new JsonArray(1, 2, 3);

        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.WriteRaw(manifest)));

        Assert.Equal("Cyrillic", reader.Manifest.Script);
    }

    [Fact]
    public void AManifestOfAnotherLanguageThanTheHeader_IsRejected() =>
        Assert.Equal(PackRejection.LanguageMismatch, Rejection(SamplePacks.WriteRaw(SamplePacks.ManifestJson(), language: "ru")));

    [Fact]
    public void APackWithoutAManifest_IsRejected()
    {
        using MemoryStream stream = new();
        PackWriter.WriteRaw(stream, SamplePacks.PackVersion, "uk", SamplePacks.Sections());

        Assert.Equal(PackRejection.MissingManifest, Rejection(stream.ToArray()));
    }

    [Fact]
    public void AnotherMagic_IsRejected()
    {
        byte[] pack = SamplePacks.Write();
        pack[0] = (byte)'X';

        Assert.Equal(PackRejection.BadMagic, Rejection(pack));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(40)]
    public void ATruncatedPack_IsRejected(int length)
    {
        byte[] pack = SamplePacks.Write()[..length];

        Assert.Contains(Rejection(pack), new[] { PackRejection.UnsupportedSize, PackRejection.BadHeader });
    }

    [Fact]
    public void APackCutInsideItsSections_IsRejected()
    {
        byte[] pack = SamplePacks.Write();

        Assert.Equal(PackRejection.ChecksumMismatch, Rejection(pack[..^10]));
    }

    [Fact]
    public void ASectionOutsideTheFile_IsRejected()
    {
        byte[] pack = SamplePacks.Write();
        int bodyStart = BodyStart(pack);
        // The first entry follows the u16 count: u16 type, u32 offset, u32 length.
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(bodyStart + 2 + 2 + 4), uint.MaxValue);
        Rehash(pack, bodyStart);

        Assert.Equal(PackRejection.BadSectionTable, Rejection(pack));
    }

    [Fact]
    public void ASectionTypeListedTwice_IsRejected()
    {
        byte[] pack = SamplePacks.Write();
        int bodyStart = BodyStart(pack);
        // The second entry (Lexicon) becomes a second Manifest.
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(bodyStart + 2 + 10), (ushort)PackSectionType.Manifest);
        Rehash(pack, bodyStart);

        Assert.Equal(PackRejection.BadSectionTable, Rejection(pack));
    }

    [Fact]
    public void OverlappingSections_AreRejected()
    {
        byte[] pack = SamplePacks.Write();
        int bodyStart = BodyStart(pack);
        // The second entry starts where the first does.
        uint firstOffset = BinaryPrimitives.ReadUInt32LittleEndian(pack.AsSpan(bodyStart + 2 + 2));
        BinaryPrimitives.WriteUInt32LittleEndian(pack.AsSpan(bodyStart + 2 + 10 + 2), firstOffset);
        Rehash(pack, bodyStart);

        Assert.Equal(PackRejection.BadSectionTable, Rejection(pack));
    }

    [Fact]
    public void AMissingFile_IsUnreadable() =>
        Assert.Equal(PackRejection.Unreadable, Assert.Throws<PackFormatException>(() => PackReader.Open(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".lspack"))).Reason);

    [Fact]
    public void TheRejection_NamesItsReason()
    {
        byte[] pack = SamplePacks.Write();
        pack[^1] ^= 0x01;

        PackFormatException rejection = Assert.Throws<PackFormatException>(() => PackReader.Open(_packs.Save(pack)));

        Assert.Contains(nameof(PackRejection.ChecksumMismatch), rejection.Message, StringComparison.Ordinal);
    }

    private PackRejection Rejection(byte[] pack) =>
        Assert.Throws<PackFormatException>(() => PackReader.Open(_packs.Save(pack))).Reason;

    private static void SetFormatVersion(byte[] pack, byte major, byte minor) =>
        BinaryPrimitives.WriteUInt16LittleEndian(pack.AsSpan(FormatVersionOffset), (ushort)((major << 8) | minor));

    /// <summary>Where the body starts: after magic, format version, pack version, language and the SHA-256.</summary>
    private static int BodyStart(byte[] pack)
    {
        int offset = FormatVersionOffset + 2;
        offset += 1 + pack[offset];
        offset += 1 + pack[offset];
        return offset + 32;
    }

    private static void Rehash(byte[] pack, int bodyStart) =>
        System.Security.Cryptography.SHA256.HashData(pack.AsSpan(bodyStart), pack.AsSpan(bodyStart - 32, 32));
}
