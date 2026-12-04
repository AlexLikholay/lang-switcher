using System.Text.Json.Nodes;
using LangPackBuilder.Tests.TestSupport;
using LangSwitcher.LanguagePacks;

namespace LangPackBuilder.Tests;

/// <summary>
/// The command line of ticket 043: <c>build --lang --sources --out [--cache] [--offline]</c> and <c>check --sources</c>.
/// Exit codes: 0 done, 1 the build or check failed (problems on standard error), 2 usage.
/// </summary>
public sealed class CliTests : IDisposable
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

    [Fact]
    public async Task Build_WritesThePackNamedAfterItsLanguage()
    {
        string sources = WriteManifest("uk.json", Fixture.Manifest());

        int exitCode = await RunAsync(Fixture.Handler(), "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache);

        Assert.Equal(0, exitCode);
        Assert.Equal("", _error.ToString());
        using PackReader reader = PackReader.Open(Path.Combine(Out, "uk.lspack"));
        Assert.Equal(3, reader.Manifest.Sources.Count);
        Assert.Contains("uk.lspack", _output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Ticket 046: the attribution text of the pack for About (096), next to the pack.</summary>
    [Fact]
    public async Task Build_WritesTheAttributionText_NextToThePack()
    {
        string sources = WriteManifest("uk.json", Fixture.Manifest());

        Assert.Equal(0, await RunAsync(Fixture.Handler(), "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache));

        string text = await File.ReadAllTextAsync(Path.Combine(Out, "uk.attribution.txt"), TestContext.Current.CancellationToken);
        using PackReader reader = PackReader.Open(Path.Combine(Out, "uk.lspack"));
        Assert.Equal(PackAttribution.Text(reader.Manifest), text);
    }

    [Fact]
    public async Task Build_PrintsTheStatsReport_WithTheClassOfEachSpotWord()
    {
        string sources = WriteManifest("uk.json", Fixture.Manifest());

        int exitCode = await RunAsync(Fixture.Handler(), "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache, "--spot", "дякую, пʼять,Привіт,щось");

        Assert.Equal(0, exitCode);
        string report = _output.ToString();
        Assert.Contains("### uk", report, StringComparison.Ordinal);
        Assert.Contains("| Word forms | 5 |", report, StringComparison.Ordinal);
        Assert.Contains("| Forms with a corpus count | 3 (60.0 %) |", report, StringComparison.Ordinal);
        Assert.Contains("| Top 4 entries in the lexicon | 3 (75.0 %) |", report, StringComparison.Ordinal);
        Assert.Contains("| дякую | 30 |", report, StringComparison.Ordinal);
        Assert.Contains("| пʼять | 25 |", report, StringComparison.Ordinal);
        Assert.Contains("| Привіт | 28 |", report, StringComparison.Ordinal);
        Assert.Contains("| щось | absent |", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BuildOffline_UsesTheCacheOnly()
    {
        string sources = WriteManifest("uk.json", Fixture.Manifest());
        Assert.Equal(0, await RunAsync(Fixture.Handler(), "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache));
        FakeHttpHandler handler = Fixture.Handler();

        int exitCode = await RunAsync(handler, "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache, "--offline");

        Assert.Equal(0, exitCode);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task BuildOfflineWithAnEmptyCache_Fails()
    {
        string sources = WriteManifest("uk.json", Fixture.Manifest());

        int exitCode = await RunAsync(Fixture.Handler(), "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache, "--offline");

        Assert.Equal(1, exitCode);
        Assert.Contains("not in the source cache", _error.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Out, "uk.lspack")));
    }

    [Fact]
    public async Task Build_FailsWhenTheLanguageIsNotTheManifests()
    {
        string sources = WriteManifest("uk.json", Fixture.Manifest());

        int exitCode = await RunAsync(Fixture.Handler(), "build", "--lang", "ru", "--sources", sources, "--out", Out, "--cache", Cache);

        Assert.Equal(1, exitCode);
        Assert.Contains("is for 'uk', not 'ru'", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Build_ReportsAPolicyFailureOnStandardError()
    {
        JsonObject json = Fixture.Manifest();
        json.FirstSource()["nonCommercial"] = true;
        string sources = WriteManifest("uk.json", json);

        int exitCode = await RunAsync(Fixture.Handler(), "build", "--lang", "uk", "--sources", sources, "--out", Out, "--cache", Cache);

        Assert.Equal(1, exitCode);
        Assert.Contains("source 'Fixture words': its terms are non-commercial (NC)", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_PassesOnGoodManifestsAndNeverDownloads()
    {
        WriteManifest("uk.json", Fixture.Manifest());
        WriteManifest("en.json", Fixture.Manifest());
        File.WriteAllText(_directory.Combine("README.md"), "not a manifest");
        FakeHttpHandler handler = Fixture.Handler();

        int exitCode = await RunAsync(handler, "check", "--sources", _directory.Path);

        Assert.Equal(0, exitCode);
        Assert.Empty(handler.Requests);
        Assert.Contains("2 source manifests pass the licence policy", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_FailsOnABadSourceEntryInAnyManifest()
    {
        WriteManifest("en.json", Fixture.Manifest());
        JsonObject bad = Fixture.Manifest();
        bad.FirstSource()["license"] = "CC-BY-NC-4.0";
        string badPath = WriteManifest("uk.json", bad);

        int exitCode = await RunAsync(Fixture.Handler(), "check", "--sources", _directory.Path);

        Assert.Equal(1, exitCode);
        Assert.Contains($"{badPath}: source 'Fixture words': its licence CC-BY-NC-4.0 carries non-commercial (NC) terms", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_FailsOnAnUnknownAdapter()
    {
        JsonObject bad = Fixture.Manifest();
        bad.FirstSource()["adapter"] = "nope";
        WriteManifest("uk.json", bad);

        Assert.Equal(1, await RunAsync(Fixture.Handler(), "check", "--sources", _directory.Path));
        Assert.Contains("no adapter is named 'nope'", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_FailsOnAMissingDirectory()
    {
        Assert.Equal(1, await RunAsync(Fixture.Handler(), "check", "--sources", _directory.Combine("missing")));
        Assert.Contains("no such directory", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expand_WritesTheFormsOfAHunspellDictionaryOnePerLineAndReportsTheCounts()
    {
        string aff = _directory.Combine("uk_UA.aff");
        string dic = _directory.Combine("uk_UA.dic");
        string forms = _directory.Combine("forms.txt");
        File.WriteAllText(aff, "SET UTF-8\nTRY абв\nSFX A Y 1\nSFX A ити лю бити\n");
        File.WriteAllText(dic, "2\nлюбити/A\nпривіт\n");

        int exitCode = await RunAsync(Fixture.Handler(), "expand", "--aff", aff, "--dic", dic, "--out", forms);

        Assert.Equal(0, exitCode);
        Assert.Equal("", _error.ToString());
        Assert.Equal(["любити", "люблю", "привіт"], File.ReadAllLines(forms).Order(StringComparer.Ordinal));
        Assert.Equal("Wrote 3 forms (repeats included). Directives without effect on word forms: TRY.", _output.ToString().Trim());
    }

    [Fact]
    public async Task Expand_ReportsAnUnsupportedDirective()
    {
        string aff = _directory.Combine("uk_UA.aff");
        string dic = _directory.Combine("uk_UA.dic");
        File.WriteAllText(aff, "SET UTF-8\nAF 1\n");
        File.WriteAllText(dic, "1\nпривіт\n");

        Assert.Equal(1, await RunAsync(Fixture.Handler(), "expand", "--aff", aff, "--dic", dic, "--out", _directory.Combine("forms.txt")));
        Assert.Contains($"{aff}, line 2: the directive AF is not supported", _error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("frobnicate")]
    [InlineData("expand", "--aff", "uk.aff", "--dic", "uk.dic")]
    [InlineData("build", "--lang", "uk")]
    [InlineData("build", "--lang", "uk", "--sources", "uk.json", "--out")]
    [InlineData("build", "--lang", "uk", "--sources", "uk.json", "--out", "o", "--colour", "red")]
    [InlineData("check")]
    public async Task AUsageError_ExitsWith2AndPrintsTheUsage(params string[] args)
    {
        Assert.Equal(2, await RunAsync(Fixture.Handler(), args));
        Assert.Contains("Usage:", _error.ToString(), StringComparison.Ordinal);
    }

    private string Out => _directory.Combine("out");

    private string Cache => _directory.Combine("cache");

    private string WriteManifest(string name, JsonObject json)
    {
        string path = _directory.Combine(name);
        File.WriteAllText(path, json.Text());
        return path;
    }

    private Task<int> RunAsync(FakeHttpHandler handler, params string[] args) => Cli.RunAsync(args, _output, _error, handler);
}
