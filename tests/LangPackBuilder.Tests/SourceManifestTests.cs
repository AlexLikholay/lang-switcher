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
        Assert.Equal(["Fixture words", "Fixture more words", "Fixture frequency"], manifest.Sources.Select(s => s.Name));
        SourceEntry words = manifest.Sources[0];
        Assert.Equal("word-list", words.Adapter);
        Assert.Equal("1.0", words.Version);
        Assert.Equal(new Uri(Fixture.WordsUrl), words.Url);
        Assert.Equal(Fixture.Sha256(Fixture.Words), words.Sha256);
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
    public void AMissingPackField_Fails(string field)
    {
        JsonObject json = Fixture.Manifest();
        json.Remove(field);

        Assert.Contains($"'{field}'", Assert.Single(ProblemsOf(json)), StringComparison.Ordinal);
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
