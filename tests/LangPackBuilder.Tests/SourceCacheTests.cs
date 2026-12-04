using System.Text;
using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The downloader and its cache (ticket 043): HTTPS only, every file checked against its pinned SHA-256 before it is
/// used or cached; offline, the cache alone. No test touches the network.
/// </summary>
public sealed class SourceCacheTests : IDisposable
{
    private readonly TempDirectory _cache = new();

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task ADownloadedSource_IsVerifiedCachedAndThenReadOffline()
    {
        FakeHttpHandler handler = Fixture.Handler();
        SourceEntry source = WordsSource();

        string downloaded = Assert.Single(await Online(handler).FetchAsync(source, TestContext.Current.CancellationToken));
        string cached = Assert.Single(await SourceCache.Offline(_cache.Path).FetchAsync(source, TestContext.Current.CancellationToken));

        Assert.Equal(Fixture.Words, await File.ReadAllBytesAsync(downloaded, TestContext.Current.CancellationToken));
        Assert.Equal(downloaded, cached);
        Assert.Equal(_cache.Combine(source.Files[0].Sha256, "words.txt"), cached);
        Assert.Equal([Fixture.WordsUrl], handler.Requests);
    }

    [Fact]
    public async Task ACachedSource_IsNotDownloadedAgain()
    {
        FakeHttpHandler handler = Fixture.Handler();
        SourceCache cache = Online(handler);

        _ = await cache.FetchAsync(WordsSource(), TestContext.Current.CancellationToken);
        _ = await cache.FetchAsync(WordsSource(), TestContext.Current.CancellationToken);

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task AChecksumMismatch_FailsAndCachesNothing()
    {
        FakeHttpHandler handler = new FakeHttpHandler().Serve(Fixture.WordsUrl, Encoding.UTF8.GetBytes("tampered\n"));

        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => Online(handler).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        string problem = Assert.Single(exception.Problems);
        Assert.StartsWith($"source 'Fixture words': checksum mismatch: expected {Fixture.Sha256(Fixture.Words)}, got ", problem, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFiles(_cache.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task OfflineWithoutTheFileInTheCache_FailsWithoutARequest()
    {
        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => SourceCache.Offline(_cache.Path).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        Assert.Equal("source 'Fixture words': it is not in the source cache, and the build is offline.", Assert.Single(exception.Problems));
    }

    [Fact]
    public async Task ATamperedCachedFile_FailsOffline()
    {
        string path = Assert.Single(await Online(Fixture.Handler()).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));
        await File.WriteAllTextAsync(path, "tampered\n", TestContext.Current.CancellationToken);

        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => SourceCache.Offline(_cache.Path).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        Assert.Contains("checksum mismatch", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATamperedCachedFile_IsDownloadedAgainOnline()
    {
        FakeHttpHandler handler = Fixture.Handler();
        string path = Assert.Single(await Online(handler).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));
        await File.WriteAllTextAsync(path, "tampered\n", TestContext.Current.CancellationToken);

        _ = await Online(handler).FetchAsync(WordsSource(), TestContext.Current.CancellationToken);

        Assert.Equal(Fixture.Words, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task AnHttpError_Fails()
    {
        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => Online(new FakeHttpHandler()).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        Assert.Equal($"source 'Fixture words': downloading {Fixture.WordsUrl} failed: 404 NotFound.", Assert.Single(exception.Problems));
    }

    [Fact]
    public async Task ANonHttpsUrl_IsNeverRequested()
    {
        FakeHttpHandler handler = new();
        SourceEntry source = WordsSource() with { Files = [new SourceFile(new Uri("http://example.org/uk/words.txt"), Fixture.Sha256(Fixture.Words))] };

        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => Online(handler).FetchAsync(source, TestContext.Current.CancellationToken));

        Assert.Contains("HTTPS", Assert.Single(exception.Problems), StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ASourceOfSeveralFiles_GivesEachVerifiedFileInOrder()
    {
        FakeHttpHandler handler = Fixture.Handler();
        SourceEntry source = WordsSource() with
        {
            Files = [new SourceFile(new Uri(Fixture.MoreWordsUrl), Fixture.Sha256(Fixture.MoreWords)), new SourceFile(new Uri(Fixture.WordsUrl), Fixture.Sha256(Fixture.Words))],
        };

        IReadOnlyList<string> paths = await Online(handler).FetchAsync(source, TestContext.Current.CancellationToken);

        Assert.Equal([_cache.Combine(Fixture.Sha256(Fixture.MoreWords), "more-words.txt"), _cache.Combine(Fixture.Sha256(Fixture.Words), "words.txt")], paths);
        Assert.Equal([Fixture.MoreWordsUrl, Fixture.WordsUrl], handler.Requests);
    }

    [Fact]
    public async Task AMismatchOfOneFile_FailsTheSource()
    {
        SourceEntry source = WordsSource() with
        {
            Files = [new SourceFile(new Uri(Fixture.WordsUrl), Fixture.Sha256(Fixture.Words)), new SourceFile(new Uri(Fixture.MoreWordsUrl), Fixture.Sha256(Fixture.Words))],
        };

        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => Online(Fixture.Handler()).FetchAsync(source, TestContext.Current.CancellationToken));

        Assert.StartsWith($"source 'Fixture words': checksum mismatch: expected {Fixture.Sha256(Fixture.Words)}, got {Fixture.Sha256(Fixture.MoreWords)}", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    private static SourceEntry WordsSource() =>
        SourceManifest.Parse(Fixture.Manifest().Text(), "uk.json").Sources[0];

    private SourceCache Online(FakeHttpHandler handler) => SourceCache.Online(_cache.Path, new HttpClient(handler));
}
