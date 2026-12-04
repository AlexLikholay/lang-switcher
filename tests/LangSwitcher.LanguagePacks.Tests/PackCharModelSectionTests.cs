using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>The production section readers inside a pack, loaded by the provider (tickets 040, 041, 042).</summary>
public sealed class PackCharModelSectionTests : IDisposable
{
    private readonly TempPacks _packs = new();
    private readonly RecordingDiagnostics _diagnostics = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void APacksLexiconAndCharacterModel_AreReadFromTheirSections()
    {
        byte[] charModel = CharModelBuilder.Build([("привіт", 9), ("п'ять", 3)]);

        using PackLexiconProvider provider = Load(LexiconBuilder.Build([("п'ять", 3), ("привіт", 9)]), charModel);

        Assert.Empty(provider.LoadFailures);
        Assert.True(provider.LexiconFor("uk")!.TryGetFrequency("Привіт", out byte privit));
        Assert.Equal(9, privit);
        ICharModel model = Assert.IsAssignableFrom<ICharModel>(provider.CharModelFor("uk"));
        Assert.Equal(CharModelSection.Read(charModel).LogProb("привіт"), model.LogProb("привіт"));
        Assert.True(model.LogProb("привіт") > model.LogProb("тівирп"));
    }

    [Fact]
    public void TheCharacterModel_ReadsTheMappedFile_NotACopy()
    {
        PackLexiconProvider provider = Load(LexiconBuilder.Build([("привіт", 9)]), CharModelBuilder.Build([("привіт", 1)]));
        ICharModel model = provider.CharModelFor("uk")!;

        provider.Dispose();

        Assert.Throws<ObjectDisposedException>(() => model.LogProb("привіт"));
    }

    [Fact]
    public void AMalformedCharacterModelSection_RejectsThePack()
    {
        byte[] charModel = CharModelBuilder.Build([("привіт", 1)]);
        charModel[4] ^= 0x01;

        using PackLexiconProvider provider = Load(LexiconBuilder.Build([("привіт", 9)]), charModel);

        Assert.Null(provider.CharModelFor("uk"));
        Assert.Null(provider.LexiconFor("uk"));
        Assert.Null(provider.LanguageInfoFor("uk"));
        Assert.Equal(PackRejection.SectionUnreadable, provider.LoadFailures["uk"]);
        Assert.Equal([PackRejection.SectionUnreadable], _diagnostics.Counted);
    }

    private PackLexiconProvider Load(byte[] lexicon, byte[] charModel)
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[PackSectionType.Lexicon] = lexicon;
        sections[PackSectionType.CharModel] = charModel;
        string path = _packs.Save(SamplePacks.Write(SamplePacks.Manifest(), sections));
        return PackLexiconProvider.Load(new Dictionary<string, string> { ["uk"] = path }, new PackSectionReaders(), _diagnostics);
    }
}
