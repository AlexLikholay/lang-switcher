using System.Security.Cryptography;
using System.Text.Json.Nodes;
using LangPackBuilder.Tests.TestSupport;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;

namespace LangPackBuilder.Tests;

/// <summary>
/// The build pipeline of ticket 043 on the fixture pack: licence policy → fetch → expand → merge → frequency join →
/// lexicon and character-model sections → pack with the licence ledger. No network.
/// </summary>
public sealed class PackPipelineTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task TheFixturePackManifest_ListsEverySourceWithVersionLicenceAndAttribution()
    {
        string path = await BuildAsync(Fixture.Manifest(), Fixture.Handler(), "a");

        using PackReader reader = PackReader.Open(path);
        PackManifest manifest = reader.Manifest;
        Assert.Equal("uk", reader.Language);
        Assert.Equal("0.1.0", reader.PackVersion);
        Assert.Equal(
            [
                new PackSource("Fixture words", "1.0", "MPL-1.1", "Fixture words © Example authors"),
                new PackSource("Fixture more words", "2.3", "CC-BY-SA-4.0", "More words, Example"),
                new PackSource("Fixture frequency", "2018", "CC-BY-SA-4.0", "Frequency, Example"),
            ],
            manifest.Sources);
        Assert.Equal(["CC-BY-SA-4.0", "MPL-1.1"], manifest.Licenses);
        Assert.Equal("Cyrillic", manifest.Script);
        Assert.Equal("'ʼ-", manifest.InWordChars);
        Assert.Equal(1, manifest.MinVetoFreq);
        Assert.Equal(new Dictionary<char, char> { ['ґ'] = 'г' }, manifest.SpellingVariants);
        Assert.Empty(manifest.ShortWords);
    }

    [Fact]
    public async Task AListedShortWord_IsCarriedByThePackManifest()
    {
        byte[] words = "ні\nдякую\n"u8.ToArray();
        JsonObject json = WithWords(Fixture.Manifest(), words);
        json["shortWords"] = new JsonObject { ["ні"] = new JsonArray("en", "ru") };

        string path = await BuildAsync(json, Fixture.Handler().Serve(Fixture.MoreWordsUrl, words), "a");

        using PackReader reader = PackReader.Open(path);
        Assert.Equal(["en", "ru"], Assert.Single(reader.Manifest.ShortWords, word => word.Key == "ні").Value);
        Assert.Single(reader.Manifest.ShortWords);
    }

    [Fact]
    public async Task AListedShortWordTheSourcesHoldOnlyInAnotherCase_IsAddedInLowerCase_WithThatFormsClass()
    {
        // ADR-0049: the en lexicon holds only `OK`; `ok` is listed. Here `НІ` alone, and the corpus counts `ні` 1000 times.
        byte[] words = "НІ\nдякую\n"u8.ToArray();
        JsonObject json = WithWords(Fixture.Manifest(), words);
        json["shortWords"] = new JsonObject { ["ні"] = new JsonArray("en") };
        byte[] frequency = "ні 1000\nдякую 1000\n"u8.ToArray();
        ((JsonObject)json["sources"]![2]!)["sha256"] = Fixture.Sha256(frequency);
        FakeHttpHandler handler = Fixture.Handler().Serve(Fixture.MoreWordsUrl, words).Serve(Fixture.FrequencyUrl, frequency);

        string path = await BuildAsync(json, handler, "a");

        using PackReader reader = PackReader.Open(path);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        Assert.Equal(ClassOf(lexicon, "НІ"), ClassOf(lexicon, "ні"));
        Assert.True(ClassOf(lexicon, "ні") > 0);
    }

    [Fact]
    public async Task ANotWord_IsInTheLexiconInNoCase_AndASentenceStartWordIsCarriedByThePackManifest()
    {
        byte[] words = "ми\nкг\nКг\nКГ\nдякую\n"u8.ToArray();
        JsonObject json = WithWords(Fixture.Manifest(), words);
        json["sentenceStartWords"] = new JsonObject { ["ми"] = new JsonArray("en") };
        json["notWords"] = new JsonArray("кг");

        string path = await BuildAsync(json, Fixture.Handler().Serve(Fixture.MoreWordsUrl, words), "a");

        using PackReader reader = PackReader.Open(path);
        Assert.Equal(["en"], Assert.Single(reader.Manifest.SentenceStartWords, word => word.Key == "ми").Value);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        Assert.True(lexicon.TryGetFrequency("ми", out _));
        Assert.All(["кг", "Кг", "КГ"], (string form) => Assert.False(lexicon.TryGetFrequency(form, out _)));
    }

    [Fact]
    public async Task APreferredTwin_IsCarriedByThePackManifest_AndOneTheSourcesLackStopsTheBuild()
    {
        JsonObject json = Fixture.Manifest();
        json["preferredTwins"] = new JsonObject { ["дякую"] = new JsonArray("en", "ru") };

        using (PackReader reader = PackReader.Open(await BuildAsync(json, Fixture.Handler(), "a")))
        {
            Assert.Equal(["en", "ru"], Assert.Single(reader.Manifest.PreferredTwins, word => word.Key == "дякую").Value);
        }

        json["preferredTwins"] = new JsonObject { ["добрий"] = new JsonArray("en") };
        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, Fixture.Handler(), "b"));

        Assert.Equal("uk.json: 'preferredTwins': 'добрий' is no form of the lexicon in any case.", Assert.Single(exception.Problems));
    }

    [Fact]
    public async Task ADominantTwin_IsCarriedByThePackManifest_AndOneTheSourcesLackStopsTheBuild()
    {
        JsonObject json = Fixture.Manifest();
        json["dominantTwins"] = new JsonObject { ["дякую"] = new JsonArray("ru") };

        using (PackReader reader = PackReader.Open(await BuildAsync(json, Fixture.Handler(), "a")))
        {
            Assert.Equal(["ru"], Assert.Single(reader.Manifest.DominantTwins, word => word.Key == "дякую").Value);
        }

        json["dominantTwins"] = new JsonObject { ["добрий"] = new JsonArray("ru") };
        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, Fixture.Handler(), "b"));

        Assert.Equal("uk.json: 'dominantTwins': 'добрий' is no form of the lexicon in any case.", Assert.Single(exception.Problems));
    }

    [Fact]
    public async Task ASentenceStartWordTheSourcesLack_StopsTheBuild()
    {
        JsonObject json = Fixture.Manifest();
        json["sentenceStartWords"] = new JsonObject { ["ми"] = new JsonArray("en") };

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, Fixture.Handler(), "a"));

        Assert.Equal("uk.json: 'sentenceStartWords': 'ми' is no form of the lexicon in any case.", Assert.Single(exception.Problems));
    }

    [Fact]
    public async Task AListedShortWordTheSourcesLack_StopsTheBuildAndWritesNoPack()
    {
        JsonObject json = Fixture.Manifest();
        json["shortWords"] = new JsonObject { ["ні"] = new JsonArray("en") };

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, Fixture.Handler(), "a"));

        Assert.Equal("uk.json: 'shortWords': 'ні' is no form of the lexicon in any case.", Assert.Single(exception.Problems));
        Assert.False(File.Exists(_directory.Combine("a", "out", "uk.lspack")));
    }

    private static JsonObject WithWords(JsonObject json, byte[] words)
    {
        ((JsonObject)json["sources"]![1]!)["sha256"] = Fixture.Sha256(words);
        return json;
    }

    [Fact]
    public async Task TheFixturePackLexicon_HoldsTheMergedCanonicalFormsWithTheirClasses()
    {
        string path = await BuildAsync(Fixture.Manifest(), Fixture.Handler(), "a");

        using PackReader reader = PackReader.Open(path);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        // 1,347 corpus tokens: 1000 of them are 1000·2³⁰/1347 ≈ 2^29.6 per 2³⁰ (ticket 045's scale).
        Assert.Equal(30, ClassOf(lexicon, "дякую"));
        Assert.Equal(28, ClassOf(lexicon, "привіт"));
        Assert.Equal(25, ClassOf(lexicon, "п'ять"));
        Assert.Equal(0, ClassOf(lexicon, "люблю"));
        Assert.Equal(0, ClassOf(lexicon, "Київ"));
        Assert.False(lexicon.TryGetFrequency("щось", out _));
        Assert.Equal(25, ClassOf(lexicon, "п’ять"));
        Assert.Equal(25, ClassOf(lexicon, "пʼять"));
    }

    [Fact]
    public async Task TheFixturePackCharacterModel_IsReadable()
    {
        string path = await BuildAsync(Fixture.Manifest(), Fixture.Handler(), "a");

        using PackReader reader = PackReader.Open(path);
        Assert.True(reader.TryGetSection(PackSectionType.CharModel, out ReadOnlyMemory<byte> section));
        ICharModel model = CharModelSection.Read(section);
        Assert.True(model.LogProb("дякую") > model.LogProb("юкядю"));
    }

    [Fact]
    public async Task TwoBuildsFromTheSameInputs_AreByteIdentical()
    {
        string first = await BuildAsync(Fixture.Manifest(), Fixture.Handler(), "a");
        string second = await BuildAsync(Fixture.Manifest(), Fixture.Handler(), "b");

        Assert.Equal(
            SHA256.HashData(await File.ReadAllBytesAsync(first, TestContext.Current.CancellationToken)),
            SHA256.HashData(await File.ReadAllBytesAsync(second, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task ASourceThatFailsThePolicy_StopsTheBuildBeforeAnythingIsDownloaded()
    {
        JsonObject json = Fixture.Manifest();
        ((JsonObject)json["sources"]![2]!)["license"] = "CC-BY-NC-SA-4.0";
        FakeHttpHandler handler = Fixture.Handler();

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, handler, "a"));

        Assert.Contains("non-commercial", Assert.Single(exception.Problems), StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
        Assert.False(File.Exists(_directory.Combine("a", "out", "uk.lspack")));
    }

    [Fact]
    public async Task ASourceWithAnUnknownAdapter_StopsTheBuildBeforeAnythingIsDownloaded()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["adapter"] = "vesum";
        FakeHttpHandler handler = Fixture.Handler();

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, handler, "a"));

        Assert.Contains("no adapter is named 'vesum'", Assert.Single(exception.Problems), StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task AChecksumMismatch_StopsTheBuildAndWritesNoPack()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["sha256"] = Fixture.Sha256(Fixture.Frequency);

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, Fixture.Handler(), "a"));

        Assert.Contains("checksum mismatch", Assert.Single(exception.Problems), StringComparison.Ordinal);
        Assert.False(File.Exists(_directory.Combine("a", "out", "uk.lspack")));
    }

    [Fact]
    public async Task AFormTheLexiconRejects_StopsTheBuildWithTheSourcesMessage()
    {
        // The merge normalisation drops every form outside the alphabet, so only an alphabet that allows U+0000 lets one through;
        // a form of one letter would be dropped too, unless listed (ADR-0047), so U+0000 stands between two letters.
        FakeHttpHandler handler = Fixture.Handler().Serve(Fixture.MoreWordsUrl, "дякую\nя\u0000я\n"u8.ToArray());
        JsonObject json = Fixture.Manifest();
        json["alphabet"] = json["alphabet"]!.GetValue<string>() + "\u0000";
        ((JsonObject)json["sources"]![1]!)["sha256"] = Fixture.Sha256("дякую\nя\u0000я\n"u8.ToArray());

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, handler, "a"));

        Assert.StartsWith("the lexicon cannot be built: ", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFixtureBuild_ReportsItsStats()
    {
        string output = _directory.Combine("a", "out", "uk.lspack");
        SourceManifest manifest = SourceManifest.Parse(Fixture.Manifest().Text(), "uk.json");
        SourceCache cache = SourceCache.Online(_directory.Combine("a", "cache"), new HttpClient(Fixture.Handler()));

        PackStats stats = await PackPipeline.Default.BuildAsync(manifest, "uk.json", cache, output, TestContext.Current.CancellationToken);

        // Forms привіт, дякую, п'ять, люблю, Київ; corpus дякую 1000, привіт 300, п'ять 40, щось 7.
        Assert.Equal(new PackStats(5, 0, 0, 0, 3, 1347, 4, 4, 3, 1340), stats);
    }

    [Fact]
    public async Task ARussianBuild_DropsFormsOutsideTheAlphabet_AddsYeSpellings_AndJoinsOnTheKey()
    {
        byte[] words = "ещё\nМосква\nсоц.-дем.\nкое-что\n"u8.ToArray();
        byte[] frequency = "еще 30\nещё 10\nмосква 5\nxyz 55\n"u8.ToArray();
        FakeHttpHandler handler = new FakeHttpHandler().Serve("https://example.org/ru/words.txt", words).Serve("https://example.org/ru/frequency.txt", frequency);
        JsonObject json = new()
        {
            ["language"] = "ru",
            ["packVersion"] = "0.1.0",
            ["script"] = "Cyrillic",
            ["alphabet"] = "абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ",
            ["inWordChars"] = "-",
            ["minVetoFreq"] = 0,
            ["spellingVariants"] = new JsonObject { ["ё"] = "е" },
            ["oneLetterWords"] = new JsonArray("а", "в", "и", "к", "о", "с", "у", "я"),
            ["shortWords"] = new JsonObject(),
            ["sentenceStartWords"] = new JsonObject(),
            ["preferredTwins"] = new JsonObject(),
            ["dominantTwins"] = new JsonObject(),
            ["notWords"] = new JsonArray(),
            ["sources"] = new JsonArray(
                Fixture.Source("Words", "word-list", "1", "https://example.org/ru/words.txt", Fixture.Sha256(words), "BSD-3-Clause", "Words"),
                Fixture.Source("Frequency", "frequency-list", "1", "https://example.org/ru/frequency.txt", Fixture.Sha256(frequency), "CC-BY-SA-4.0", "Frequency")),
        };
        string output = _directory.Combine("ru", "out", "ru.lspack");
        SourceCache cache = SourceCache.Online(_directory.Combine("ru", "cache"), new HttpClient(handler));

        PackStats stats = await PackPipeline.Default.BuildAsync(SourceManifest.Parse(json.Text(), "ru.json"), "ru.json", cache, output, TestContext.Current.CancellationToken);

        Assert.Equal(new PackStats(4, 1, 1, 0, 3, 100, 3, 3, 2, 45), stats);
        using PackReader reader = PackReader.Open(output);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        Assert.Equal(29, ClassOf(lexicon, "ещё"));
        Assert.Equal(29, ClassOf(lexicon, "еще"));
        Assert.Equal(26, ClassOf(lexicon, "Москва"));
        Assert.False(lexicon.TryGetFrequency("москва", out _));
        Assert.False(lexicon.TryGetFrequency("МОСКВА", out _));
        Assert.Equal(0, ClassOf(lexicon, "кое-что"));
        Assert.False(lexicon.TryGetFrequency("соц.-дем.", out _));
    }

    [Fact]
    public async Task AUkrainianBuild_AddsTheGSpellingOfEveryGheForm_AndJoinsTheirCounts()
    {
        byte[] words = "ґудзик\nҐанок\nґрати\nграти\n"u8.ToArray();
        byte[] frequency = "ґудзик 5\nгудзик 3\nґанок 2\nграти 50\nґрати 10\n"u8.ToArray();
        JsonObject json = Fixture.Manifest();
        json["sources"] = new JsonArray(
            Fixture.Source("Words", "word-list", "1", Fixture.WordsUrl, Fixture.Sha256(words), "MPL-1.1", "Words"),
            Fixture.Source("Frequency", "frequency-list", "1", Fixture.FrequencyUrl, Fixture.Sha256(frequency), "CC-BY-SA-4.0", "Frequency"));
        FakeHttpHandler handler = new FakeHttpHandler().Serve(Fixture.WordsUrl, words).Serve(Fixture.FrequencyUrl, frequency);
        string output = _directory.Combine("uk", "out", "uk.lspack");
        SourceCache cache = SourceCache.Online(_directory.Combine("uk", "cache"), new HttpClient(handler));

        PackStats stats = await PackPipeline.Default.BuildAsync(SourceManifest.Parse(json.Text(), "uk.json"), "uk.json", cache, output, TestContext.Current.CancellationToken);

        // гудзик and Ганок are added; грати, the folded spelling of ґрати, was a form already.
        Assert.Equal(new PackStats(6, 0, 2, 1, 6, 70, 3, 3, 3, 70), stats);
        using PackReader reader = PackReader.Open(output);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        // 8 of 70 tokens ≈ 2^26.9 per 2³⁰; 60 of 70 ≈ 2^29.8; 2 of 70 ≈ 2^24.9.
        Assert.Equal(27, ClassOf(lexicon, "ґудзик"));
        Assert.Equal(27, ClassOf(lexicon, "гудзик"));
        Assert.Equal(25, ClassOf(lexicon, "Ґанок"));
        Assert.Equal(25, ClassOf(lexicon, "Ганок"));
        Assert.False(lexicon.TryGetFrequency("ганок", out _));
        Assert.Equal(30, ClassOf(lexicon, "ґрати"));
        Assert.Equal(30, ClassOf(lexicon, "грати"));
    }

    [Fact]
    public async Task ABuild_DropsTheOneLetterFormsTheManifestListsNot_AndCountsThemAsDropped()
    {
        // ADR-0047: Hunspell lists the letters' names as words; only the one-letter words of the manifest stay.
        byte[] words = "я\nЯ\nм\nТ\nдякую\n"u8.ToArray();
        byte[] frequency = "я 10\nм 5\nдякую 50\n"u8.ToArray();
        JsonObject json = Fixture.Manifest();
        json["sources"] = new JsonArray(
            Fixture.Source("Words", "word-list", "1", Fixture.WordsUrl, Fixture.Sha256(words), "MPL-1.1", "Words"),
            Fixture.Source("Frequency", "frequency-list", "1", Fixture.FrequencyUrl, Fixture.Sha256(frequency), "CC-BY-SA-4.0", "Frequency"));
        FakeHttpHandler handler = new FakeHttpHandler().Serve(Fixture.WordsUrl, words).Serve(Fixture.FrequencyUrl, frequency);
        string output = _directory.Combine("one-letter", "out", "uk.lspack");
        SourceCache cache = SourceCache.Online(_directory.Combine("one-letter", "cache"), new HttpClient(handler));

        PackStats stats = await PackPipeline.Default.BuildAsync(SourceManifest.Parse(json.Text(), "uk.json"), "uk.json", cache, output, TestContext.Current.CancellationToken);

        Assert.Equal(3, stats.Forms);
        Assert.Equal(2, stats.DroppedForms);
        using PackReader reader = PackReader.Open(output);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        Assert.True(lexicon.TryGetFrequency("я", out _));
        Assert.True(lexicon.TryGetFrequency("Я", out _));
        Assert.True(lexicon.TryGetFrequency("дякую", out _));
        Assert.False(lexicon.TryGetFrequency("м", out _));
        Assert.False(lexicon.TryGetFrequency("т", out _));
        Assert.False(lexicon.TryGetFrequency("Т", out _));
    }

    private static byte ClassOf(ILexicon lexicon, string word)
    {
        Assert.True(lexicon.TryGetFrequency(word, out byte frequencyClass), word);
        return frequencyClass;
    }

    /// <summary>Builds the pack into <c>run/out/uk.lspack</c>, with the cache in <c>run/cache</c>.</summary>
    private async Task<string> BuildAsync(JsonObject json, FakeHttpHandler handler, string run)
    {
        SourceManifest manifest = SourceManifest.Parse(json.Text(), "uk.json");
        string output = _directory.Combine(run, "out", "uk.lspack");
        SourceCache cache = SourceCache.Online(_directory.Combine(run, "cache"), new HttpClient(handler));

        await PackPipeline.Default.BuildAsync(manifest, "uk.json", cache, output, TestContext.Current.CancellationToken);
        return output;
    }
}
