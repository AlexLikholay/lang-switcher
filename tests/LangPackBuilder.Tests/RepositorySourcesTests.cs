using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The committed <c>data/sources/</c> (ticket 043), copied next to the tests: the manifests of en, ru and uk (ticket 045),
/// every one passing the licence policy with the builder's adapters, and README.md listing every host they download
/// from (input for human task H3).
/// </summary>
public sealed class RepositorySourcesTests
{
    private static readonly string _directory = Path.Combine(AppContext.BaseDirectory, "sources");

    [Fact]
    public void TheReadme_IsCopied() => Assert.True(File.Exists(Path.Combine(_directory, "README.md")));

    [Fact]
    public void TheSourceManifestsOfEnRuAndUk_AreCommitted_EachForItsLanguage()
    {
        foreach (string language in (string[])["en", "ru", "uk"])
        {
            string path = Path.Combine(_directory, $"{language}.json");
            Assert.True(File.Exists(path), path);
            Assert.Equal(language, SourceManifest.Parse(File.ReadAllText(path), path).Language);
        }
    }

    [Fact]
    public void EveryCommittedSourceManifest_PassesThePolicy()
    {
        foreach (string path in Directory.EnumerateFiles(_directory, "*.json"))
        {
            SourceManifest manifest = SourceManifest.Parse(File.ReadAllText(path), path);
            Assert.Empty(SourceAdapters.Default.Problems(manifest, path));
        }
    }

    [Fact]
    public void TheReadme_ListsEveryHostOfTheCommittedSources()
    {
        string readme = File.ReadAllText(Path.Combine(_directory, "README.md"));

        foreach (string path in Directory.EnumerateFiles(_directory, "*.json"))
        {
            foreach (SourceEntry source in SourceManifest.Parse(File.ReadAllText(path), path).Sources)
            {
                foreach (SourceFile file in source.Files)
                {
                    Assert.Contains($"`{file.Url.Host}`", readme, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void TheEnglishSourceManifest_ExpandsSCOWLsBritishDictionaryBesideTheAmericanOne_UnderSCOWLsLicence()
    {
        // Ticket 089 (decision of the user, 2026-12-16): SCOWL's own en_GB-ise, size 60 like en_US, not LibreOffice's LGPL en_GB.
        string path = Path.Combine(_directory, "en.json");
        SourceEntry[] hunspell = [.. SourceManifest.Parse(File.ReadAllText(path), path).Sources.Where(source => source.Adapter == "hunspell")];

        Assert.Equal(["Hunspell en_US (SCOWL)", "Hunspell en_GB-ise (SCOWL)"], hunspell.Select(source => source.Name));
        Assert.All(hunspell, source => Assert.Equal("LicenseRef-SCOWL", source.License));
    }

    [Fact]
    public void TheCommittedSpellingVariants_AreYoToYeInRussian_GheToGInUkrainian_AndNoneInEnglish()
    {
        Assert.Equal(new Dictionary<char, char> { ['ё'] = 'е' }, VariantsOf("ru"));
        Assert.Equal(new Dictionary<char, char> { ['ґ'] = 'г' }, VariantsOf("uk"));
        Assert.Empty(VariantsOf("en"));
    }

    [Fact]
    public void TheCommittedOneLetterWords_AreThoseOfAdr0047()
    {
        Assert.Equal("ai", ManifestOf("en").OneLetterWords);
        Assert.Equal("авикосуя", ManifestOf("ru").OneLetterWords);
        Assert.Equal("абвєжзійоуя", ManifestOf("uk").OneLetterWords);
    }

    private static SourceManifest ManifestOf(string language)
    {
        string path = Path.Combine(_directory, $"{language}.json");
        return SourceManifest.Parse(File.ReadAllText(path), path);
    }

    private static IReadOnlyDictionary<char, char> VariantsOf(string language)
    {
        string path = Path.Combine(_directory, $"{language}.json");
        return SourceManifest.Parse(File.ReadAllText(path), path).SpellingVariants;
    }
}
