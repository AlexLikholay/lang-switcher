using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using LangPackBuilder.Tests.TestSupport;
using LangSwitcher.LanguagePacks;

namespace LangPackBuilder.Tests;

/// <summary>
/// Ticket 046: <c>report --packs &lt;dir&gt; --spot &lt;file.json&gt; --out &lt;file.md&gt;</c> loads every pack of a
/// directory through the app's provider (<see cref="PackLexiconProvider"/> with the real section readers), looks up the
/// spot words of its language there, and writes the validation report: sizes, forms, load time, memory, licences. A
/// pack the provider rejects, a spot word it does not find, a pack without a spot list or a spot list without a pack
/// fails the command (exit 1), each problem on standard error.
/// </summary>
public sealed class PackReportTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public void Dispose()
    {
        _directory.Dispose();
        _output.Dispose();
        _error.Dispose();
    }

    private string Out => _directory.Combine("packs");

    private string ReportPath => _directory.Combine("README.md");

    [Fact]
    public async Task TheReport_OfABuiltPack_GivesItsHashSizesFormsLicencesAndSpotClasses()
    {
        await BuildFixturePackAsync();
        string spot = WriteSpot(new JsonObject { ["uk"] = new JsonArray("дякую", "Привіт", "пʼять") });

        int exitCode = await RunAsync("report", "--packs", Out, "--spot", spot, "--out", ReportPath);

        Assert.Equal("", _error.ToString());
        Assert.Equal(0, exitCode);
        string report = await File.ReadAllTextAsync(ReportPath, TestContext.Current.CancellationToken);
        string pack = Path.Combine(Out, "uk.lspack");
        Assert.Contains(Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(pack, TestContext.Current.CancellationToken))), report, StringComparison.Ordinal);
        using (PackReader reader = PackReader.Open(pack))
        {
            Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"| uk | 0.1.0 | {new FileInfo(pack).Length:N0} | 5 |"), report, StringComparison.Ordinal);
            PackSectionEntry lexicon = reader.Sections.Single(section => section.Type == PackSectionType.Lexicon);
            Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"| {lexicon.Length:N0} |"), report, StringComparison.Ordinal);
        }

        Assert.Contains("| uk | дякую | 30 |", report, StringComparison.Ordinal);
        Assert.Contains("| uk | Привіт | 28 |", report, StringComparison.Ordinal);
        Assert.Contains("| uk | пʼять | 25 |", report, StringComparison.Ordinal);
        Assert.Contains("MPL-1.1", report, StringComparison.Ordinal);
        Assert.Contains("CC-BY-SA-4.0", report, StringComparison.Ordinal);
        Assert.Contains("Fixture words © Example authors", report, StringComparison.Ordinal);
        Assert.DoesNotContain("R12", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASpotWordThePackLacks_FailsTheReport()
    {
        await BuildFixturePackAsync();
        string spot = WriteSpot(new JsonObject { ["uk"] = new JsonArray("дякую", "щось") });

        int exitCode = await RunAsync("report", "--packs", Out, "--spot", spot, "--out", ReportPath);

        Assert.Equal(1, exitCode);
        Assert.Contains("uk: the spot word 'щось' is not in the pack.", _error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("дякую", _error.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(ReportPath));
    }

    [Fact]
    public async Task APackTheProviderRejects_FailsTheReport_WithTheRejection()
    {
        await BuildFixturePackAsync();
        string pack = Path.Combine(Out, "uk.lspack");
        byte[] bytes = await File.ReadAllBytesAsync(pack, TestContext.Current.CancellationToken);
        bytes[^1] ^= 0x01;
        await File.WriteAllBytesAsync(pack, bytes, TestContext.Current.CancellationToken);
        string spot = WriteSpot(new JsonObject { ["uk"] = new JsonArray("дякую") });

        int exitCode = await RunAsync("report", "--packs", Out, "--spot", spot, "--out", ReportPath);

        Assert.Equal(1, exitCode);
        Assert.Contains($"uk: the provider rejected the pack ({PackRejection.ChecksumMismatch}).", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APackWithoutASpotList_AndASpotListWithoutAPack_FailTheReport()
    {
        await BuildFixturePackAsync();
        string spot = WriteSpot(new JsonObject { ["ru"] = new JsonArray("привет") });

        int exitCode = await RunAsync("report", "--packs", Out, "--spot", spot, "--out", ReportPath);

        Assert.Equal(1, exitCode);
        Assert.Contains("uk: no spot words for this pack", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains("ru: spot words but no pack", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADirectoryWithoutPacks_FailsTheReport()
    {
        Directory.CreateDirectory(Out);
        string spot = WriteSpot([]);

        Assert.Equal(1, await RunAsync("report", "--packs", Out, "--spot", spot, "--out", ReportPath));
        Assert.Contains("no packs", _error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[\"дякую\"]")]
    [InlineData("{\"uk\": []}")]
    [InlineData("{\"uk\": [\"\"]}")]
    [InlineData("{\"uk\": \"дякую\"}")]
    public async Task AMalformedSpotFile_FailsTheReport(string json)
    {
        await BuildFixturePackAsync();
        string spot = _directory.Combine("spot.json");
        await File.WriteAllTextAsync(spot, json, TestContext.Current.CancellationToken);

        Assert.Equal(1, await RunAsync("report", "--packs", Out, "--spot", spot, "--out", ReportPath));
        Assert.Contains(spot, _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheReportCommand_WithoutItsOptions_IsAUsageError() =>
        Assert.Equal(2, await RunAsync("report", "--packs", Out));

    [Fact]
    public void ASectionOverTwentyMegabytes_IsFlaggedForR12()
    {
        string report = PackReport.Markdown([Measurement("ru", lexiconBytes: 20_000_001, charModelBytes: 1_000_000, "CC-BY-SA-4.0")], "test host");

        Assert.Contains("R12", report, StringComparison.Ordinal);
        Assert.Contains("ru: the lexicon section is over 20 MB", report, StringComparison.Ordinal);
    }

    [Fact]
    public void ACharacterModelOverTwentyMegabytes_IsFlaggedForR12()
    {
        string report = PackReport.Markdown([Measurement("uk", lexiconBytes: 1_000_000, charModelBytes: 20_000_001, "MPL-1.1")], "test host");

        Assert.Contains("uk: the character-model section is over 20 MB", report, StringComparison.Ordinal);
    }

    [Fact]
    public void ALicenceAwaitingItsLegalCheck_IsMarkedInTheReport()
    {
        string report = PackReport.Markdown([Measurement("ru", 1_000, 1_000, "LicenseRef-Lebedev"), Measurement("en", 1_000, 1_000, "LicenseRef-SCOWL")], "test host");

        Assert.Contains("LicenseRef-Lebedev (pending legal check, human task H5)", report, StringComparison.Ordinal);
        Assert.DoesNotContain("LicenseRef-SCOWL (pending", report, StringComparison.Ordinal);
    }

    /// <summary>Linux: the resident memory of a pack's mapping, the sum of the <c>Rss</c> of its file's mappings in <c>/proc/self/smaps</c>.</summary>
    [Fact]
    public void TheResidentBytesOfAMapping_AreTheRssOfTheFilesMappings()
    {
        string[] smaps =
        [
            "7f0000000000-7f0000a00000 r--s 00000000 08:01 123 /packs/uk.lspack",
            "Size:              10240 kB",
            "Rss:               10100 kB",
            "Pss:               10100 kB",
            "7f0000a00000-7f0000a01000 r--s 00000000 08:01 124 /packs/uk.lspack.old",
            "Rss:                   4 kB",
            "7f0000b00000-7f0000b01000 rw-p 00000000 00:00 0 ",
            "Rss:                   8 kB",
            "7f0000c00000-7f0000c01000 r--s 00000000 08:01 123 /packs/uk.lspack",
            "Rss:                   4 kB",
        ];

        Assert.Equal((10100 + 4) * 1024L, PackReport.ResidentBytes(smaps, "/packs/uk.lspack"));
    }

    [Fact]
    public void TheMarkdown_NamesTheHostItWasMeasuredOn() =>
        Assert.Contains("test host", PackReport.Markdown([Measurement("en", 1_000, 1_000, "MIT")], "test host"), StringComparison.Ordinal);

    private static PackMeasurement Measurement(string language, long lexiconBytes, long charModelBytes, string license) => new(
        language,
        "0.1.0",
        lexiconBytes + charModelBytes + 4_096,
        new string('0', 64),
        lexiconBytes,
        charModelBytes,
        Forms: 1_000,
        LoadMilliseconds: 1.5,
        MappedBytes: lexiconBytes + charModelBytes,
        ManagedBytes: 10_000,
        [new PackSource("Source", "1.0", license, "Attribution")],
        [license],
        [new SpotClass("word", 10)]);

    private async Task BuildFixturePackAsync()
    {
        string sources = _directory.Combine("uk.json");
        await File.WriteAllTextAsync(sources, Fixture.Manifest().Text(), TestContext.Current.CancellationToken);
        Assert.Equal(0, await RunAsync("build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", _directory.Combine("cache")));
        _output.GetStringBuilder().Clear();
    }

    private string WriteSpot(JsonObject json)
    {
        string path = _directory.Combine("spot.json");
        File.WriteAllText(path, json.ToJsonString());
        return path;
    }

    private Task<int> RunAsync(params string[] args) => Cli.RunAsync(args, _output, _error, Fixture.Handler());
}
