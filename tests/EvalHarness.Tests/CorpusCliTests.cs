using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace EvalHarness.Tests;

/// <summary>The corpus commands (ticket 051): <c>check</c>, <c>fetch</c> and <c>stats</c>, on a fake network.</summary>
public sealed class CorpusCliTests : IDisposable
{
    private const string Article = "'''Київ''' — столиця та найбільше місто [[Україна|України]], на річці Дніпро.\n\nДругий абзац статті про місто, теж досить довгий.";

    private const string Sentences = "Я живу в Києві.\nЦе мій дім.\nЯ живу в Києві.\n";

    private readonly string _directory = Directory.CreateTempSubdirectory("eval-corpus-cli-").FullName;

    private readonly FakeHandler _handler = new()
    {
        ["https://uk.wikipedia.org/w/index.php?oldid=1&action=raw"] = Encoding.UTF8.GetBytes(Article),
        ["https://example.org/uk.txt"] = Encoding.UTF8.GetBytes(Sentences),
    };

    public CorpusCliTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "manifests"));
        WriteManifest(Sha256(Article));
    }

    [Fact]
    public void Check_PassesTheManifests_AndFailsOnAnNcSource()
    {
        (int code, string output, _) = Run("check", "--manifests", Path.Combine(_directory, "manifests"));
        Assert.Equal(0, code);
        Assert.Contains("1 corpus manifest", output, StringComparison.Ordinal);

        File.WriteAllText(
            Path.Combine(_directory, "manifests", "ru.json"),
            File.ReadAllText(Path.Combine(_directory, "manifests", "uk.json")).Replace("\"uk\"", "\"ru\"", StringComparison.Ordinal).Replace("CC-BY-SA-4.0", "CC-BY-NC-SA-4.0", StringComparison.Ordinal));
        (int failed, _, string error) = Run("check", "--manifests", Path.Combine(_directory, "manifests"));

        Assert.Equal(1, failed);
        Assert.Contains("ru.json: source 'Wikipedia (uk)': its licence CC-BY-NC-SA-4.0 carries non-commercial (NC) terms", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Fetch_WritesEachSourceAsAFileOfItsLanguage_TheSameOnlineAndOffline()
    {
        string cache = Path.Combine(_directory, "cache");
        (int online, _, _) = Run("fetch", "--manifests", Path.Combine(_directory, "manifests"), "--out", Path.Combine(_directory, "online"), "--cache", cache);
        (int offline, _, _) = Run("fetch", "--manifests", Path.Combine(_directory, "manifests"), "--out", Path.Combine(_directory, "offline"), "--cache", cache, "--offline");

        Assert.Equal((0, 0), (online, offline));
        Assert.Equal(
            "Київ - столиця та найбільше місто України, на річці Дніпро.\nДругий абзац статті про місто, теж досить довгий.\n",
            File.ReadAllText(Path.Combine(_directory, "online", "uk", "wikipedia-uk.txt")));
        Assert.Equal("Я живу в Києві.\nЦе мій дім.\n", File.ReadAllText(Path.Combine(_directory, "online", "uk", "tatoeba-uk.txt")));
        foreach (string file in new[] { "wikipedia-uk.txt", "tatoeba-uk.txt" })
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(_directory, "online", "uk", file)), File.ReadAllBytes(Path.Combine(_directory, "offline", "uk", file)));
        }

        Assert.Equal(2, _handler.Requests);
    }

    [Fact]
    public void Fetch_ReplacesTheFilesOfALanguage_SoThatNoStaleSourceStays()
    {
        string stale = Path.Combine(_directory, "out", "uk", "removed-source.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
        File.WriteAllText(stale, "old\n");

        Assert.Equal(0, Run("fetch", "--manifests", Path.Combine(_directory, "manifests"), "--out", Path.Combine(_directory, "out"), "--cache", Path.Combine(_directory, "cache")).Code);
        Assert.False(File.Exists(stale));
    }

    [Fact]
    public void Fetch_FailsOnAChecksumMismatch_AndWritesNothing()
    {
        WriteManifest(new string('0', 64));

        (int code, _, string error) = Run("fetch", "--manifests", Path.Combine(_directory, "manifests"), "--out", Path.Combine(_directory, "out"), "--cache", Path.Combine(_directory, "cache"));

        Assert.Equal(1, code);
        Assert.Contains("checksum mismatch", error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_directory, "out")));
    }

    [Fact]
    public void Fetch_WritesTheRealTypoPairsOfARealTypoManifest_AsATsvFileOfItsLanguage()
    {
        // Ticket 088: a manifest of real-typo adapters gives <source>.tsv files of "typed<TAB>text" lines.
        const string benchmark = "{\"source\": \"очень класная тетка\", \"correction\": \"очень классная тетка\"}\n";
        _handler["https://example.org/ru.json"] = Encoding.UTF8.GetBytes(benchmark);
        string manifests = Path.Combine(_directory, "real-typo-manifests");
        Directory.CreateDirectory(manifests);
        File.WriteAllText(
            Path.Combine(manifests, "ru.json"),
            $$"""
            {
              "language": "ru",
              "sources": [
                {
                  "name": "RUSpellRU", "adapter": "spellcheck-benchmark", "version": "1",
                  "url": "https://example.org/ru.json", "sha256": "{{Sha256(benchmark)}}",
                  "license": "MIT", "attribution": "ai-forever.", "nonCommercial": false, "noDerivatives": false
                }
              ]
            }
            """);
        string stale = Path.Combine(_directory, "real-typos", "ru", "old.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
        File.WriteAllText(stale, "old\told\n");

        (int code, string output, _) = Run("fetch", "--manifests", manifests, "--out", Path.Combine(_directory, "real-typos"), "--cache", Path.Combine(_directory, "cache"));

        Assert.Equal(0, code);
        Assert.Equal("очень класная тетка\tочень классная тетка\n", File.ReadAllText(Path.Combine(_directory, "real-typos", "ru", "ruspellru.tsv")));
        Assert.False(File.Exists(stale));
        Assert.Contains("ru: RUSpellRU: 1 real-typo documents, 1 typo tokens.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stats_WritesTheReport()
    {
        Assert.Equal(0, Run("fetch", "--manifests", Path.Combine(_directory, "manifests"), "--out", Path.Combine(_directory, "corpus"), "--cache", Path.Combine(_directory, "cache")).Code);

        (int code, _, _) = Run("stats", "--corpus", Path.Combine(_directory, "corpus"), "--out", Path.Combine(_directory, "stats.md"));

        Assert.Equal(0, code);
        string report = File.ReadAllText(Path.Combine(_directory, "stats.md"));
        Assert.Contains("| uk | wikipedia-uk.txt |", report, StringComparison.Ordinal);
        Assert.Contains("| uk | tatoeba-uk.txt |", report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("check")]
    [InlineData("fetch", "--manifests", "m")]
    [InlineData("fetch", "--manifests", "m", "--out", "o", "--offline", "yes")]
    [InlineData("stats", "--corpus", "c")]
    public void AUsageError_Exits2(params string[] args) => Assert.Equal(2, Run(args).Code);

    public void Dispose()
    {
        _handler.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private void WriteManifest(string articleSha) => File.WriteAllText(
        Path.Combine(_directory, "manifests", "uk.json"),
        $$"""
        {
          "language": "uk",
          "sources": [
            {
              "name": "Wikipedia (uk)", "adapter": "wikitext", "version": "revision 1",
              "files": [ { "url": "https://uk.wikipedia.org/w/index.php?oldid=1&action=raw", "sha256": "{{articleSha}}" } ],
              "license": "CC-BY-SA-4.0", "attribution": "Wikipedia contributors.", "nonCommercial": false, "noDerivatives": false
            },
            {
              "name": "Tatoeba (uk)", "adapter": "lines", "version": "1",
              "url": "https://example.org/uk.txt", "sha256": "{{Sha256(Sentences)}}",
              "license": "LicenseRef-CC-BY-2.0-FR", "attribution": "Tatoeba.", "nonCommercial": false, "noDerivatives": false,
              "maxWords": 1000
            }
          ]
        }
        """);

    private (int Code, string Output, string Error) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = Cli.Run(args, output, error, _handler);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>Answers each known URL with its bytes, any other with 404, and counts the requests.</summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);

        internal int Requests { get; private set; }

        internal byte[] this[string url]
        {
            get => _files[url];
            set => _files[url] = value;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(_files.TryGetValue(request.RequestUri!.AbsoluteUri, out byte[]? bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes), RequestMessage = request }
                : new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
        }
    }
}
