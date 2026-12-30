using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

public sealed class PackLexiconProviderTests : IDisposable
{
    private readonly TempPacks _packs = new();
    private readonly RecordingDiagnostics _diagnostics = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void ALoadedPack_GivesItsFactsLexiconAndCharacterModel()
    {
        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write()));

        ILanguageInfo facts = Assert.IsAssignableFrom<ILanguageInfo>(provider.LanguageInfoFor("uk"));
        Assert.Equal("uk", facts.Language);
        Assert.Equal("Cyrillic", facts.Script);
        Assert.Equal(3, facts.MinVetoFreq);
        Assert.Contains('ґ', facts.Alphabet);
        Assert.Contains('Ґ', facts.Alphabet);
        Assert.DoesNotContain('ы', facts.Alphabet);
        Assert.Equal(new HashSet<char> { '\'', 'ʼ', '-' }, facts.InWordChars);
        Assert.Equal(new Dictionary<char, char> { ['ґ'] = 'г', ['Ґ'] = 'Г' }, facts.SpellingVariants);
        Assert.Equal(["ні", "чи"], facts.ShortWords.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(new HashSet<string> { "en", "pl" }, facts.ShortWords["ні"]);
        Assert.Equal(new HashSet<string> { "en" }, facts.ShortWords["чи"]);
        Assert.Equal(new HashSet<string> { "en" }, Assert.Single(facts.SentenceStartWords, word => word.Key == "ми").Value);
        Assert.Equal(new HashSet<string> { "en", "pl" }, Assert.Single(facts.PreferredTwins, word => word.Key == "добрий").Value);
        Assert.Equal(new HashSet<string> { "pl" }, Assert.Single(facts.DominantTwins, word => word.Key == "мені").Value);

        FakeSectionReaders.SectionLexicon lexicon = Assert.IsType<FakeSectionReaders.SectionLexicon>(provider.LexiconFor("uk"));
        Assert.Equal(SamplePacks.Sections()[PackSectionType.Lexicon].ToArray(), lexicon.Section.ToArray());
        FakeSectionReaders.SectionCharModel charModel = Assert.IsType<FakeSectionReaders.SectionCharModel>(provider.CharModelFor("uk"));
        Assert.Equal(SamplePacks.Sections()[PackSectionType.CharModel].ToArray(), charModel.Section.ToArray());

        Assert.Empty(provider.LoadFailures);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void APackBuiltWithoutSpellingVariants_GivesNone()
    {
        using PackLexiconProvider provider = Load(("uk", SamplePacks.WriteRaw(SamplePacks.ManifestJson())));

        Assert.Empty(Assert.IsAssignableFrom<ILanguageInfo>(provider.LanguageInfoFor("uk")).SpellingVariants);
    }

    [Fact]
    public void APackBuiltWithoutShortWords_ListsNone()
    {
        using PackLexiconProvider provider = Load(("uk", SamplePacks.WriteRaw(SamplePacks.ManifestJson())));

        Assert.Empty(Assert.IsAssignableFrom<ILanguageInfo>(provider.LanguageInfoFor("uk")).ShortWords);
        Assert.Empty(provider.LanguageInfoFor("uk")!.SentenceStartWords);
        Assert.Empty(provider.LanguageInfoFor("uk")!.PreferredTwins);
        Assert.Empty(provider.LanguageInfoFor("uk")!.DominantTwins);
    }

    [Fact]
    public void ALanguageWithoutAPack_GivesNothing()
    {
        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write()));

        Assert.Null(provider.LanguageInfoFor("ru"));
        Assert.Null(provider.LexiconFor("ru"));
        Assert.Null(provider.CharModelFor("ru"));
        Assert.Empty(provider.LoadFailures);
    }

    [Fact]
    public void APackThatFailsToLoad_GivesNoneOfItsParts_AndIsReported()
    {
        byte[] corrupted = SamplePacks.Write(SamplePacks.Manifest("ru"), SamplePacks.Sections());
        corrupted[^1] ^= 0x01;

        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write()), ("ru", corrupted));

        AssertNothingFor(provider, "ru");
        Assert.NotNull(provider.LanguageInfoFor("uk"));
        Assert.Equal(PackRejection.ChecksumMismatch, provider.LoadFailures["ru"]);
        Assert.Equal([PackRejection.ChecksumMismatch], _diagnostics.Counted);
    }

    [Fact]
    public void AMissingPackFile_IsReportedUnreadable()
    {
        using PackLexiconProvider provider = PackLexiconProvider.Load(
            new Dictionary<string, string> { ["uk"] = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".lspack") },
            new FakeSectionReaders(),
            _diagnostics);

        AssertNothingFor(provider, "uk");
        Assert.Equal(PackRejection.Unreadable, provider.LoadFailures["uk"]);
    }

    [Fact]
    public void APackOfAnotherLanguage_IsRejected()
    {
        using PackLexiconProvider provider = Load(("ru", SamplePacks.Write()));

        AssertNothingFor(provider, "ru");
        AssertNothingFor(provider, "uk");
        Assert.Equal(PackRejection.LanguageMismatch, provider.LoadFailures["ru"]);
    }

    [Theory]
    [InlineData(PackSectionType.Lexicon)]
    [InlineData(PackSectionType.CharModel)]
    public void APackWithoutALexiconOrCharacterModel_GivesNoneOfItsParts(PackSectionType missing)
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections.Remove(missing);

        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write(SamplePacks.Manifest(), sections)));

        AssertNothingFor(provider, "uk");
        Assert.Equal(PackRejection.MissingSection, provider.LoadFailures["uk"]);
    }

    [Theory]
    [InlineData(PackSectionType.Lexicon)]
    [InlineData(PackSectionType.CharModel)]
    public void ASectionItsReaderCannotRead_GivesNoneOfThePacksParts(PackSectionType unreadable)
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[unreadable] = new byte[] { FakeSectionReaders.Unreadable, 1, 2 };

        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write(SamplePacks.Manifest(), sections)));

        AssertNothingFor(provider, "uk");
        Assert.Equal(PackRejection.SectionUnreadable, provider.LoadFailures["uk"]);
    }

    [Fact]
    public void UnknownSectionsAndTheReservedWordModel_AreIgnored()
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = SamplePacks.Sections();
        sections[PackSectionType.WordModel] = new byte[] { FakeSectionReaders.Unreadable, 0, 0 };
        sections[(PackSectionType)0x42] = new byte[] { FakeSectionReaders.Unreadable };
        sections[(PackSectionType)0xFFFF] = SamplePacks.Payload(seed: 9, length: 64);

        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write(SamplePacks.Manifest(), sections)));

        Assert.NotNull(provider.LanguageInfoFor("uk"));
        Assert.NotNull(provider.LexiconFor("uk"));
        Assert.NotNull(provider.CharModelFor("uk"));
        Assert.Empty(provider.LoadFailures);
    }

    [Fact]
    public void Languages_AreComparedOrdinally()
    {
        using PackLexiconProvider provider = Load(("uk", SamplePacks.Write()));

        Assert.Null(provider.LanguageInfoFor("UK"));
    }

    private PackLexiconProvider Load(params (string Language, byte[] Pack)[] packs) => PackLexiconProvider.Load(
        packs.ToDictionary(pack => pack.Language, pack => _packs.Save(pack.Pack, $"{pack.Language}-{Guid.NewGuid():N}.lspack")),
        new FakeSectionReaders(),
        _diagnostics);

    private static void AssertNothingFor(PackLexiconProvider provider, string language)
    {
        Assert.Null(provider.LanguageInfoFor(language));
        Assert.Null(provider.LexiconFor(language));
        Assert.Null(provider.CharModelFor(language));
    }
}
