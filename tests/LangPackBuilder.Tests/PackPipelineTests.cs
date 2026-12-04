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
    }

    [Fact]
    public async Task TheFixturePackLexicon_HoldsTheMergedCanonicalFormsWithTheirClasses()
    {
        string path = await BuildAsync(Fixture.Manifest(), Fixture.Handler(), "a");

        using PackReader reader = PackReader.Open(path);
        Assert.True(reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> section));
        ILexicon lexicon = LexiconSection.Read(section);
        Assert.Equal(10, ClassOf(lexicon, "дякую"));
        Assert.Equal(9, ClassOf(lexicon, "привіт"));
        Assert.Equal(6, ClassOf(lexicon, "п'ять"));
        Assert.Equal(0, ClassOf(lexicon, "люблю"));
        Assert.Equal(0, ClassOf(lexicon, "Київ"));
        Assert.False(lexicon.TryGetFrequency("щось", out _));
        Assert.Equal(6, ClassOf(lexicon, "п’ять"));
        Assert.Equal(6, ClassOf(lexicon, "пʼять"));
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
        json.FirstSource()["adapter"] = "opencorpora";
        FakeHttpHandler handler = Fixture.Handler();

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, handler, "a"));

        Assert.Contains("no adapter is named 'opencorpora'", Assert.Single(exception.Problems), StringComparison.Ordinal);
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
        FakeHttpHandler handler = Fixture.Handler().Serve(Fixture.MoreWordsUrl, "дякую\n\u0000\n"u8.ToArray());
        JsonObject json = Fixture.Manifest();
        ((JsonObject)json["sources"]![1]!)["sha256"] = Fixture.Sha256("дякую\n\u0000\n"u8.ToArray());

        BuildException exception = await Assert.ThrowsAsync<BuildException>(() => BuildAsync(json, handler, "a"));

        Assert.StartsWith("the lexicon cannot be built: ", Assert.Single(exception.Problems), StringComparison.Ordinal);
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
