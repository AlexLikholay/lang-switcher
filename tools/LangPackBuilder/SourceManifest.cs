using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LangPackBuilder;

/// <summary>
/// A source manifest (CONTEXT; <c>data/sources/&lt;bcp47&gt;.json</c>, format in <c>data/sources/README.md</c>, ticket 043):
/// one language's pack version and language facts and its pinned upstream sources. One exists only when its JSON is well
/// formed and every source passes the licence policy (<see cref="LicensePolicy"/>), so the pipeline can rely on it.
/// </summary>
public sealed partial class SourceManifest
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private SourceManifest(
        string language,
        string packVersion,
        string script,
        string alphabet,
        string inWordChars,
        byte minVetoFreq,
        IReadOnlyList<SourceEntry> sources)
    {
        Language = language;
        PackVersion = packVersion;
        Script = script;
        Alphabet = alphabet;
        InWordChars = inWordChars;
        MinVetoFreq = minVetoFreq;
        Sources = sources;
    }

    /// <summary>The pack's BCP-47 language.</summary>
    public string Language { get; }

    /// <summary>The pack's version, SemVer 2.0.</summary>
    public string PackVersion { get; }

    /// <summary>The manifest's <c>script</c> (CONTEXT: script).</summary>
    public string Script { get; }

    /// <summary>The manifest's <c>alphabet</c>: every letter of the language, lower and upper case.</summary>
    public string Alphabet { get; }

    /// <summary>The manifest's <c>inWordChars</c> (CONTEXT: in-word character); may be empty.</summary>
    public string InWordChars { get; }

    /// <summary>The manifest's <c>minVetoFreq</c>.</summary>
    public byte MinVetoFreq { get; }

    /// <summary>The sources, in the order the file lists them: the order of the licence ledger.</summary>
    public IReadOnlyList<SourceEntry> Sources { get; }

    /// <summary>Reads a source manifest and checks it against its format and the licence policy.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="origin">The file's name or path, which every problem starts with.</param>
    /// <exception cref="BuildException">Every problem found, each naming the source it is about.</exception>
    public static SourceManifest Parse(string json, string origin)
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
            throw new BuildException($"{origin}: not a valid source manifest: {exception.Message}", exception);
        }

        if (file is null)
        {
            throw new BuildException($"{origin}: not a valid source manifest: it is null.");
        }

        List<string> problems = [];
        foreach ((string field, string? value) in (ReadOnlySpan<(string, string?)>)[
            ("language", file.Language), ("packVersion", file.PackVersion), ("script", file.Script), ("alphabet", file.Alphabet)])
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                problems.Add($"{origin}: '{field}' is missing or empty.");
            }
        }

        if (file.InWordChars is null)
        {
            problems.Add($"{origin}: 'inWordChars' is missing (it may be empty).");
        }

        if (file.MinVetoFreq is not (>= byte.MinValue and <= byte.MaxValue))
        {
            problems.Add($"{origin}: 'minVetoFreq' is missing or not an integer from 0 to 255.");
        }

        List<SourceEntry> sources = [];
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
                    sources.Add(new SourceEntry(
                        source.Name!, source.Adapter!, source.Version!, new Uri(source.Url!), source.Sha256!, source.License!, source.Attribution!));
                }
            }
        }

        if (problems.Count > 0)
        {
            throw new BuildException(problems);
        }

        return new SourceManifest(
            file.Language!, file.PackVersion!, file.Script!, file.Alphabet!, file.InWordChars!, (byte)file.MinVetoFreq!.Value, sources);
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

        if (!Uri.TryCreate(source.Url, UriKind.Absolute, out Uri? url) || url.Scheme != Uri.UriSchemeHttps)
        {
            yield return "its URL is not an absolute HTTPS URL";
        }

        if (source.Sha256 is null || !Sha256Hex().IsMatch(source.Sha256))
        {
            yield return "its SHA-256 is not 64 lower-case hex digits";
        }

        foreach (string problem in LicensePolicy.Problems(source.License, source.NonCommercial, source.NoDerivatives))
        {
            yield return problem;
        }
    }

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Hex();

    private sealed class ManifestJson
    {
        public string? Language { get; set; }

        public string? PackVersion { get; set; }

        public string? Script { get; set; }

        public string? Alphabet { get; set; }

        public string? InWordChars { get; set; }

        public int? MinVetoFreq { get; set; }

        public List<SourceJson?>? Sources { get; set; }
    }

    private sealed class SourceJson
    {
        public string? Name { get; set; }

        public string? Adapter { get; set; }

        public string? Version { get; set; }

        public string? Url { get; set; }

        public string? Sha256 { get; set; }

        public string? License { get; set; }

        public string? Attribution { get; set; }

        public bool? NonCommercial { get; set; }

        public bool? NoDerivatives { get; set; }
    }
}
