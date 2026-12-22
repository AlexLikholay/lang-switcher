using System.Diagnostics;
using System.Globalization;
using System.Text;
using LangPackBuilder;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// <c>eval perf</c> and <c>eval perf-check</c> (ticket 053): the engine-side performance measurements and the comparator of
/// the perf gate (ADR-0023). <c>perf</c> measures one warm-up round, then N rounds, and writes the median, lowest and highest
/// round of each metric to <c>perf.json</c> and <c>perf.md</c>; <c>perf-check</c> compares a <c>perf.json</c> with a
/// baseline, or runs measured in pairs with the perf reference's (ADR-0039). Exit codes: 0 done (or passed), 1 the inputs cannot be used, 2 a usage error,
/// 3 the comparison failed.
/// </summary>
internal static class PerfCommand
{
    /// <summary>The exit code of a failed comparison.</summary>
    internal const int Failed = 3;

    /// <summary>How often each pack is opened in a round; the round's value is the median.</summary>
    private const int PackOpens = 5;

    /// <summary>How often the probes are looked up in a round; the round's value is the median pass.</summary>
    private const int Passes = 5;

    /// <summary>Measures and writes <c>perf.json</c> and <c>perf.md</c>.</summary>
    internal static int Measure(
        string corpus, string packsDirectory, string thresholdsFile, string runnerClass, string outDirectory, int runs, int words, TextWriter output, TextWriter error)
    {
        try
        {
            Thresholds thresholds = Thresholds.Parse(File.ReadAllText(thresholdsFile));
            SortedDictionary<string, string> packFiles = new(
                Directory.GetFiles(packsDirectory, "*.lspack").ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal),
                StringComparer.Ordinal);
            IReadOnlyList<CorpusDocument> slice = PerfMeasurement.Slice(Corpus.Read(corpus, CorpusSplit.Gate), words);
            string[] probes = [.. slice.SelectMany(document => Corpus.Tokens(document.Text)).Select(Core).Where(core => core.Length > 0)];
            Dictionary<string, string[]> typoProbes = TypoProbes(slice);
            output.WriteLine($"{slice.Count} documents of the gate split, {probes.Length} words; 1 warm-up round and {runs} measured.");

            List<Dictionary<string, double>> rounds = [];
            int metCollections = 0;
            for (int round = 0; round <= runs; round++)
            {
                (Dictionary<string, double> measured, int met) = Round(packFiles, thresholds, slice, probes, typoProbes);
                if (round > 0)
                {
                    rounds.Add(measured);
                    metCollections += met;
                }
            }

            string[] languages = [.. packFiles.Keys];
            var result = new PerfResult(
                runnerClass,
                runs,
                words,
                [.. packFiles.Select(pack => (pack.Key, Cli.Sha256(pack.Value)))],
                Cli.Sha256(thresholdsFile),
                [.. PerfMeasurement.MetricNames(languages).Select(name => Summary(name, rounds.Select(round => round[name]).ToArray()))]);
            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "perf.json"), PerfJson.Write(result));
            File.WriteAllText(Path.Combine(outDirectory, "perf.md"), Markdown(result, slice.Count, probes.Length, metCollections));
            output.WriteLine($"perf.json and perf.md written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>Compares a run with the baseline; writes the Markdown to <paramref name="outFile"/> when given, and to the output.</summary>
    /// <remarks>Each of <paramref name="baselineFile"/> and <paramref name="currentFile"/> may be a comma-separated list of files
    /// measured in pairs, in turn (ADR-0039).</remarks>
    internal static int Check(string baselineFile, string currentFile, string? outFile, TextWriter output, TextWriter error)
    {
        try
        {
            PerfComparison comparison = PerfComparator.Compare(Read(baselineFile), Read(currentFile));
            string markdown = PerfComparator.Markdown(comparison);
            if (outFile is not null)
            {
                File.WriteAllText(outFile, markdown);
            }

            output.Write(markdown);
            return comparison.Passed ? 0 : Failed;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }

        static PerfResult[] Read(string files) => [.. files.Split(',').Select(file => PerfJson.Parse(File.ReadAllText(file)))];
    }

    /// <summary>One round: every metric, by name, and how many of its typo-candidate timings a background collection met.</summary>
    private static (Dictionary<string, double> Metrics, int MetCollections) Round(
        SortedDictionary<string, string> packFiles, Thresholds thresholds, IReadOnlyList<CorpusDocument> slice, string[] probes, Dictionary<string, string[]> typoProbes)
    {
        var round = new Dictionary<string, double>(StringComparer.Ordinal);
        int metCollections = 0;

        // Memory: the pages of the packs' mappings resident after the load (its body checksum reads them all) and the managed
        // heap's growth, the three packs loaded together (ADR-0023 measures the app's working set; this is the packs' share).
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long managed = GC.GetTotalMemory(forceFullCollection: true);
        using (PackLexiconProvider packs = Load(packFiles))
        {
            // Elsewhere the working set's growth is no measure: Windows trims the working set at any time, so it can shrink
            // while the packs load and give a negative metric (seen on windows-latest). The body checksum reads every page
            // of each mapping, so the files' sizes are what is resident after the load, as /proc/self/smaps tells on Linux.
            long mapped = OperatingSystem.IsLinux()
                ? packFiles.Values.Sum(file => PackReport.ResidentBytes(File.ReadLines("/proc/self/smaps"), Path.GetFullPath(file)))
                : packFiles.Values.Sum(file => new FileInfo(file).Length);
            long heap = GC.GetTotalMemory(forceFullCollection: true) - managed;
            round["memory.threePacks"] = Math.Round((mapped + Math.Max(0, heap)) / (1024.0 * 1024.0), 3);

            LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
            List<TimeSpan> decisions = Evaluation.Run(slice, new EvalSetup(installed, packs, thresholds)).Timing.Decisions;
            double[] decisionUs = [.. decisions.Select(decision => decision.TotalMicroseconds)];
            round["decision.p50"] = Percentile(decisionUs, 0.50);
            round["decision.p99"] = Percentile(decisionUs, 0.99);

            ILexicon[] lexicons = [.. packFiles.Keys.Select(language => packs.LexiconFor(language)!)];
            ICharModel[] models = [.. packFiles.Keys.Select(language => packs.CharModelFor(language)!)];
            round["lexiconLookup.mean"] = MeanNanoseconds(probes, lexicons, static (lexicon, word) => lexicon.TryGetFrequency(word, out _));
            round["charModelQuery.mean"] = MeanNanoseconds(probes, models, static (model, word) => model.LogProb(word) < 0);

            // Ticket 081: the typo stage's generation and lookups per token (ADR-0035 budgets the stage at 1 ms p99, RISKS R29).
            foreach (string language in packFiles.Keys)
            {
                (double[] typo, bool met) = TypoCandidatesMicroseconds(typoProbes.GetValueOrDefault(language, []), packs, language);
                metCollections += met ? 1 : 0;
                round[$"typoCandidates.{language}.p99"] = Percentile(typo, 0.99);
                round[$"typoCandidates.{language}.max"] = Math.Round(typo.Max(), 3);
            }
        }

        foreach ((string language, string file) in packFiles)
        {
            Dictionary<string, string> one = new(StringComparer.Ordinal) { [language] = file };
            double[] opens = new double[PackOpens];
            for (int i = 0; i < PackOpens; i++)
            {
                long start = Stopwatch.GetTimestamp();
                Load(one).Dispose();
                opens[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }

            round[$"packOpen.{language}"] = Median(opens);
        }

        return (round, metCollections);
    }

    /// <summary>
    /// The mean time of one call, in nanoseconds: every probe in each of the packs' structures, timed as a whole pass (a call
    /// takes about as long as reading the clock, so single calls are not timed); the median of <see cref="Passes"/> passes.
    /// </summary>
    private static double MeanNanoseconds<T>(string[] probes, T[] structures, Func<T, string, bool> call)
    {
        if (probes.Length == 0)
        {
            throw new InvalidOperationException("Nothing was measured: the slice has no words.");
        }

        double[] passes = new double[Passes];
        int hits = 0;
        for (int pass = 0; pass < Passes; pass++)
        {
            long start = Stopwatch.GetTimestamp();
            foreach (string probe in probes)
            {
                foreach (T structure in structures)
                {
                    hits += call(structure, probe) ? 1 : 0;
                }
            }

            long elapsed = Stopwatch.GetTimestamp() - start;
            passes[pass] = elapsed * 1e9 / Stopwatch.Frequency / (probes.Length * structures.Length);
        }

        GC.KeepAlive(hits);
        return Median(passes);
    }

    /// <summary>
    /// The cores the typo stage would edit (ticket 081), by language: of the slice's documents of each language, every token's
    /// core of 5 letters (Unicode scalars) or more. Generation costs the same for a word as for a misspelling of it.
    /// </summary>
    private static Dictionary<string, string[]> TypoProbes(IReadOnlyList<CorpusDocument> slice) =>
        slice.GroupBy(document => document.Language, StringComparer.Ordinal).ToDictionary(
            language => language.Key,
            language => language.SelectMany(document => Corpus.Tokens(document.Text)).Select(Core).Where(core => core.EnumerateRunes().Count() >= 5).ToArray(),
            StringComparer.Ordinal);

    /// <summary>
    /// The time of each core's typo candidates in a language's pack, in microseconds, timed one by one, and whether a
    /// background collection met the timing (ticket 111).
    /// </summary>
    private static (double[] Durations, bool MetCollection) TypoCandidatesMicroseconds(string[] cores, PackLexiconProvider packs, string language)
    {
        if (cores.Length == 0)
        {
            throw new InvalidOperationException($"Nothing was measured: the slice has no {language} word of 5 letters or more.");
        }

        var generator = new TypoCandidates(packs.LanguageInfoFor(language)!);
        ILexicon lexicon = packs.LexiconFor(language)!;
        double[] durations = new double[cores.Length];
        int found = 0;
        bool met = QuietTiming.MetBackgroundCollection(() =>
        {
            for (int i = 0; i < cores.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                found += generator.Of(cores[i], lexicon, Evaluation.NoUserData.Instance, language).Count;
                durations[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            }
        });

        GC.KeepAlive(found);
        return (durations, met);
    }

    private static PackLexiconProvider Load(IReadOnlyDictionary<string, string> packFiles)
    {
        PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), new Cli.NoDiagnostics());
        if (packs.LoadFailures.Count > 0)
        {
            packs.Dispose();
            throw new InvalidOperationException($"Packs rejected: {string.Join(", ", packs.LoadFailures.Keys.Order(StringComparer.Ordinal))}.");
        }

        return packs;
    }

    /// <summary>A token's core as the lexicon and the model see it: without the characters that are no letters at its ends.</summary>
    private static string Core(string token)
    {
        int start = 0;
        int end = token.Length;
        while (start < end && !char.IsLetter(token[start]))
        {
            start++;
        }

        while (end > start && !char.IsLetter(token[end - 1]))
        {
            end--;
        }

        return token[start..end];
    }

    /// <summary>The nearest-rank percentile, rounded to 3 decimals.</summary>
    private static double Percentile(double[] values, double share)
    {
        if (values.Length == 0)
        {
            throw new InvalidOperationException("Nothing was measured: the slice has no words.");
        }

        double[] sorted = [.. values.Order()];
        return Math.Round(sorted[Math.Clamp((int)Math.Ceiling(share * sorted.Length), 1, sorted.Length) - 1], 3);
    }

    private static double Median(double[] values)
    {
        double[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;
        return Math.Round(sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2, 3);
    }

    private static PerfMetric Summary(string name, double[] rounds)
    {
        string unit = name.StartsWith("packOpen.", StringComparison.Ordinal) ? "ms"
            : name.StartsWith("memory.", StringComparison.Ordinal) ? "MB"
            : name.EndsWith(".mean", StringComparison.Ordinal) ? "ns"
            : "us";
        return new PerfMetric(name, unit, Median(rounds), rounds.Min(), rounds.Max());
    }

    private static string Markdown(PerfResult result, int documents, int words, int metCollections)
    {
        var md = new StringBuilder();
        md.Append("# EvalHarness performance\n\n");
        md.Append(CultureInfo.InvariantCulture, $"Runner class `{result.RunnerClass}`; {result.Runs} rounds after one warm-up; {documents:N0} documents of the gate split ({words:N0} words, about {result.WordsPerLanguage:N0} per language). Each value is the median of the rounds; spread = (highest − lowest) / median.\n\n");
        md.Append("| Metric | Unit | Median | Lowest | Highest | Spread |\n|---|---|---|---|---|---|\n");
        foreach (PerfMetric metric in result.Metrics)
        {
            double spread = metric.Median > 0 ? (metric.Max - metric.Min) / metric.Median * 100 : 0;
            md.Append(CultureInfo.InvariantCulture, $"| {metric.Name} | {metric.Unit} | {PerfComparator.Number(metric.Median)} | {PerfComparator.Number(metric.Min)} | {PerfComparator.Number(metric.Max)} | {spread:0.0} % |\n");
        }

        int timings = result.Runs * result.Packs.Count;
        md.Append(CultureInfo.InvariantCulture, $"\nA background collection ran in {metCollections} of {timings} typo-candidate timings.\n");
        return md.ToString();
    }
}
