using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>The lexicon section inside a pack, loaded by the provider (tickets 040, 041).</summary>
public sealed class PackLexiconSectionTests : IDisposable
{
    private readonly TempPacks _packs = new();
    private readonly RecordingDiagnostics _diagnostics = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void APacksLexicon_IsReadFromItsSection()
    {
        using PackLexiconProvider provider = Load(LexiconBuilder.Build([("п'ять", 3), ("привіт", 9)]));

        ILexicon lexicon = Assert.IsAssignableFrom<ILexicon>(provider.LexiconFor("uk"));
        Assert.True(lexicon.TryGetFrequency("Привіт", out byte privit));
        Assert.True(lexicon.TryGetFrequency("пʼять", out byte pyat));
        Assert.Equal((9, 3), (privit, pyat));
        Assert.False(lexicon.TryGetFrequency("привет", out _));
        Assert.Empty(provider.LoadFailures);
    }

    [Fact]
    public void TheLexicon_ReadsTheMappedFile_NotACopy()
    {
        PackLexiconProvider provider = Load(LexiconBuilder.Build([("привіт", 9)]));
        ILexicon lexicon = provider.LexiconFor("uk")!;

        provider.Dispose();

        Assert.Throws<ObjectDisposedException>(() => lexicon.TryGetFrequency("привіт", out _));
    }

    [Fact]
    public void AMalformedLexiconSection_RejectsThePack()
    {
        byte[] section = LexiconBuilder.Build([("привіт", 9)]);
        section[0] ^= 0x01;

        using PackLexiconProvider provider = Load(section);

        Assert.Null(provider.LexiconFor("uk"));
        Assert.Null(provider.LanguageInfoFor("uk"));
        Assert.Equal(PackRejection.SectionUnreadable, provider.LoadFailures["uk"]);
    }

    private PackLexiconProvider Load(byte[] lexicon)
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[PackSectionType.Lexicon] = lexicon;
        string path = _packs.Save(SamplePacks.Write(SamplePacks.Manifest(), sections));
        return PackLexiconProvider.Load(new Dictionary<string, string> { ["uk"] = path }, new Readers(), _diagnostics);
    }

    /// <summary>The real lexicon reader with the fake character model (ticket 042 has the real one).</summary>
    private sealed class Readers : IPackSectionReaders
    {
        private readonly FakeSectionReaders _fake = new();

        public ILexicon ReadLexicon(ReadOnlyMemory<byte> section) => LexiconSection.Read(section);

        public ICharModel ReadCharModel(ReadOnlyMemory<byte> section) => _fake.ReadCharModel(section);
    }
}
