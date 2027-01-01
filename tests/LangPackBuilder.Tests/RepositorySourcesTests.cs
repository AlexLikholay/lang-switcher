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
    public void TheEnglishFrequencies_AreOpenSubtitles_WithWordfreqForTheWordsWithAnApostrophe()
    {
        // Ticket 118 (ADR-0068): the OpenSubtitles list splits don't at its apostrophe.
        string path = Path.Combine(_directory, "en.json");
        SourceEntry[] frequencies = [.. SourceManifest.Parse(File.ReadAllText(path), path).Sources.Where(source => SourceAdapters.Default.Frequencies.ContainsKey(source.Adapter))];

        Assert.Equal(["frequency-list", "wordfreq-apostrophes"], frequencies.Select(source => source.Adapter));
        Assert.Equal("CC-BY-SA-4.0", frequencies[1].License);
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

    [Fact]
    public void TheCommittedShortWords_AreThoseOfAdr0049Adr0063AndAdr0081()
    {
        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["am"] = ["ru", "uk"], ["an"] = ["ru", "uk"], ["as"] = ["ru"], ["be"] = ["ru", "uk"], ["do"] = ["ru", "uk"],
                ["go"] = ["ru", "uk"], ["hi"] = ["ru", "uk"], ["is"] = ["ru"], ["me"] = ["ru", "uk"], ["my"] = ["ru", "uk"],
                ["no"] = ["ru", "uk"], ["of"] = ["ru", "uk"], ["ok"] = ["ru", "uk"], ["on"] = ["ru", "uk"], ["or"] = ["ru", "uk"],
                ["so"] = ["ru", "uk"], ["to"] = ["ru", "uk"], ["up"] = ["ru", "uk"], ["us"] = ["ru"],
            },
            ShortWordsOf("en"));
        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["бы"] = ["uk"], ["вы"] = ["uk"], ["да"] = ["en"], ["ей"] = ["en"], ["на"] = ["en"], ["но"] = ["en"], ["он"] = ["en"],
                ["от"] = ["en"],
            },
            ShortWordsOf("ru"));
        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["і"] = ["ru"], ["є"] = ["ru"],
                ["де"] = ["en"], ["зі"] = ["ru"], ["із"] = ["ru"], ["їй"] = ["ru"], ["її"] = ["ru"], ["їм"] = ["ru"], ["їх"] = ["ru"], ["на"] = ["en"],
                ["ні"] = ["en", "ru"], ["ці"] = ["ru"], ["ця"] = ["en"], ["чи"] = ["en"],
            },
            ShortWordsOf("uk"));
    }

    [Fact]
    public void TheCommittedSentenceStartWordsAndNotWords_AreThoseOfAdr0056Adr0060Adr0069AndAdr0078()
    {
        Assert.Equal(["ru", "uk"], Assert.Single(ManifestOf("en").SentenceStartWords, word => word.Key == "the").Value);
        Assert.Single(ManifestOf("en").SentenceStartWords);
        Assert.Equal(["en", "uk"], Assert.Single(ManifestOf("ru").SentenceStartWords, word => word.Key == "мы").Value);
        Assert.Equal(["en"], Assert.Single(ManifestOf("uk").SentenceStartWords, word => word.Key == "ми").Value);
        Assert.Single(ManifestOf("ru").SentenceStartWords);
        Assert.Single(ManifestOf("uk").SentenceStartWords);
        Assert.Equal(new HashSet<string> { "kb", "nb", "pf", "ult", "wt", "yb", "zr" }, ManifestOf("en").NotWords);
        Assert.Empty(ManifestOf("ru").NotWords);
        Assert.Empty(ManifestOf("uk").NotWords);
    }

    [Fact]
    public void TheCommittedPreferredTwins_AreThoseOfAdr0063Adr0069AndAdr0078()
    {
        Assert.Empty(ManifestOf("en").PreferredTwins);
        Assert.Equal(["en", "uk"], Assert.Single(ManifestOf("ru").PreferredTwins, word => word.Key == "добрый").Value);
        Assert.Equal(["uk"], Assert.Single(ManifestOf("ru").PreferredTwins, word => word.Key == "быстро").Value);
        Assert.Equal(2, ManifestOf("ru").PreferredTwins.Count);
        Assert.Equal(["en"], Assert.Single(ManifestOf("uk").PreferredTwins, word => word.Key == "був").Value);
        Assert.Single(ManifestOf("uk").PreferredTwins);
    }

    [Fact]
    public void TheCommittedDominantTwins_AreThoseOfAdr0078()
    {
        Assert.Empty(ManifestOf("en").DominantTwins);
        Assert.Equal(["были", "было", "взрыв", "забыл", "забыли", "мужчины", "сын"], ManifestOf("ru").DominantTwins.Keys.Order(StringComparer.Ordinal));
        Assert.All(ManifestOf("ru").DominantTwins.Values, from => Assert.Equal(["uk"], from));
        Assert.Equal(["листопаді", "мені", "повинні", "провів", "рік", "створені", "стіл"], ManifestOf("uk").DominantTwins.Keys.Order(StringComparer.Ordinal));
        Assert.All(ManifestOf("uk").DominantTwins.Values, from => Assert.Equal(["ru"], from));
    }

    private static Dictionary<string, string[]> ShortWordsOf(string language) =>
        ManifestOf(language).ShortWords.ToDictionary(word => word.Key, word => word.Value.ToArray(), StringComparer.Ordinal);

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
