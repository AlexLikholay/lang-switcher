using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

public sealed class PackRoundTripTests : IDisposable
{
    private readonly TempPacks _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void WriteThenRead_PreservesTheHeader()
    {
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.Write()));

        Assert.Equal(PackFormatVersion.Current, reader.FormatVersion);
        Assert.Equal(new PackFormatVersion(1, 0), reader.FormatVersion);
        Assert.Equal(SamplePacks.PackVersion, reader.PackVersion);
        Assert.Equal("uk", reader.Language);
        Assert.Equal(32, reader.BodySha256.Length);
    }

    [Fact]
    public void WriteThenRead_PreservesTheManifest()
    {
        PackManifest written = SamplePacks.Manifest();

        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.Write(written, SamplePacks.Sections())));

        PackManifest read = reader.Manifest;
        Assert.Equal(written.Language, read.Language);
        Assert.Equal(written.Script, read.Script);
        Assert.Equal(written.Alphabet, read.Alphabet);
        Assert.Equal(written.InWordChars, read.InWordChars);
        Assert.Equal(written.MinVetoFreq, read.MinVetoFreq);
        Assert.Equal(written.SpellingVariants, read.SpellingVariants);
        Assert.Equal(written.ShortWords.Keys.Order(StringComparer.Ordinal), read.ShortWords.Keys.Order(StringComparer.Ordinal));
        Assert.All(written.ShortWords, word => Assert.Equal(word.Value, read.ShortWords[word.Key]));
        Assert.Equal(written.SentenceStartWords.Keys.Order(StringComparer.Ordinal), read.SentenceStartWords.Keys.Order(StringComparer.Ordinal));
        Assert.All(written.SentenceStartWords, word => Assert.Equal(word.Value, read.SentenceStartWords[word.Key]));
        Assert.Equal(written.PreferredTwins.Keys, read.PreferredTwins.Keys);
        Assert.All(written.PreferredTwins, word => Assert.Equal(word.Value, read.PreferredTwins[word.Key]));
        Assert.Equal(written.DominantTwins.Keys, read.DominantTwins.Keys);
        Assert.All(written.DominantTwins, word => Assert.Equal(word.Value, read.DominantTwins[word.Key]));
        Assert.Equal(written.Sources, read.Sources);
        Assert.Equal(written.Licenses, read.Licenses);
    }

    [Fact]
    public void WriteThenRead_PreservesTheSectionBytes()
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[PackSectionType.WordModel] = SamplePacks.Payload(seed: 4, length: 17);
        sections[(PackSectionType)0x7F] = SamplePacks.Payload(seed: 5, length: 0);

        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.Write(SamplePacks.Manifest(), sections)));

        foreach ((PackSectionType type, ReadOnlyMemory<byte> bytes) in sections)
        {
            Assert.True(reader.TryGetSection(type, out ReadOnlyMemory<byte> read), $"section {type}");
            Assert.Equal(bytes.ToArray(), read.ToArray());
        }

        Assert.True(reader.TryGetSection(PackSectionType.Manifest, out ReadOnlyMemory<byte> manifest));
        Assert.False(manifest.IsEmpty);
        Assert.Equal(
            [PackSectionType.Manifest, PackSectionType.Lexicon, PackSectionType.CharModel, PackSectionType.WordModel, (PackSectionType)0x7F],
            reader.Sections.Select(section => section.Type));
    }

    [Fact]
    public void Sections_AreAlignedToEightBytes()
    {
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.Write()));

        Assert.All(reader.Sections, section => Assert.Equal(0, section.Offset % 8));
    }

    [Fact]
    public void AMissingSection_IsNotFound()
    {
        using PackReader reader = PackReader.Open(_packs.Save(SamplePacks.Write()));

        Assert.False(reader.TryGetSection(PackSectionType.WordModel, out ReadOnlyMemory<byte> section));
        Assert.True(section.IsEmpty);
    }

    [Fact]
    public void TwoWritesOfTheSameInput_AreByteIdentical()
    {
        byte[] first = SamplePacks.Write(SamplePacks.Manifest(), SamplePacks.Sections());

        Dictionary<PackSectionType, ReadOnlyMemory<byte>> reordered = new()
        {
            [PackSectionType.CharModel] = SamplePacks.Sections()[PackSectionType.CharModel],
            [PackSectionType.Lexicon] = SamplePacks.Sections()[PackSectionType.Lexicon],
        };
        byte[] second = SamplePacks.Write(SamplePacks.Manifest(), reordered);

        Assert.Equal(first, second);
    }

    [Fact]
    public void TheWriter_RefusesAManifestSectionOfItsOwn()
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[PackSectionType.Manifest] = new byte[] { 0x7B, 0x7D };

        Assert.Throws<ArgumentException>(() => SamplePacks.Write(SamplePacks.Manifest(), sections));
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("v1.0.0")]
    [InlineData("01.0.0")]
    [InlineData("")]
    public void TheWriter_RefusesAPackVersionThatIsNoSemVer(string packVersion) =>
        Assert.Throws<ArgumentException>(() => SamplePacks.Write(SamplePacks.Manifest(), SamplePacks.Sections(), packVersion));

    [Fact]
    public void TheWriter_RefusesAManifestTheReaderWouldReject() =>
        Assert.Throws<ArgumentException>(() => SamplePacks.Write(SamplePacks.Manifest() with { Script = "" }, SamplePacks.Sections()));
}
