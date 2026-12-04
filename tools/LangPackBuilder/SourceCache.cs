using System.Security.Cryptography;

namespace LangPackBuilder;

/// <summary>
/// The downloader and its cache (ticket 043; <c>data/downloads/</c> by default, git-ignored): a source is kept as
/// <c>&lt;sha256&gt;/&lt;file name&gt;</c> and used only while its bytes match its pinned SHA-256. Online, a missing or
/// mismatched file is downloaded over HTTPS (never another scheme, redirects included) and verified before it is cached;
/// offline, only the cache is read.
/// </summary>
public sealed class SourceCache
{
    private readonly string _directory;
    private readonly HttpClient? _http;

    private SourceCache(string directory, HttpClient? http)
    {
        _directory = directory;
        _http = http;
    }

    /// <summary>A cache that downloads what it lacks with <paramref name="http"/>.</summary>
    public static SourceCache Online(string directory, HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(http);
        return new SourceCache(directory, http);
    }

    /// <summary>A cache that never downloads: a source it lacks fails the build.</summary>
    public static SourceCache Offline(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        return new SourceCache(directory, null);
    }

    /// <summary>The paths of the source's verified files in the cache, in the order of its files, downloaded first where needed.</summary>
    /// <exception cref="BuildException">A file of the source cannot be had with its checksum.</exception>
    public async Task<IReadOnlyList<string>> FetchAsync(SourceEntry source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        List<string> paths = [];
        foreach (SourceFile file in source.Files)
        {
            paths.Add(await FetchAsync(source, file, cancellationToken).ConfigureAwait(false));
        }

        return paths;
    }

    private async Task<string> FetchAsync(SourceEntry source, SourceFile file, CancellationToken cancellationToken)
    {
        if (file.Url.Scheme != Uri.UriSchemeHttps)
        {
            throw Problem(source, "its URL is not HTTPS; sources are downloaded over HTTPS only.");
        }

        string folder = Path.Combine(_directory, file.Sha256);
        string path = Path.Combine(folder, FileName(file.Url));
        if (File.Exists(path))
        {
            string cached = await HashAsync(path, cancellationToken).ConfigureAwait(false);
            if (cached == file.Sha256)
            {
                return path;
            }

            if (_http is null)
            {
                throw Mismatch(source, file, cached);
            }
        }
        else if (_http is null)
        {
            throw Problem(source, "it is not in the source cache, and the build is offline.");
        }

        Directory.CreateDirectory(folder);
        string part = path + ".part";
        try
        {
            string downloaded = await DownloadAsync(_http, source, file.Url, part, cancellationToken).ConfigureAwait(false);
            if (downloaded != file.Sha256)
            {
                throw Mismatch(source, file, downloaded);
            }

            File.Move(part, path, overwrite: true);
            return path;
        }
        finally
        {
            File.Delete(part);
            if (!Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
    }

    private static async Task<string> DownloadAsync(HttpClient http, SourceEntry source, Uri url, string part, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await http
                .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw Problem(source, $"downloading {url.AbsoluteUri} failed: {(int)response.StatusCode} {response.StatusCode}.");
            }

            if (response.RequestMessage?.RequestUri?.Scheme is not "https")
            {
                throw Problem(source, $"downloading {url.AbsoluteUri} was redirected away from HTTPS.");
            }

            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (body.ConfigureAwait(false))
            {
                FileStream file = new(part, FileMode.Create, FileAccess.Write, FileShare.None);
                await using (file.ConfigureAwait(false))
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        hash.AppendData(buffer, 0, read);
                        await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            return Convert.ToHexStringLower(hash.GetHashAndReset());
        }
        catch (HttpRequestException exception)
        {
            throw Problem(source, $"downloading {url.AbsoluteUri} failed: {exception.Message}", exception);
        }
    }

    private static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        FileStream file = File.OpenRead(path);
        await using (file.ConfigureAwait(false))
        {
            return Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>The URL's last path segment, unescaped and safe as a file name; <c>source</c> where it has none.</summary>
    private static string FileName(Uri url)
    {
        string name = Path.GetFileName(Uri.UnescapeDataString(url.AbsolutePath));
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        return name is "" or "." or ".." ? "source" : name;
    }

    private static BuildException Mismatch(SourceEntry source, SourceFile file, string actual) =>
        Problem(source, $"checksum mismatch: expected {file.Sha256}, got {actual}.");

    private static BuildException Problem(SourceEntry source, string problem, Exception? innerException = null) =>
        new($"source '{source.Name}': {problem}", innerException);
}
