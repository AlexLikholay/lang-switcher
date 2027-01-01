using System.Text.Json.Nodes;
using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The source manifest (CONTEXT) and the licence policy (ADR-0018, ticket 043): a manifest is read only when every
/// source passes; otherwise every problem is reported, naming the file and the source.
/// </summary>
public sealed class SourceManifestTests
{
    [Fact]
    public void AValidManifest_IsRead()
    {
        SourceManifest manifest = SourceManifest.Parse(Fixture.Manifest().Text(), "uk.json");

        Assert.Equal("uk", manifest.Language);
        Assert.Equal("0.1.0", manifest.PackVersion);
        Assert.Equal("Cyrillic", manifest.Script);
        Assert.Equal("'ʼ-", manifest.InWordChars);
        Assert.Equal(1, manifest.MinVetoFreq);
        Assert.Equal(new Dictionary<char, char> { ['ґ'] = 'г' }, manifest.SpellingVariants);
        Assert.Equal("абвєжзійоуя", manifest.OneLetterWords);
        Assert.Equal(["Fixture words", "Fixture more words", "Fixture frequency"], manifest.Sources.Select(s => s.Name));
        SourceEntry words = manifest.Sources[0];
        Assert.Equal("word-list", words.Adapter);
        Assert.Equal("1.0", words.Version);
        Assert.Equal([new SourceFile(new Uri(Fixture.WordsUrl), Fixture.Sha256(Fixture.Words))], words.Files);
        Assert.Equal("MPL-1.1", words.License);
        Assert.Equal("Fixture words © Example authors", words.Attribution);
    }

    [Fact]
    public void ANonCommercialSource_FailsWithAClearMessage()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["nonCommercial"] = true;

        string problem = Assert.Single(ProblemsOf(json));

        Assert.Equal("uk.json: source 'Fixture words': its terms are non-commercial (NC); NC sources are not allowed in a pack (ADR-0018).", problem);
    }

    [Fact]
    public void ANoDerivativesSource_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["noDerivatives"] = true;

        Assert.Contains("no-derivatives (ND)", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CC-BY-NC-4.0", "non-commercial")]
    [InlineData("CC-BY-NC-SA-4.0", "non-commercial")]
    [InlineData("CC-BY-ND-4.0", "no-derivatives")]
    [InlineData("CC-BY-NC-ND-4.0", "non-commercial")]
    public void ALicenceWithNcOrNdTerms_Fails_EvenWhenTheFlagsSayOtherwise(string license, string terms)
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["license"] = license;

        IReadOnlyList<string> problems = ProblemsOf(json);

        Assert.Contains(problems, p => p.Contains($"licence {license} carries {terms}", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void AMissingLicence_Fails(string? license)
    {
        JsonObject json = Fixture.Manifest();
        if (license is null)
        {
            json.FirstSource().Remove("license");
        }
        else
        {
            json.FirstSource()["license"] = license;
        }

        Assert.Equal("uk.json: source 'Fixture words': it has no licence.", Assert.Single(ProblemsOf(json)));
    }

    [Theory]
    [InlineData("WTFPL-ish")]
    [InlineData("mpl-1.1")]
    [InlineData("GPL-2.0 OR MPL-1.1")]
    public void AnUnknownSpdxId_Fails(string license)
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["license"] = license;

        Assert.Contains($"unknown SPDX licence id '{license}'", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nonCommercial")]
    [InlineData("noDerivatives")]
    public void AnUndeclaredNcOrNdFlag_Fails(string flag)
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource().Remove(flag);

        Assert.Contains($"it does not declare '{flag}'", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("attribution", "it has no attribution")]
    [InlineData("name", "it has no name")]
    [InlineData("version", "it has no version")]
    [InlineData("adapter", "it has no adapter")]
    [InlineData("sha256", "its SHA-256 is not 64 lower-case hex digits")]
    [InlineData("url", "its URL is not an absolute HTTPS URL")]
    public void AMissingField_Fails(string field, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource().Remove(field);

        Assert.Contains(problem, Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://example.org/uk/words.txt")]
    [InlineData("ftp://example.org/uk/words.txt")]
    [InlineData("words.txt")]
    public void ANonHttpsUrl_Fails(string url)
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["url"] = url;

        Assert.Contains("its URL is not an absolute HTTPS URL", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855")]
    public void AMalformedChecksum_Fails(string sha256)
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["sha256"] = sha256;

        Assert.Contains("its SHA-256 is not 64 lower-case hex digits", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Fact]
    public void ASourceOfSeveralFiles_ListsThemInOrder()
    {
        JsonObject json = Fixture.Manifest();
        JsonObject source = json.FirstSource();
        source.Remove("url");
        source.Remove("sha256");
        source["files"] = new JsonArray(File("https://example.org/uk_UA.aff", 'a'), File("https://example.org/uk_UA.dic", 'b'));

        SourceEntry entry = SourceManifest.Parse(json.Text(), "uk.json").Sources[0];

        Assert.Equal(
            [new SourceFile(new Uri("https://example.org/uk_UA.aff"), new string('a', 64)), new SourceFile(new Uri("https://example.org/uk_UA.dic"), new string('b', 64))],
            entry.Files);
    }

    [Fact]
    public void ASourceWithFilesAndAUrl_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["files"] = new JsonArray(File("https://example.org/uk_UA.aff", 'a'));

        Assert.Contains("it gives both 'files' and a 'url' or 'sha256'; give one or the other", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Fact]
    public void ASourceWithEmptyFiles_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource().Remove("url");
        json.FirstSource().Remove("sha256");
        json.FirstSource()["files"] = new JsonArray();

        Assert.Contains("its 'files' are empty", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Fact]
    public void AMalformedFileOfASource_NamesTheFile()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource().Remove("url");
        json.FirstSource().Remove("sha256");
        json.FirstSource()["files"] = new JsonArray(File("https://example.org/uk_UA.aff", 'a'), new JsonObject { ["url"] = "http://example.org/uk_UA.dic", ["sha256"] = "x" });

        Assert.Equal(
            [
                "uk.json: source 'Fixture words': its file #2: URL is not an absolute HTTPS URL.",
                "uk.json: source 'Fixture words': its file #2: SHA-256 is not 64 lower-case hex digits.",
            ],
            ProblemsOf(json));
    }

    private static JsonObject File(string url, char digit) => new() { ["url"] = url, ["sha256"] = new string(digit, 64) };

    [Fact]
    public void EveryProblemOfEverySource_IsReported()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["nonCommercial"] = true;
        ((JsonObject)json["sources"]![2]!).Remove("license");

        IReadOnlyList<string> problems = ProblemsOf(json);

        Assert.Equal(2, problems.Count);
        Assert.Contains("'Fixture words'", problems[0], StringComparison.Ordinal);
        Assert.Contains("'Fixture frequency'", problems[1], StringComparison.Ordinal);
    }

    [Fact]
    public void TwoSourcesWithOneName_Fail()
    {
        JsonObject json = Fixture.Manifest();
        ((JsonObject)json["sources"]![1]!)["name"] = "Fixture words";

        Assert.Contains("two sources are named 'Fixture words'", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Fact]
    public void AManifestWithoutSources_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["sources"] = new JsonArray();

        Assert.Equal("uk.json: it lists no sources.", Assert.Single(ProblemsOf(json)));
    }

    [Theory]
    [InlineData("language")]
    [InlineData("packVersion")]
    [InlineData("script")]
    [InlineData("alphabet")]
    [InlineData("inWordChars")]
    [InlineData("minVetoFreq")]
    [InlineData("spellingVariants")]
    [InlineData("oneLetterWords")]
    [InlineData("shortWords")]
    [InlineData("sentenceStartWords")]
    [InlineData("preferredTwins")]
    [InlineData("dominantTwins")]
    [InlineData("notWords")]
    public void AMissingPackField_Fails(string field)
    {
        JsonObject json = Fixture.Manifest();
        json.Remove(field);

        Assert.Contains($"'{field}'", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Fact]
    public void EmptySpellingVariants_AreRead()
    {
        JsonObject json = Fixture.Manifest();
        json["spellingVariants"] = new JsonObject();

        Assert.Empty(SourceManifest.Parse(json.Text(), "uk.json").SpellingVariants);
    }

    [Theory]
    [InlineData("ё", "е", "'ё' is not a lower-case letter of the alphabet")]
    [InlineData("ґ", "e", "'e' is not a lower-case letter of the alphabet")]
    [InlineData("Ґ", "Г", "'Ґ' is not a lower-case letter of the alphabet")]
    [InlineData("-", "г", "'-' is not a lower-case letter of the alphabet")]
    [InlineData("ґґ", "г", "'ґґ' is not one letter")]
    [InlineData("ґ", "", "'' is not one letter")]
    [InlineData("г", "г", "'г' is its own variant")]
    public void ASpellingVariantThatIsNoLetterOfTheAlphabet_FailsTheSourceCheck(string variant, string letter, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["spellingVariants"] = new JsonObject { [variant] = letter };

        Assert.Equal($"uk.json: 'spellingVariants': {problem}.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void ShortWords_AreRead_WithTheLanguagesInTheFilesOrder()
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { ["ні"] = new JsonArray("ru", "en"), ["чи"] = new JsonArray("en"), ["і"] = new JsonArray("ru") };

        IReadOnlyDictionary<string, IReadOnlyList<string>> words = SourceManifest.Parse(json.Text(), "uk.json").ShortWords;

        Assert.Equal(3, words.Count);
        Assert.Equal(["ru", "en"], words["ні"]);
        Assert.Equal(["en"], words["чи"]);
        Assert.Equal(["ru"], words["і"]); // One letter since ADR-0081.
    }

    [Fact]
    public void AnEmptyObjectOfShortWords_IsRead()
    {
        Assert.Empty(SourceManifest.Parse(Fixture.Manifest().Text(), "uk.json").ShortWords);
    }

    [Theory]
    [InlineData("", "en", "'' is not one or two lower-case letters of the alphabet")]
    [InlineData("Н", "en", "'Н' is not one or two lower-case letters of the alphabet")]
    [InlineData("ы", "en", "'ы' is not one or two lower-case letters of the alphabet")]
    [InlineData("-", "en", "'-' is not one or two lower-case letters of the alphabet")]
    [InlineData("нів", "en", "'нів' is not one or two lower-case letters of the alphabet")]
    [InlineData("Ні", "en", "'Ні' is not one or two lower-case letters of the alphabet")]
    [InlineData("ны", "en", "'ны' is not one or two lower-case letters of the alphabet")]
    [InlineData("н-", "en", "'н-' is not one or two lower-case letters of the alphabet")]
    [InlineData("ні", "uk", "'ні' is listed for the pack's own language")]
    [InlineData("ні", "", "'ні' is listed for a blank language")]
    public void AShortWordThatBreaksARule_Fails(string word, string language, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { [word] = new JsonArray(language) };

        Assert.Equal($"uk.json: 'shortWords': {problem}.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void AShortWordWithoutALanguage_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { ["ні"] = new JsonArray() };

        Assert.Equal("uk.json: 'shortWords': 'ні' is listed for no language.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void AShortWordWithALanguageTwice_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { ["ні"] = new JsonArray("en", "en") };

        Assert.Equal("uk.json: 'shortWords': 'ні' lists 'en' twice.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void SentenceStartWordsAndNotWords_AreRead()
    {
        JsonObject json = Fixture.Manifest();
        json["sentenceStartWords"] = new JsonObject { ["ми"] = new JsonArray("en") };
        json["notWords"] = new JsonArray("кг", "см", "грн");

        SourceManifest manifest = SourceManifest.Parse(json.Text(), "uk.json");

        Assert.Equal(["en"], Assert.Single(manifest.SentenceStartWords, word => word.Key == "ми").Value);
        Assert.Equal(new HashSet<string> { "кг", "см", "грн" }, manifest.NotWords);
    }

    [Fact]
    public void ASentenceStartWordThatBreaksARuleOfTheShortWords_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["sentenceStartWords"] = new JsonObject { ["ми"] = new JsonArray("uk") };

        Assert.Equal("uk.json: 'sentenceStartWords': 'ми' is listed for the pack's own language.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void ASentenceStartWord_MayHaveMoreThanTwoLetters()
    {
        // ADR-0069.
        JsonObject json = Fixture.Manifest();
        json["sentenceStartWords"] = new JsonObject { ["був"] = new JsonArray("en") };

        Assert.Equal(["en"], Assert.Single(SourceManifest.Parse(json.Text(), "uk.json").SentenceStartWords, word => word.Key == "був").Value);
    }

    [Theory]
    [InlineData("м")]
    [InlineData("Був")]
    public void ASentenceStartWordOfOneLetterOrWithACapital_Fails(string word)
    {
        JsonObject json = Fixture.Manifest();
        json["sentenceStartWords"] = new JsonObject { [word] = new JsonArray("en") };

        Assert.Equal($"uk.json: 'sentenceStartWords': '{word}' is not two lower-case letters or more of the alphabet.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void PreferredTwins_AreRead()
    {
        JsonObject json = Fixture.Manifest();
        json["preferredTwins"] = new JsonObject { ["добрий"] = new JsonArray("en", "ru") };

        Assert.Equal(["en", "ru"], Assert.Single(SourceManifest.Parse(json.Text(), "uk.json").PreferredTwins, word => word.Key == "добрий").Value);
    }

    [Theory]
    [InlineData("ми", "en", "'ми' is not three lower-case letters or more of the alphabet")]
    [InlineData("добрый", "en", "'добрый' is not three lower-case letters or more of the alphabet")]
    [InlineData("добрий", "uk", "'добрий' is listed for the pack's own language")]
    public void APreferredTwinThatBreaksARule_Fails(string word, string language, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["preferredTwins"] = new JsonObject { [word] = new JsonArray(language) };

        Assert.Equal($"uk.json: 'preferredTwins': {problem}.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void ANotWordThatIsAPreferredTwin_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["preferredTwins"] = new JsonObject { ["грн"] = new JsonArray("en") };
        json["notWords"] = new JsonArray("грн");

        Assert.Equal("uk.json: 'notWords': 'грн' is in 'preferredTwins' too.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void DominantTwins_AreRead()
    {
        JsonObject json = Fixture.Manifest();
        json["dominantTwins"] = new JsonObject { ["мені"] = new JsonArray("ru") };

        Assert.Equal(["ru"], Assert.Single(SourceManifest.Parse(json.Text(), "uk.json").DominantTwins, word => word.Key == "мені").Value);
    }

    [Theory]
    [InlineData("ми", "ru", "'ми' is not three lower-case letters or more of the alphabet")]
    [InlineData("мені", "uk", "'мені' is listed for the pack's own language")]
    public void ADominantTwinThatBreaksARule_Fails(string word, string language, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["dominantTwins"] = new JsonObject { [word] = new JsonArray(language) };

        Assert.Equal($"uk.json: 'dominantTwins': {problem}.", Assert.Single(ProblemsOf(json)));
    }

    [Theory]
    [InlineData("preferredTwins", "uk.json: 'dominantTwins': 'грн' is in 'preferredTwins' too.")]
    [InlineData("notWords", "uk.json: 'notWords': 'грн' is in 'dominantTwins' too.")]
    public void ADominantTwinInAnotherList_Fails(string other, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["dominantTwins"] = new JsonObject { ["грн"] = new JsonArray("ru") };
        json[other] = other == "notWords" ? new JsonArray("грн") : new JsonObject { ["грн"] = new JsonArray("ru") };

        Assert.Equal(problem, Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void AWordInBothLists_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { ["ми"] = new JsonArray("en") };
        json["sentenceStartWords"] = new JsonObject { ["ми"] = new JsonArray("en") };

        Assert.Equal("uk.json: 'sentenceStartWords': 'ми' is in 'shortWords' too.", Assert.Single(ProblemsOf(json)));
    }

    [Theory]
    [InlineData("к", "'к' is not two or three lower-case letters of the alphabet")]
    [InlineData("Кг", "'Кг' is not two or three lower-case letters of the alphabet")]
    [InlineData("kg", "'kg' is not two or three lower-case letters of the alphabet")]
    [InlineData("кгсм", "'кгсм' is not two or three lower-case letters of the alphabet")]
    [InlineData("смT", "'смT' is not two or three lower-case letters of the alphabet")]
    [InlineData("см", "'см' is listed twice")]
    [InlineData("чи", "'чи' is in 'shortWords' or 'sentenceStartWords' too")]
    [InlineData("ми", "'ми' is in 'shortWords' or 'sentenceStartWords' too")]
    public void ANotWordThatBreaksARule_Fails(string word, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { ["чи"] = new JsonArray("en") };
        json["sentenceStartWords"] = new JsonObject { ["ми"] = new JsonArray("en") };
        json["notWords"] = new JsonArray("см", word);

        Assert.Equal($"uk.json: 'notWords': {problem}.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void AnEmptyListOfOneLetterWords_IsRead()
    {
        JsonObject json = Fixture.Manifest();
        json["oneLetterWords"] = new JsonArray();

        Assert.Equal("", SourceManifest.Parse(json.Text(), "uk.json").OneLetterWords);
    }

    [Theory]
    [InlineData("Я", "'Я' is not a lower-case letter of the alphabet")]
    [InlineData("z", "'z' is not a lower-case letter of the alphabet")]
    [InlineData("-", "'-' is not a lower-case letter of the alphabet")]
    [InlineData("як", "'як' is not one letter")]
    [InlineData("", "'' is not one letter")]
    public void AOneLetterWordThatIsNoLetterOfTheAlphabet_Fails(string word, string problem)
    {
        JsonObject json = Fixture.Manifest();
        json["oneLetterWords"] = new JsonArray("я", word);

        Assert.Equal($"uk.json: 'oneLetterWords': {problem}.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void AOneLetterWordListedTwice_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["oneLetterWords"] = new JsonArray("я", "в", "я");

        Assert.Equal("uk.json: 'oneLetterWords': 'я' is listed twice.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void ABaseLetterThatIsAlsoAVariant_Fails()
    {
        JsonObject json = Fixture.Manifest();
        json["spellingVariants"] = new JsonObject { ["ґ"] = "г", ["г"] = "х" };

        Assert.Equal("uk.json: 'spellingVariants': 'г' is both a variant and a base letter.", Assert.Single(ProblemsOf(json)));
    }

    [Fact]
    public void AnUnknownField_FailsSoThatATypoIsNotIgnored()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["nonComercial"] = true;

        Assert.Contains("nonComercial", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
    }

    [Fact]
    public void MalformedJson_Fails()
    {
        BuildException exception = Assert.Throws<BuildException>(() => SourceManifest.Parse("{ \"language\": ", "uk.json"));

        Assert.StartsWith("uk.json: ", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    private static IReadOnlyList<string> ProblemsOf(JsonObject json) =>
        Assert.Throws<BuildException>(() => SourceManifest.Parse(json.Text(), "uk.json")).Problems;
}
