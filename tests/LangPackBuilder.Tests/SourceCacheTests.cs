using System.Net;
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

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(null)]
    public async Task AServerThatFailsForAWhile_IsAskedAgainAfterLongerAndLongerWaits(HttpStatusCode? failure)
    {
        // Ticket 128: raw.githubusercontent.com answered 503 for longer than a few seconds, several times a day.
        FakeHttpHandler handler = Fixture.Handler().FailNext(failure, times: 3);
        List<TimeSpan> waits = [];

        string path = Assert.Single(await Online(handler, waits).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        Assert.Equal(Fixture.Words, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(20)], waits);
    }

    [Fact]
    public async Task AServerThatGoesOnFailing_FailsTheSourceAfterAboutTwoMinutes_AndCachesNothing()
    {
        FakeHttpHandler handler = Fixture.Handler().FailNext(HttpStatusCode.ServiceUnavailable, times: 100);
        List<TimeSpan> waits = [];

        BuildException exception = await Assert.ThrowsAsync<BuildException>(
            () => Online(handler, waits).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        Assert.Equal($"source 'Fixture words': downloading {Fixture.WordsUrl} failed: 503 ServiceUnavailable (6 attempts).", Assert.Single(exception.Problems));
        Assert.Equal(6, handler.Requests.Count);
        Assert.Equal(TimeSpan.FromSeconds(130), waits.Aggregate(TimeSpan.Zero, (sum, wait) => sum + wait));
        Assert.Empty(Directory.EnumerateFiles(_cache.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task AnAnswerThatWillNotChange_IsNotAskedForAgain()
    {
        FakeHttpHandler missing = new();
        FakeHttpHandler tampered = new FakeHttpHandler().Serve(Fixture.WordsUrl, Encoding.UTF8.GetBytes("tampered\n"));
        List<TimeSpan> waits = [];

        _ = await Assert.ThrowsAsync<BuildException>(() => Online(missing, waits).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<BuildException>(() => Online(tampered, waits).FetchAsync(WordsSource(), TestContext.Current.CancellationToken));

        Assert.Single(missing.Requests);
        Assert.Single(tampered.Requests);
        Assert.Empty(waits);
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

    /// <summary>An online cache that does not wait: each wait before another attempt is added to <paramref name="waits"/>.</summary>
    private SourceCache Online(FakeHttpHandler handler, List<TimeSpan>? waits = null) =>
        SourceCache.Online(_cache.Path, new HttpClient(handler), (wait, _) =>
        {
            waits?.Add(wait);
            return Task.CompletedTask;
        });
}
