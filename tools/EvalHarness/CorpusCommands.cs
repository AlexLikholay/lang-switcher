using System.Text;
using LangPackBuilder;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// The corpus commands (ticket 051). <c>check</c> runs the licence policy on every corpus manifest of a directory without
/// downloading (the CI step). <c>fetch</c> downloads every source of every manifest through the source cache (pinned
/// SHA-256, HTTPS only; offline, the cache only), reads it with its adapter and writes each language's corpus as
/// <c>&lt;out&gt;/&lt;language&gt;/&lt;source&gt;.txt</c> (<see cref="CorpusBuilder"/>), replacing that language's files; nothing
/// is written unless every source of every manifest could be had. A real-typo manifest (ticket 088) is read by its
/// real-typo adapters into <c>&lt;out&gt;/&lt;language&gt;/&lt;source&gt;.tsv</c> (<see cref="RealTypoCorpus"/>). <c>stats</c> writes the stats report.
/// Exit codes: 0 done, 1 a problem (each on standard error).
/// </summary>
internal static class CorpusCommands
{
    /// <summary>The source cache shared with the pack builder (git-ignored), keyed by checksum.</summary>
    internal const string DefaultCache = "data/downloads";

    /// <summary>A plain client name: Wikimedia's servers ask automated clients for one.</summary>
    private const string UserAgent = "LangSwitcher-EvalHarness/1.0 (evaluation corpus download)";

    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Checks every <c>*.json</c> of a directory.</summary>
    internal static int Check(string directory, TextWriter output, TextWriter error)
    {
        try
        {
            IReadOnlyList<CorpusManifest> manifests = ReadManifests(directory);
            output.WriteLine($"{manifests.Count} corpus manifests pass the licence policy ({manifests.Sum(manifest => manifest.Sources.Count)} sources).");
            return 0;
        }
        catch (Exception exception) when (exception is BuildException or IOException or UnauthorizedAccessException)
        {
            return Fail(exception, error);
        }
    }

    /// <summary>Downloads and writes the corpora.</summary>
    internal static int Fetch(string directory, string outDirectory, string cacheDirectory, bool offline, HttpMessageHandler? handler, TextWriter output, TextWriter error)
    {
        try
        {
            IReadOnlyList<CorpusManifest> manifests = ReadManifests(directory);
            using HttpClient? http = offline ? null : handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            http?.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
            SourceCache cache = http is null ? SourceCache.Offline(cacheDirectory) : SourceCache.Online(cacheDirectory, http);
            List<(CorpusManifest Manifest, IReadOnlyList<IReadOnlyList<string>> Paths)> fetched = [];
            foreach (CorpusManifest manifest in manifests)
            {
                List<IReadOnlyList<string>> paths = [];
                foreach (CorpusSource source in manifest.Sources)
                {
                    paths.Add(cache.FetchAsync(source.Entry, CancellationToken.None).GetAwaiter().GetResult());
                }

                fetched.Add((manifest, paths));
            }

            foreach ((CorpusManifest manifest, IReadOnlyList<IReadOnlyList<string>> paths) in fetched)
            {
                if (manifest.IsRealTypos)
                {
                    WriteRealTypos(manifest, paths, outDirectory, output);
                    continue;
                }

                IReadOnlyList<CorpusPart> parts = CorpusBuilder.Assemble(manifest.Sources.Select((source, i) =>
                    (source.Entry.Name, CorpusAdapters.Read(source.Entry.Adapter, paths[i]), source.MaxWords)));
                string language = Path.Combine(outDirectory, manifest.Language);
                Directory.CreateDirectory(language);
                foreach (string stale in Directory.GetFiles(language, "*.txt"))
                {
                    File.Delete(stale);
                }

                foreach (CorpusPart part in parts)
                {
                    File.WriteAllText(Path.Combine(language, CorpusBuilder.FileName(part.Source)), string.Concat(part.Documents.Select(document => document + "\n")), _utf8);
                    output.WriteLine($"{manifest.Language}: {part.Source}: {part.Documents.Count} documents, {part.Documents.Sum(document => Corpus.Tokens(document).Count)} words.");
                }
            }

            return 0;
        }
        catch (Exception exception) when (exception is BuildException or IOException or UnauthorizedAccessException)
        {
            return Fail(exception, error);
        }
    }

    /// <summary>Writes a real-typo manifest's corpus (ticket 088), replacing its language's files.</summary>
    private static void WriteRealTypos(CorpusManifest manifest, IReadOnlyList<IReadOnlyList<string>> paths, string outDirectory, TextWriter output)
    {
        IReadOnlyList<(string Source, IReadOnlyList<string> Lines)> parts = RealTypoCorpus.Assemble(manifest.Sources.Select((source, i) =>
            (source.Entry.Name, RealTypoAdapters.Read(source.Entry.Adapter, paths[i]))));
        string language = Path.Combine(outDirectory, manifest.Language);
        Directory.CreateDirectory(language);
        foreach (string stale in Directory.GetFiles(language, "*.tsv"))
        {
            File.Delete(stale);
        }

        foreach ((string source, IReadOnlyList<string> lines) in parts)
        {
            File.WriteAllText(Path.Combine(language, Path.ChangeExtension(CorpusBuilder.FileName(source), ".tsv")), string.Concat(lines.Select(line => line + "\n")), _utf8);
            int typos = lines.Sum(line => line.Split('\t') is [string typed, string text] ? Corpus.Tokens(typed).Zip(Corpus.Tokens(text)).Count(pair => pair.First != pair.Second) : 0);
            output.WriteLine($"{manifest.Language}: {source}: {lines.Count} real-typo documents, {typos} typo tokens.");
        }
    }

    /// <summary>Writes the stats report of a corpus directory.</summary>
    internal static int Stats(string corpus, string outFile, TextWriter output, TextWriter error)
    {
        try
        {
            LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];
            string report = CorpusStats.Markdown(CorpusStats.Compute(corpus, installed));
            string? folder = Path.GetDirectoryName(Path.GetFullPath(outFile));
            if (folder is not null)
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(outFile, report, _utf8);
            output.Write(report);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return Fail(exception, error);
        }
    }

    private static List<CorpusManifest> ReadManifests(string directory)
    {
        List<CorpusManifest> manifests = [];
        List<string> problems = [];
        foreach (string path in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                manifests.Add(CorpusManifest.Parse(File.ReadAllText(path), Path.GetFileName(path)));
            }
            catch (BuildException exception)
            {
                problems.AddRange(exception.Problems);
            }
        }

        return problems.Count > 0 ? throw new BuildException(problems) : manifests;
    }

    private static int Fail(Exception exception, TextWriter error)
    {
        IReadOnlyList<string> problems = exception is BuildException build ? build.Problems : [exception.Message];
        foreach (string problem in problems)
        {
            error.WriteLine(problem);
        }

        return 1;
    }
}
