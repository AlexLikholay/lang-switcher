using System.Text;

namespace LangPackBuilder;

/// <summary>
/// The command line (ticket 043). <c>build</c> makes one language's pack from its source manifest; <c>check</c> runs the
/// licence policy and the adapter check on every <c>*.json</c> of a directory without downloading anything (the CI step);
/// <c>expand</c> writes the word forms of a Hunspell dictionary (ticket 044).
/// Exit codes: 0 done; 1 the build or check failed, every problem on standard error; 2 a usage error.
/// </summary>
public static class Cli
{
    private const string Usage = """
        Usage:
          LangPackBuilder build --lang <bcp47> --sources <file.json> --out <directory> [--cache <directory>] [--offline]
          LangPackBuilder check --sources <directory>
          LangPackBuilder expand --aff <file.aff> --dic <file.dic> --out <file>
        """;

    private const string DefaultCache = "data/downloads";

    /// <summary>Runs one command.</summary>
    /// <param name="args">The command and its options.</param>
    /// <param name="output">Where progress goes.</param>
    /// <param name="error">Where problems and the usage go.</param>
    /// <param name="handler">The HTTP handler of the downloads; a new one when null.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        Dictionary<string, string?>? options;
        string? command = args.Length > 0 ? args[0] : null;
        switch (command)
        {
            case "build" when (options = Options(args, ["--lang", "--sources", "--out", "--cache"], ["--offline"])) is not null
                && options.ContainsKey("--lang") && options.ContainsKey("--sources") && options.ContainsKey("--out"):
                return await RunAsync(output, error, () => BuildAsync(options, output, handler)).ConfigureAwait(false);
            case "check" when (options = Options(args, ["--sources"], [])) is not null && options.ContainsKey("--sources"):
                return await RunAsync(output, error, () => Task.FromResult(Check(options["--sources"]!, output))).ConfigureAwait(false);
            case "expand" when (options = Options(args, ["--aff", "--dic", "--out"], [])) is not null
                && options.ContainsKey("--aff") && options.ContainsKey("--dic") && options.ContainsKey("--out"):
                return await RunAsync(output, error, () => Task.FromResult(Expand(options["--aff"]!, options["--dic"]!, options["--out"]!, output))).ConfigureAwait(false);
            default:
                await error.WriteLineAsync(Usage).ConfigureAwait(false);
                return 2;
        }
    }

    private static async Task<int> RunAsync(TextWriter output, TextWriter error, Func<Task<IReadOnlyList<string>>> command)
    {
        IReadOnlyList<string> problems;
        try
        {
            problems = await command().ConfigureAwait(false);
        }
        catch (BuildException exception)
        {
            problems = exception.Problems;
        }
        catch (IOException exception)
        {
            problems = [exception.Message];
        }
        catch (UnauthorizedAccessException exception)
        {
            problems = [exception.Message];
        }

        foreach (string problem in problems)
        {
            await error.WriteLineAsync(problem).ConfigureAwait(false);
        }

        await output.FlushAsync().ConfigureAwait(false);
        return problems.Count == 0 ? 0 : 1;
    }

    private static async Task<IReadOnlyList<string>> BuildAsync(Dictionary<string, string?> options, TextWriter output, HttpMessageHandler? handler)
    {
        string language = options["--lang"]!;
        string sources = options["--sources"]!;
        SourceManifest manifest = SourceManifest.Parse(await File.ReadAllTextAsync(sources).ConfigureAwait(false), sources);
        if (manifest.Language != language)
        {
            return [$"{sources}: the manifest is for '{manifest.Language}', not '{language}'."];
        }

        string cacheDirectory = options.GetValueOrDefault("--cache") ?? DefaultCache;
        string outputPath = Path.Combine(options["--out"]!, $"{language}.lspack");
        if (options.ContainsKey("--offline"))
        {
            await PackPipeline.Default.BuildAsync(manifest, sources, SourceCache.Offline(cacheDirectory), outputPath, CancellationToken.None).ConfigureAwait(false);
        }
        else
        {
            using HttpClient http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            await PackPipeline.Default.BuildAsync(manifest, sources, SourceCache.Online(cacheDirectory, http), outputPath, CancellationToken.None).ConfigureAwait(false);
        }

        await output.WriteLineAsync($"Wrote {outputPath}.").ConfigureAwait(false);
        return [];
    }

    private static IReadOnlyList<string> Check(string directory, TextWriter output)
    {
        if (!Directory.Exists(directory))
        {
            return [$"{directory}: no such directory."];
        }

        List<string> problems = [];
        string[] files = [.. Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal)];
        foreach (string path in files)
        {
            try
            {
                problems.AddRange(SourceAdapters.Default.Problems(SourceManifest.Parse(File.ReadAllText(path), path), path));
            }
            catch (BuildException exception)
            {
                problems.AddRange(exception.Problems);
            }
        }

        if (problems.Count == 0)
        {
            output.WriteLine($"{files.Length} source manifests pass the licence policy.");
        }

        return problems;
    }

    /// <summary>
    /// Ticket 044: the forms of a Hunspell dictionary, one per line in the order they are made (UTF-8), for the reference
    /// comparison with Hunspell's <c>unmunch</c> and the form counts in CI.
    /// </summary>
    private static IReadOnlyList<string> Expand(string aff, string dic, string outputPath, TextWriter output)
    {
        HunspellAffixFile affixes = HunspellAffixFile.Parse(File.ReadAllBytes(aff), aff);
        long count = 0;
        using (StreamWriter writer = new(outputPath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { NewLine = "\n" })
        {
            foreach (string form in affixes.Expand(() => File.OpenRead(dic), dic))
            {
                writer.WriteLine(form);
                count++;
            }
        }

        string neutral = affixes.FormNeutralDirectives.Count == 0 ? "none" : string.Join(", ", affixes.FormNeutralDirectives);
        output.WriteLine($"Wrote {count} forms (repeats included). Directives without effect on word forms: {neutral}.");
        return [];
    }

    /// <summary>The options after the command, each at most once; null on an unknown option or a missing value.</summary>
    private static Dictionary<string, string?>? Options(string[] args, string[] valued, string[] flags)
    {
        Dictionary<string, string?> options = new(StringComparer.Ordinal);
        for (int i = 1; i < args.Length; i++)
        {
            string name = args[i];
            if (options.ContainsKey(name))
            {
                return null;
            }

            if (flags.Contains(name))
            {
                options[name] = null;
            }
            else if (valued.Contains(name) && i + 1 < args.Length)
            {
                options[name] = args[++i];
            }
            else
            {
                return null;
            }
        }

        return options;
    }
}
