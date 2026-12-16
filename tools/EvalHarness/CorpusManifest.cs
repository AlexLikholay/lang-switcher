using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using LangPackBuilder;

namespace EvalHarness;

/// <summary>One source of a corpus manifest, as read once it passed the licence policy.</summary>
/// <param name="Entry">Its ledger entry and files.</param>
/// <param name="MaxWords">At most how many words of it the corpus takes, or <see langword="null"/> for all.</param>
internal sealed record CorpusSource(SourceEntry Entry, int? MaxWords);

/// <summary>
/// A corpus manifest (ticket 051; <c>data/eval/corpora/&lt;language&gt;.json</c>, format in <c>docs/eval/CORPORA.md</c>):
/// one language's evaluation sources, each pinned by HTTPS URL and SHA-256 with its licence ledger entry, as the source
/// manifests of the packs (ticket 043) are. One exists only when its JSON is well formed and every source passes the
/// packs' licence policy (<see cref="LicensePolicy"/>, ADR-0018): no NC or ND source, even for evaluation (ADR-0023).
/// A real-typo manifest (ticket 088, <c>data/eval/real-typos/&lt;language&gt;.json</c>) has the same format; its sources are
/// read by real-typo adapters (<see cref="RealTypoAdapters"/>) alone and take no word limit.
/// </summary>
/// <param name="Language">The language.</param>
/// <param name="Sources">The sources, in the file's order.</param>
internal sealed partial record CorpusManifest(string Language, IReadOnlyList<CorpusSource> Sources)
{
    /// <summary>Whether this is a real-typo manifest (ticket 088): its sources are read by real-typo adapters.</summary>
    internal bool IsRealTypos => Sources.All(source => RealTypoAdapters.Names.Contains(source.Entry.Adapter));

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Reads a corpus manifest and checks it against its format and the licence policy.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="origin">The file's name, which every problem starts with.</param>
    /// <exception cref="BuildException">Every problem found.</exception>
    internal static CorpusManifest Parse(string json, string origin)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(origin);
        ManifestJson? file;
        try
        {
            file = JsonSerializer.Deserialize<ManifestJson>(json, _options);
        }
        catch (JsonException exception)
        {
            throw new BuildException($"{origin}: not a valid corpus manifest: {exception.Message}", exception);
        }

        if (file is null)
        {
            throw new BuildException($"{origin}: not a valid corpus manifest: it is null.");
        }

        List<string> problems = [];
        if (string.IsNullOrWhiteSpace(file.Language))
        {
            problems.Add($"{origin}: 'language' is missing or empty.");
        }

        List<CorpusSource> sources = [];
        if (file.Sources is null or { Count: 0 })
        {
            problems.Add($"{origin}: it lists no sources.");
        }
        else
        {
            HashSet<string> names = new(StringComparer.Ordinal);
            for (int i = 0; i < file.Sources.Count; i++)
            {
                SourceJson? source = file.Sources[i];
                string label = string.IsNullOrWhiteSpace(source?.Name) ? $"source #{i + 1}" : $"source '{source.Name}'";
                if (source is null)
                {
                    problems.Add($"{origin}: {label} is null.");
                    continue;
                }

                List<string> clauses = [.. ProblemsOf(source)];
                problems.AddRange(clauses.Select(clause => $"{origin}: {label}: {clause}."));
                if (!string.IsNullOrWhiteSpace(source.Name) && !names.Add(source.Name))
                {
                    problems.Add($"{origin}: two sources are named '{source.Name}'.");
                }

                if (clauses.Count == 0)
                {
                    List<SourceFile> files = source.Files is null
                        ? [new SourceFile(new Uri(source.Url!), source.Sha256!)]
                        : [.. source.Files.Select(item => new SourceFile(new Uri(item!.Url!), item.Sha256!))];
                    sources.Add(new CorpusSource(
                        new SourceEntry(source.Name!, source.Adapter!, source.Version!, files, source.License!, source.Attribution!),
                        source.MaxWords));
                }
            }
        }

        if (file.Sources is { Count: > 0 } all && all.Any(source => IsRealTypoAdapter(source?.Adapter)) && all.Any(source => !IsRealTypoAdapter(source?.Adapter)))
        {
            problems.Add($"{origin}: it mixes corpus adapters and real-typo adapters.");
        }

        return problems.Count > 0 ? throw new BuildException(problems) : new CorpusManifest(file.Language!, sources);
    }

    private static IEnumerable<string> ProblemsOf(SourceJson source)
    {
        foreach ((string field, string? value) in ((string, string?)[])[
            ("name", source.Name), ("adapter", source.Adapter), ("version", source.Version), ("attribution", source.Attribution)])
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                yield return $"it has no {field}";
            }
        }

        if (!string.IsNullOrWhiteSpace(source.Adapter) && !CorpusAdapters.Names.Contains(source.Adapter) && !IsRealTypoAdapter(source.Adapter))
        {
            yield return $"it names an unknown adapter '{source.Adapter}' (known: {string.Join(", ", CorpusAdapters.Names.Concat(RealTypoAdapters.Names))})";
        }

        if (IsRealTypoAdapter(source.Adapter) && source.MaxWords is not null)
        {
            yield return "a real-typo source takes no 'maxWords'";
        }

        if (source.MaxWords is < 1)
        {
            yield return "its 'maxWords' must be at least 1";
        }

        if (source.Files is null)
        {
            foreach (string problem in ProblemsOf(source.Url, source.Sha256, "its"))
            {
                yield return problem;
            }
        }
        else if (source.Url is not null || source.Sha256 is not null)
        {
            yield return "it gives both 'files' and a 'url' or 'sha256'; give one or the other";
        }
        else if (source.Files.Count == 0)
        {
            yield return "its 'files' are empty";
        }
        else
        {
            for (int i = 0; i < source.Files.Count; i++)
            {
                foreach (string problem in ProblemsOf(source.Files[i]?.Url, source.Files[i]?.Sha256, $"its file #{i + 1}:"))
                {
                    yield return problem;
                }
            }
        }

        foreach (string problem in LicensePolicy.Problems(source.License, source.NonCommercial, source.NoDerivatives))
        {
            yield return problem;
        }
    }

    private static IEnumerable<string> ProblemsOf(string? url, string? sha256, string owner)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            yield return $"{owner} URL is not an absolute HTTPS URL";
        }

        if (sha256 is null || !Sha256Hex().IsMatch(sha256))
        {
            yield return $"{owner} SHA-256 is not 64 lower-case hex digits";
        }
    }

    private static bool IsRealTypoAdapter(string? adapter) => adapter is not null && RealTypoAdapters.Names.Contains(adapter);

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Hex();

    private sealed class ManifestJson
    {
        public string? Language { get; set; }

        public List<SourceJson?>? Sources { get; set; }
    }

    private sealed class SourceJson
    {
        public string? Name { get; set; }

        public string? Adapter { get; set; }

        public string? Version { get; set; }

        public string? Url { get; set; }

        public string? Sha256 { get; set; }

        public List<FileJson?>? Files { get; set; }

        public string? License { get; set; }

        public string? Attribution { get; set; }

        public bool? NonCommercial { get; set; }

        public bool? NoDerivatives { get; set; }

        public int? MaxWords { get; set; }
    }

    private sealed class FileJson
    {
        public string? Url { get; set; }

        public string? Sha256 { get; set; }
    }
}
