using System.Security.Cryptography;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// The command line (ticket 050):
/// <c>eval run --corpus &lt;dir&gt; --packs &lt;dir&gt; --thresholds &lt;file&gt; --split calibration|gate --out &lt;dir&gt;
/// [--golden &lt;file&gt;] [--regression &lt;dir&gt;] [--corpus-typos &lt;dir&gt;] [--real-typos &lt;dir&gt;] [--phrases &lt;dir&gt;] [--messages] [--typo-phrases] [--key-times] [--space-slips] [--same-script]</c> (the corpus typo list of
/// ADR-0041, ticket 084, for <c>run</c> and <c>misses</c>; a real-typo corpus of ticket 088, typed in real-typo mode, its
/// documents of the split read; the chat phrases of ticket 114, all of them; the documents typed as messages too, ADR-0062; runs of their words with one typo, ADR-0072; the extra neighbouring letters with key times, ADR-0075; the documents on the other layout of their script, ADR-0079); and the corpus commands of ticket 051 (<see cref="CorpusCommands"/>):
/// <c>check --manifests &lt;dir&gt;</c>, <c>fetch --manifests &lt;dir&gt; --out &lt;dir&gt; [--cache &lt;dir&gt;] [--offline]</c>,
/// <c>stats --corpus &lt;dir&gt; --out &lt;file.md&gt;</c>; and the perf commands of ticket 053 (<see cref="PerfCommand"/>); and
/// <c>misses</c> (ticket 059), <c>run</c>'s corpus options without the golden cases, which lists the tokens behind each
/// miss (<see cref="Misses"/>) into <c>misses.tsv</c> and <c>misses.md</c>; and <c>gate</c> (ticket 054), the quality gate
/// on two reports of <c>run</c> (<see cref="QualityGate"/>); and <c>short-words</c> (ticket 038), each short word of each pack
/// measured for conversion on its own (<see cref="ShortWords"/>); and <c>blocked-words</c> (ticket 123), the words of every length the
/// current layout's lexicon blocks (<see cref="BlockedWords"/>), on both splits. The packs are the <c>&lt;language&gt;.lspack</c> files of the directory, loaded
/// through <see cref="PackLexiconProvider"/> as the app loads them; the installed layouts are US, Russian and Ukrainian, of
/// the languages with a pack. It writes <c>report.json</c>, <c>report.md</c>, <c>timing.json</c> and <c>timing.md</c> into
/// the output directory. Exit codes: 0 done, 1 the inputs cannot be used, 2 a usage error; <c>run</c> exits 0 whatever
/// its metrics, and <c>gate</c> reads them (3: failed).
/// </summary>
internal static class Cli
{
    internal const string Usage =
        """
        Usage: eval run --corpus <dir> --packs <dir> --thresholds <file> --split calibration|gate --out <dir> [--set <set>] [--golden <file>] [--regression <dir>] [--corpus-typos <dir>] [--real-typos <dir>] [--phrases <dir>] [--messages] [--typo-phrases] [--key-times] [--space-slips] [--same-script]
               eval misses --corpus <dir> --packs <dir> --thresholds <file> --split calibration|gate --out <dir> [--set <set>] [--corpus-typos <dir>]
               eval calibrate --corpus <dir> --authored <dir> --packs <dir> --out <dir> [--corpus-typos <dir>]
               eval calibrate-short --corpus <dir> --authored <dir> --packs <dir> --thresholds <file> --out <dir>
               eval calibrate-typo --corpus <dir> --authored <dir> --packs <dir> --thresholds <file> --out <dir> [--corpus-typos <dir>]
               eval check --manifests <dir>
               eval fetch --manifests <dir> --out <dir> [--cache <dir>] [--offline]
               eval stats --corpus <dir> --out <file.md>
               eval perf --corpus <dir> --packs <dir> --thresholds <file> --runner-class <name> --out <dir> [--runs <n>] [--words <n>]
               eval perf-check --baseline <file>[,<file>...] --current <file>[,<file>...] [--out <file.md>]
               eval gate --report <report.json> --authored <report.json> [--out <file.md>]
               eval short-words --corpus <dir> --packs <dir> --split calibration|gate --out <dir> [--authored <dir>]
               eval blocked-words --corpus <dir> --packs <dir> --thresholds <file> --out <dir> [--authored <dir>]
        """;

    private static readonly string[] _required = ["--corpus", "--packs", "--thresholds", "--split", "--out"];

    private static readonly string[] _optional = ["--golden", "--regression", "--set", "--corpus-typos", "--real-typos", "--phrases"];

    /// <summary>The sets <c>--set</c> names, as the thresholds file writes them (ticket 052).</summary>
    private static readonly Dictionary<string, EvalSet> _sets = Enum.GetValues<EvalSet>().ToDictionary(ReportWriter.SetName, StringComparer.Ordinal);

    /// <summary>Runs a command.</summary>
    /// <param name="args">The arguments.</param>
    /// <param name="output">Where progress goes.</param>
    /// <param name="error">Where errors go.</param>
    /// <param name="handler">The HTTP handler of <c>fetch</c>'s downloads; a new one when null.</param>
    /// <returns>The exit code.</returns>
    internal static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, HttpMessageHandler? handler = null)
    {
        switch (args.Count > 0 ? args[0] : null)
        {
            case "check":
                return Options(args, ["--manifests"], []) is { } check ? CorpusCommands.Check(check["--manifests"]!, output, error) : UsageError(error);
            case "fetch":
                return Options(args, ["--manifests", "--out"], ["--cache"], ["--offline"]) is { } fetch
                    ? CorpusCommands.Fetch(fetch["--manifests"]!, fetch["--out"]!, fetch.GetValueOrDefault("--cache") ?? CorpusCommands.DefaultCache, fetch.ContainsKey("--offline"), handler, output, error)
                    : UsageError(error);
            case "calibrate":
                return Options(args, ["--corpus", "--authored", "--packs", "--out"], ["--corpus-typos"]) is { } calibrate
                    ? CalibrationCommand.Run(calibrate["--corpus"]!, calibrate["--authored"]!, calibrate["--packs"]!, calibrate["--out"]!, calibrate.GetValueOrDefault("--corpus-typos"), output, error)
                    : UsageError(error);
            case "calibrate-short":
                return Options(args, ["--corpus", "--authored", "--packs", "--thresholds", "--out"], []) is { } calibrateShort
                    ? CalibrationCommand.RunShort(calibrateShort["--corpus"]!, calibrateShort["--authored"]!, calibrateShort["--packs"]!, calibrateShort["--thresholds"]!, calibrateShort["--out"]!, output, error)
                    : UsageError(error);
            case "calibrate-typo":
                return Options(args, ["--corpus", "--authored", "--packs", "--thresholds", "--out"], ["--corpus-typos"]) is { } calibrateTypo
                    ? CalibrationCommand.RunTypo(calibrateTypo["--corpus"]!, calibrateTypo["--authored"]!, calibrateTypo["--packs"]!, calibrateTypo["--thresholds"]!, calibrateTypo["--out"]!, calibrateTypo.GetValueOrDefault("--corpus-typos"), output, error)
                    : UsageError(error);
            case "perf":
                return Options(args, ["--corpus", "--packs", "--thresholds", "--runner-class", "--out"], ["--runs", "--words"]) is { } perf
                    && Positive(perf.GetValueOrDefault("--runs"), 5) is int runs
                    && Positive(perf.GetValueOrDefault("--words"), 20_000) is int words
                    ? PerfCommand.Measure(perf["--corpus"]!, perf["--packs"]!, perf["--thresholds"]!, perf["--runner-class"]!, perf["--out"]!, runs, words, output, error)
                    : UsageError(error);
            case "perf-check":
                return Options(args, ["--baseline", "--current"], ["--out"]) is { } perfCheck
                    ? PerfCommand.Check(perfCheck["--baseline"]!, perfCheck["--current"]!, perfCheck.GetValueOrDefault("--out"), output, error)
                    : UsageError(error);
            case "gate":
                return Options(args, ["--report", "--authored"], ["--out"]) is { } gate
                    ? Gate(gate["--report"]!, gate["--authored"]!, gate.GetValueOrDefault("--out"), output, error)
                    : UsageError(error);
            case "misses":
                return Options(args, ["--corpus", "--packs", "--thresholds", "--split", "--out"], ["--set", "--corpus-typos"]) is { } misses
                    && misses["--split"] is "calibration" or "gate"
                    && (misses.GetValueOrDefault("--set") is not { } missesSet || _sets.ContainsKey(missesSet))
                    ? ListMisses(misses, output, error)
                    : UsageError(error);
            case "short-words":
                return Options(args, ["--corpus", "--packs", "--split", "--out"], ["--authored"]) is { } shortWords
                    && shortWords["--split"] is "calibration" or "gate"
                    ? ListShortWords(shortWords, output, error)
                    : UsageError(error);
            case "blocked-words":
                return Options(args, ["--corpus", "--packs", "--thresholds", "--out"], ["--authored"]) is { } blockedWords
                    ? ListBlockedWords(blockedWords, output, error)
                    : UsageError(error);
            case "stats":
                return Options(args, ["--corpus", "--out"], []) is { } stats ? CorpusCommands.Stats(stats["--corpus"]!, stats["--out"]!, output, error) : UsageError(error);
        }

        if (Parse(args) is not { } options)
        {
            error.WriteLine(Usage);
            return 2;
        }

        try
        {
            EvalReport report;
            EvalTiming timing;
            CorpusSplit split = options["--split"] == "calibration" ? CorpusSplit.Calibration : CorpusSplit.Gate;
            EvalSet set = options.TryGetValue("--set", out string? setName) ? _sets[setName] : EvalSet.NormalVerified;
            string thresholdsFile = options["--thresholds"];
            Thresholds thresholds = Thresholds.Parse(File.ReadAllText(thresholdsFile));
            Dictionary<string, string> packFiles = Directory.GetFiles(options["--packs"], "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            using (PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), new NoDiagnostics()))
            {
                if (packs.LoadFailures.Count > 0)
                {
                    error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                    return 1;
                }

                LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
                IReadOnlyList<CorpusDocument> documents = Corpus.Read(options["--corpus"], split);
                output.WriteLine($"{documents.Count} documents of the {options["--split"]} split.");
                CorpusTypoList? corpusTypos = options.TryGetValue("--corpus-typos", out string? corpusTyposDirectory) ? CorpusTypoList.Load(corpusTyposDirectory) : null;
                IReadOnlyList<RealTypoDocument>? realTypos = options.TryGetValue("--real-typos", out string? realTyposDirectory) ? RealTypoCorpus.Read(realTyposDirectory, split) : null;
                if (realTypos is not null)
                {
                    output.WriteLine($"{realTypos.Count} real-typo documents of the {options["--split"]} split.");
                }

                IReadOnlyList<CorpusDocument>? phrases = options.TryGetValue("--phrases", out string? phrasesDirectory) ? Corpus.ReadAll(phrasesDirectory) : null;
                CorpusResult corpus = Evaluation.Run(documents, new EvalSetup(installed, packs, thresholds, set) { CorpusTypos = corpusTypos ?? CorpusTypoList.Empty }, realTypos, phrases, options.ContainsKey("--messages"), options.ContainsKey("--typo-phrases"), options.ContainsKey("--key-times"), options.ContainsKey("--space-slips"), options.ContainsKey("--same-script"));
                GoldenResult? golden = options.TryGetValue("--golden", out string? goldenFile)
                    ? GoldenRegression.Run(GoldenRegression.ReadFile(goldenFile), GoldenRegression.OnPacks(packs, thresholds))
                    : null;
                GoldenResult? regression = options.TryGetValue("--regression", out string? regressionDirectory)
                    ? GoldenRegression.Run(GoldenRegression.ReadDirectory(regressionDirectory), GoldenRegression.OnPacks(packs, thresholds))
                    : null;
                report = new EvalReport(
                    new EvalInputs(split, [.. packFiles.OrderBy(pack => pack.Key, StringComparer.Ordinal).Select(pack => (pack.Key, Sha256(pack.Value)))], Sha256(thresholdsFile), set, corpusTypos?.Sha256),
                    corpus,
                    golden,
                    regression);
                timing = corpus.Timing;
            }

            string outDirectory = options["--out"];
            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "report.json"), ReportWriter.Json(report));
            File.WriteAllText(Path.Combine(outDirectory, "report.md"), ReportWriter.Markdown(report));
            File.WriteAllText(Path.Combine(outDirectory, "timing.json"), ReportWriter.TimingJson(timing));
            File.WriteAllText(Path.Combine(outDirectory, "timing.md"), ReportWriter.TimingMarkdown(timing));
            output.WriteLine($"Reports written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// <c>misses</c> (ticket 059): types the split's documents as <c>run</c> does and writes the tokens behind each miss into
    /// <c>misses.tsv</c>, with their counts by kind, direction and reason in <c>misses.md</c>. The listing holds the corpus's
    /// text: it goes only into the output directory (ADR-0011).
    /// </summary>
    private static int ListMisses(Dictionary<string, string?> options, TextWriter output, TextWriter error)
    {
        try
        {
            CorpusSplit split = options["--split"] == "calibration" ? CorpusSplit.Calibration : CorpusSplit.Gate;
            EvalSet set = options.GetValueOrDefault("--set") is { } setName ? _sets[setName] : EvalSet.NormalVerified;
            Thresholds thresholds = Thresholds.Parse(File.ReadAllText(options["--thresholds"]!));
            Dictionary<string, string> packFiles = Directory.GetFiles(options["--packs"]!, "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            IReadOnlyList<Miss> misses;
            using (PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), new NoDiagnostics()))
            {
                if (packs.LoadFailures.Count > 0)
                {
                    error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                    return 1;
                }

                LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
                IReadOnlyList<CorpusDocument> documents = Corpus.Read(options["--corpus"]!, split);
                output.WriteLine($"{documents.Count} documents of the {options["--split"]} split.");
                CorpusTypoList corpusTypos = options.GetValueOrDefault("--corpus-typos") is { } corpusTyposDirectory ? CorpusTypoList.Load(corpusTyposDirectory) : CorpusTypoList.Empty;
                misses = Misses.Find(documents, new EvalSetup(installed, packs, thresholds, set) { CorpusTypos = corpusTypos });
            }

            string outDirectory = options["--out"]!;
            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "misses.tsv"), MissesWriter.Tsv(misses));
            File.WriteAllText(Path.Combine(outDirectory, "misses.md"), MissesWriter.Summary(misses));
            output.WriteLine($"{misses.Count} misses written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// <c>short-words</c> (ticket 038): measures each word of 1–2 letters of each pack in each other installed layout
    /// (<see cref="ShortWords"/>) on the split's documents of the corpus and of the authored sets (clean text only), and writes
    /// <c>short-words.md</c>, <c>short-words.tsv</c> and <c>blocked-short-words.md</c> (ticket 112). The report holds corpus words of 1–2 letters: it goes only into the
    /// output directory (ADR-0011).
    /// </summary>
    private static int ListShortWords(Dictionary<string, string?> options, TextWriter output, TextWriter error)
    {
        try
        {
            string split = options["--split"]!;
            CorpusSplit corpusSplit = split == "calibration" ? CorpusSplit.Calibration : CorpusSplit.Gate;
            Dictionary<string, string> packFiles = Directory.GetFiles(options["--packs"]!, "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            IReadOnlyList<CorpusDocument> documents = Corpus.Read(options["--corpus"]!, corpusSplit);
            IReadOnlyList<CorpusDocument> authored = options.GetValueOrDefault("--authored") is { } authoredDirectory ? Corpus.Read(authoredDirectory, corpusSplit) : [];
            IReadOnlyList<ShortWordRendering> rows;
            IReadOnlyList<BlockedShortWord> blocked;
            using (PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), new NoDiagnostics()))
            {
                if (packs.LoadFailures.Count > 0)
                {
                    error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                    return 1;
                }

                LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
                output.WriteLine($"{documents.Count} corpus and {authored.Count} authored documents of the {split} split.");
                rows = ShortWords.Measure(installed, packs, documents, authored);
                blocked = ShortWords.MeasureBlocked(installed, packs, documents, authored);
            }

            (string, string)[] shas = [.. packFiles.OrderBy(pack => pack.Key, StringComparer.Ordinal).Select(pack => (pack.Key, Sha256(pack.Value)))];
            string outDirectory = options["--out"]!;
            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "short-words.md"), ShortWordsWriter.Markdown(rows, split, shas, documents.Count, authored.Count));
            File.WriteAllText(Path.Combine(outDirectory, "short-words.tsv"), ShortWordsWriter.Tsv(rows));
            File.WriteAllText(Path.Combine(outDirectory, "blocked-short-words.md"), ShortWordsWriter.BlockedMarkdown(blocked));
            output.WriteLine($"{rows.Count} short-word renderings written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// <c>blocked-words</c> (ticket 123): measures the words the current layout's lexicon blocks (<see cref="BlockedWords"/>) on
    /// every document of the corpus and of the authored sets (clean text only), and writes <c>blocked-words.md</c> and
    /// <c>blocked-words.tsv</c>, only into the output directory (ADR-0011).
    /// </summary>
    private static int ListBlockedWords(Dictionary<string, string?> options, TextWriter output, TextWriter error)
    {
        try
        {
            Thresholds thresholds = Thresholds.Parse(File.ReadAllText(options["--thresholds"]!));
            Dictionary<string, string> packFiles = Directory.GetFiles(options["--packs"]!, "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            IReadOnlyList<CorpusDocument> documents = Corpus.ReadAll(options["--corpus"]!);
            IReadOnlyList<CorpusDocument> authored = options.GetValueOrDefault("--authored") is { } authoredDirectory ? Corpus.ReadAll(authoredDirectory) : [];
            IReadOnlyList<BlockedWord> rows;
            using (PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), new NoDiagnostics()))
            {
                if (packs.LoadFailures.Count > 0)
                {
                    error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                    return 1;
                }

                LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
                rows = BlockedWords.Measure(installed, packs, packFiles.ToDictionary(pack => pack.Key, pack => FormsOf(pack.Value), StringComparer.Ordinal), thresholds.Weights, documents, authored);
            }

            string outDirectory = options["--out"]!;
            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "blocked-words.md"), BlockedWordsWriter.Markdown(rows));
            File.WriteAllText(Path.Combine(outDirectory, "blocked-words.tsv"), BlockedWordsWriter.Tsv(rows));
            output.WriteLine($"{rows.Count} blocked words written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>Every form of a pack's lexicon; the pack is open while they are read.</summary>
    private static IEnumerable<string> FormsOf(string packFile)
    {
        using PackReader reader = PackReader.Open(packFile);
        if (reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> lexicon))
        {
            foreach ((string word, _) in LexiconSection.Forms(lexicon))
            {
                yield return word;
            }
        }
    }

    /// <summary>
    /// <c>gate</c> (ticket 054): applies the quality gate (<see cref="QualityGate"/>) to the <c>report.json</c> of the corpora
    /// and of the authored sets, writes its verdict as Markdown (to <paramref name="outFile"/> where given, and the output);
    /// exit 0 passed, 3 failed, 1 the reports cannot be used.
    /// </summary>
    private static int Gate(string corpusReport, string authoredReport, string? outFile, TextWriter output, TextWriter error)
    {
        try
        {
            GateResult result = QualityGate.Evaluate(File.ReadAllText(corpusReport), File.ReadAllText(authoredReport));
            string markdown = QualityGate.Markdown(result);
            if (outFile is not null)
            {
                File.WriteAllText(outFile, markdown);
            }

            output.Write(markdown);
            return result.Passed ? 0 : PerfCommand.Failed;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>The options of <c>run</c>, each given once; <see langword="null"/> for a usage error.</summary>
    private static Dictionary<string, string>? Parse(IReadOnlyList<string> args) =>
        args.Count > 0
        && args[0] == "run"
        && Options(args, _required, _optional, ["--messages", "--typo-phrases", "--key-times", "--space-slips", "--same-script"]) is { } options
        && options["--split"] is "calibration" or "gate"
        && (!options.TryGetValue("--set", out string? set) || _sets.ContainsKey(set!))
            ? options.ToDictionary(option => option.Key, option => option.Value ?? string.Empty, StringComparer.Ordinal)
            : null;

    /// <summary>
    /// The options of a corpus command: each required one and each optional one given once with a value, each flag given
    /// once without; <see langword="null"/> for a usage error.
    /// </summary>
    private static Dictionary<string, string?>? Options(IReadOnlyList<string> args, string[] required, string[] optional, string[]? flags = null)
    {
        flags ??= [];
        var options = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (int i = 1; i < args.Count; i++)
        {
            if (flags.Contains(args[i]))
            {
                if (!options.TryAdd(args[i], null))
                {
                    return null;
                }
            }
            else if ((required.Contains(args[i]) || optional.Contains(args[i])) && i + 1 < args.Count && options.TryAdd(args[i], args[i + 1]))
            {
                i++;
            }
            else
            {
                return null;
            }
        }

        return required.All(options.ContainsKey) ? options : null;
    }

    /// <summary>A count given as an option: its default when not given, <see langword="null"/> when it is no positive number.</summary>
    private static int? Positive(string? value, int defaultValue) =>
        value is null ? defaultValue
        : int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int count) && count > 0 ? count
        : null;

    private static int UsageError(TextWriter error)
    {
        error.WriteLine(Usage);
        return 2;
    }

    internal static string Sha256(string file)
    {
        using FileStream stream = File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Pack load failures are listed by the provider; nothing else is counted.</summary>
    internal sealed class NoDiagnostics : IDiagnosticsSink
    {
        public void Count<TEvent>(TEvent diagnostic)
            where TEvent : struct, Enum
        {
        }

        public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
            where TMetric : struct, Enum
        {
        }
    }
}
