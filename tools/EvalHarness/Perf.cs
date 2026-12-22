using System.Globalization;
using System.Text;
using System.Text.Json;

namespace EvalHarness;

/// <summary>One measured quantity of a perf run (ticket 053): the median, lowest and highest of its rounds.</summary>
/// <param name="Name">The metric's name, e.g. <c>decision.p99</c>.</param>
/// <param name="Unit">Its unit: <c>ns</c>, <c>us</c>, <c>ms</c> or <c>MB</c>. Lower is better for every metric.</param>
/// <param name="Median">The median over the rounds.</param>
/// <param name="Min">The lowest round.</param>
/// <param name="Max">The highest round.</param>
internal sealed record PerfMetric(string Name, string Unit, double Median, double Min, double Max);

/// <summary>What a perf run measured, and on what (ticket 053; the format of <c>perf.json</c>).</summary>
/// <param name="RunnerClass">The class of machine it ran on, as given (<c>--runner-class</c>): only runs of one class compare.</param>
/// <param name="Runs">The measured rounds (N), after one warm-up round.</param>
/// <param name="WordsPerLanguage">The words of each language's slice of the gate split.</param>
/// <param name="Packs">The SHA-256 of each pack, by language.</param>
/// <param name="Thresholds">The SHA-256 of the thresholds file.</param>
/// <param name="Metrics">The metrics, in a fixed order.</param>
internal sealed record PerfResult(
    string RunnerClass,
    int Runs,
    int WordsPerLanguage,
    IReadOnlyList<(string Language, string Sha256)> Packs,
    string Thresholds,
    IReadOnlyList<PerfMetric> Metrics);

/// <summary>How a metric compares with the baseline.</summary>
internal enum PerfVerdict
{
    /// <summary>Within 20 % of the baseline and within its budget.</summary>
    Pass,

    /// <summary>More than 20 % above the baseline.</summary>
    Regression,

    /// <summary>At or above its absolute budget (ARCHITECTURE §11.2), whatever the baseline.</summary>
    OverBudget,
}

/// <summary>One row of a comparison.</summary>
/// <param name="Metric">The metric's name.</param>
/// <param name="Unit">Its unit.</param>
/// <param name="Baseline">The baseline's median (of pairs: the median of the baselines' medians; a maximum's lowest, ADR-0052).</param>
/// <param name="Current">The current run's median (of pairs: the median of the current runs' medians; a maximum's lowest).</param>
/// <param name="Change">The change from the baseline, as a fraction (0.25 is 25 % slower): of one pair, or the median over
/// the pairs (ADR-0039); of a maximum, between the two values shown (ADR-0052).</param>
/// <param name="Budget">Its absolute budget, if it has one: the value must stay below it.</param>
/// <param name="Verdict">The verdict.</param>
internal sealed record PerfRow(string Metric, string Unit, double Baseline, double Current, double Change, double? Budget, PerfVerdict Verdict);

/// <summary>A current run compared with the baseline.</summary>
/// <param name="RunnerClass">The runner class of both.</param>
/// <param name="Rows">One row per metric of the baseline, in its order.</param>
/// <param name="Notes">What differs in the inputs (packs, thresholds, slice, rounds): the comparison still holds, but says so.</param>
/// <param name="Pairs">How many pairs of runs were compared (ADR-0039); 1 for ticket 053's comparison.</param>
internal sealed record PerfComparison(string RunnerClass, IReadOnlyList<PerfRow> Rows, IReadOnlyList<string> Notes, int Pairs = 1)
{
    /// <summary>Whether every metric passed.</summary>
    internal bool Passed => Rows.All(row => row.Verdict == PerfVerdict.Pass);
}

/// <summary>
/// The perf comparator (ticket 053; ADR-0023): a metric fails when its median is more than 20 % above the baseline's, or at
/// or above its absolute budget (the decision's p99 under 5 ms, ARCHITECTURE §11.2). Only runs of one runner class compare.
/// </summary>
internal static class PerfComparator
{
    /// <summary>The largest change from the baseline that passes (ADR-0023): 20 %.</summary>
    internal const double MaxRegression = 0.20;

    /// <summary>The absolute budgets, by metric (ARCHITECTURE §11.2): the value must stay below.</summary>
    internal static IReadOnlyDictionary<string, double> Budgets { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["decision.p99"] = 5000,
    };

    /// <summary>Compares a run with the baseline.</summary>
    /// <param name="baseline">The baseline.</param>
    /// <param name="current">The current run.</param>
    /// <returns>The comparison.</returns>
    /// <exception cref="InvalidOperationException">The runs are of other runner classes, or the current run lacks a metric of the baseline.</exception>
    internal static PerfComparison Compare(PerfResult baseline, PerfResult current) => Compare([baseline], [current]);

    /// <summary>
    /// Compares runs measured in pairs (ADR-0039): the i-th baseline (the perf reference) and the i-th current run measured one
    /// after the other on one machine. A metric's change is the median over the pairs of the current run's median divided by
    /// its baseline's, so that the machine's speed, which drifts between pairs, cancels within each; the budget is checked
    /// on the median of the current runs' medians. A maximum is one sample, which a disturbance of the machine only makes
    /// slower: its change is between the lowest value of each side (ADR-0052). One pair is ticket 053's comparison.
    /// </summary>
    /// <param name="baselines">The baselines, in the order measured.</param>
    /// <param name="currents">The current runs, one per baseline.</param>
    /// <returns>The comparison; its notes are of the first pair.</returns>
    /// <exception cref="InvalidOperationException">No pair, unequal counts, runs of other runner classes, or a current run
    /// lacks a metric of its baseline.</exception>
    internal static PerfComparison Compare(IReadOnlyList<PerfResult> baselines, IReadOnlyList<PerfResult> currents)
    {
        ArgumentNullException.ThrowIfNull(baselines);
        ArgumentNullException.ThrowIfNull(currents);
        if (baselines.Count == 0 || baselines.Count != currents.Count)
        {
            throw new InvalidOperationException($"{baselines.Count} baselines and {currents.Count} current runs: the runs compare in pairs, at least one.");
        }

        PerfResult baseline = baselines[0];
        PerfResult current = currents[0];
        foreach (PerfResult run in baselines.Concat(currents).Where(run => run.RunnerClass != baseline.RunnerClass))
        {
            throw new InvalidOperationException(
                $"The baseline was measured on runner class '{baseline.RunnerClass}', a run on '{run.RunnerClass}': only runs of one class compare.");
        }

        List<PerfRow> rows = [];
        foreach (PerfMetric metric in baseline.Metrics)
        {
            double[] baselineMedians = [.. baselines.Select(run => Measured(run, metric.Name, "baseline").Median)];
            double[] currentMedians = [.. currents.Select(run => Measured(run, metric.Name, "run").Median)];
            bool isMaximum = metric.Name.EndsWith(".max", StringComparison.Ordinal);
            double baselineValue = isMaximum ? baselineMedians.Min() : Median(baselineMedians);
            double currentValue = isMaximum ? currentMedians.Min() : Median(currentMedians);
            double change = isMaximum
                ? Change(baselineValue, currentValue)
                : Median([.. baselineMedians.Zip(currentMedians, Change)]);
            double? budget = Budgets.TryGetValue(metric.Name, out double value) ? value : null;
            PerfVerdict verdict = currentValue >= budget ? PerfVerdict.OverBudget
                : change > MaxRegression + 1e-9 ? PerfVerdict.Regression
                : PerfVerdict.Pass;
            rows.Add(new PerfRow(metric.Name, metric.Unit, baselineValue, currentValue, change, budget, verdict));
        }

        List<string> notes = [];
        foreach ((string language, string sha256) in baseline.Packs)
        {
            string? other = current.Packs.FirstOrDefault(pack => pack.Language == language).Sha256;
            if (other != sha256)
            {
                notes.Add(other is null ? $"This run has no {language} pack." : $"The {language} pack differs from the baseline's.");
            }
        }

        if (baseline.Thresholds != current.Thresholds)
        {
            notes.Add("The thresholds file differs from the baseline's.");
        }

        if (baseline.WordsPerLanguage != current.WordsPerLanguage)
        {
            notes.Add($"The slice has {current.WordsPerLanguage:N0} words per language, the baseline's {baseline.WordsPerLanguage:N0}.");
        }

        if (baseline.Runs != current.Runs)
        {
            notes.Add($"This run has {current.Runs} rounds, the baseline {baseline.Runs}.");
        }

        return new PerfComparison(baseline.RunnerClass, rows, notes, baselines.Count);
    }

    private static PerfMetric Measured(PerfResult run, string name, string what) =>
        run.Metrics.FirstOrDefault(candidate => candidate.Name == name)
            ?? throw new InvalidOperationException($"A {what} has no metric '{name}' of the baseline.");

    private static double Change(double before, double after) => before > 0 ? (after / before) - 1 : 0;

    private static double Median(double[] values)
    {
        double[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    /// <summary>The comparison as Markdown, for the job summary.</summary>
    internal static string Markdown(PerfComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        var md = new StringBuilder();
        md.Append("# Performance against the baseline\n\n");
        md.Append(CultureInfo.InvariantCulture, $"**{(comparison.Passed ? "Passed" : "Failed")}.** Runner class `{comparison.RunnerClass}`.{(comparison.Pairs > 1 ? $" {comparison.Pairs} pairs measured in turn on one machine: each change is the median of the pairs' changes, the values the medians (ADR-0039); a maximum (`.max`) compares the lowest process of each side (ADR-0052)." : string.Empty)} A metric fails more than {MaxRegression * 100:0} % above the baseline's median, or at or above its budget (ADR-0023, ARCHITECTURE §11.2).\n\n");
        md.Append("| Metric | Unit | Baseline | Current | Change | Budget | Verdict |\n|---|---|---|---|---|---|---|\n");
        foreach (PerfRow row in comparison.Rows)
        {
            string budget = row.Budget is { } value ? $"< {value.ToString("0.###", CultureInfo.InvariantCulture)}" : string.Empty;
            string verdict = row.Verdict switch
            {
                PerfVerdict.Pass => "pass",
                PerfVerdict.Regression => "regression",
                _ => "over budget",
            };
            md.Append(CultureInfo.InvariantCulture, $"| {row.Metric} | {row.Unit} | {Number(row.Baseline)} | {Number(row.Current)} | {row.Change * 100:+0.0;-0.0;0.0} % | {budget} | {verdict} |\n");
        }

        if (comparison.Notes.Count > 0)
        {
            md.Append('\n');
            foreach (string note in comparison.Notes)
            {
                md.Append(CultureInfo.InvariantCulture, $"- {note}\n");
            }
        }

        return md.ToString();
    }

    /// <summary>A value as the reports write it.</summary>
    internal static string Number(double value) => value.ToString("0.0##", CultureInfo.InvariantCulture);
}

/// <summary>The JSON of a perf run (<c>perf.json</c>), format 1.</summary>
internal static class PerfJson
{
    /// <summary>Writes a result.</summary>
    internal static string Write(PerfResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber("format", 1);
            json.WriteString("runnerClass", result.RunnerClass);
            json.WriteNumber("runs", result.Runs);
            json.WriteNumber("wordsPerLanguage", result.WordsPerLanguage);
            json.WriteStartObject("packs");
            foreach ((string language, string sha256) in result.Packs)
            {
                json.WriteString(language, sha256);
            }

            json.WriteEndObject();
            json.WriteString("thresholds", result.Thresholds);
            json.WriteStartArray("metrics");
            foreach (PerfMetric metric in result.Metrics)
            {
                json.WriteStartObject();
                json.WriteString("name", metric.Name);
                json.WriteString("unit", metric.Unit);
                json.WriteNumber("median", metric.Median);
                json.WriteNumber("min", metric.Min);
                json.WriteNumber("max", metric.Max);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>Reads a result.</summary>
    /// <exception cref="FormatException">The text is no perf result of format 1.</exception>
    internal static PerfResult Parse(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 1)
            {
                throw new FormatException("A perf result of another format than 1.");
            }

            string runnerClass = root.GetProperty("runnerClass").GetString() ?? string.Empty;
            int runs = root.GetProperty("runs").GetInt32();
            int words = root.GetProperty("wordsPerLanguage").GetInt32();
            if (runnerClass.Length == 0 || runs < 1 || words < 1)
            {
                throw new FormatException("A perf result needs a runner class, at least one round and one word.");
            }

            List<(string Language, string Sha256)> packs = [.. root.GetProperty("packs").EnumerateObject().Select(pack => (pack.Name, pack.Value.GetString()!))];
            string thresholds = root.GetProperty("thresholds").GetString()!;
            List<PerfMetric> metrics = [];
            foreach (JsonElement metric in root.GetProperty("metrics").EnumerateArray())
            {
                var read = new PerfMetric(
                    metric.GetProperty("name").GetString()!,
                    metric.GetProperty("unit").GetString()!,
                    metric.GetProperty("median").GetDouble(),
                    metric.GetProperty("min").GetDouble(),
                    metric.GetProperty("max").GetDouble());
                if (read.Name.Length == 0 || read.Unit.Length == 0 || !(read.Min >= 0 && read.Min <= read.Median && read.Median <= read.Max && double.IsFinite(read.Max)))
                {
                    throw new FormatException($"The perf metric '{read.Name}' is invalid.");
                }

                metrics.Add(read);
            }

            return new PerfResult(runnerClass, runs, words, packs, thresholds, metrics);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentNullException or NullReferenceException)
        {
            throw new FormatException($"No perf result: {exception.Message}", exception);
        }
    }
}

/// <summary>
/// The measurements of a perf run (ticket 053): over a slice of the gate split, typed as <c>run</c> types it on the real
/// packs, the decision's latency; over the slice's words in every pack, a lexicon lookup's and a character-model query's;
/// the time to open each pack through the app's provider; the memory of the three packs loaded; and, per language, the
/// typo stage's generation and lookups for each core of 5 letters or more, p99 and maximum (ticket 081; reported, compared
/// once the perf reference has them).
/// </summary>
internal static class PerfMeasurement
{
    /// <summary>The metrics a run reports, in order, for the packs' languages.</summary>
    internal static IReadOnlyList<string> MetricNames(IReadOnlyList<string> languages) =>
    [
        "decision.p50",
        "decision.p99",
        "lexiconLookup.mean",
        "charModelQuery.mean",
        .. languages.Select(language => $"packOpen.{language}"),
        "memory.threePacks",
        .. languages.SelectMany(language => new[] { $"typoCandidates.{language}.p99", $"typoCandidates.{language}.max" }),
    ];

    /// <summary>
    /// The slice of each language: every k-th document, in the corpus's order, with k the language's words divided by the
    /// words asked (at least 1), so that every source of the corpus is in it.
    /// </summary>
    internal static IReadOnlyList<CorpusDocument> Slice(IReadOnlyList<CorpusDocument> documents, int wordsPerLanguage)
    {
        ArgumentNullException.ThrowIfNull(documents);
        List<CorpusDocument> slice = [];
        foreach (IGrouping<string, CorpusDocument> language in documents.GroupBy(document => document.Language, StringComparer.Ordinal))
        {
            CorpusDocument[] ofLanguage = [.. language];
            int stride = Math.Max(1, ofLanguage.Sum(document => Corpus.Tokens(document.Text).Count) / wordsPerLanguage);
            slice.AddRange(ofLanguage.Where((_, index) => index % stride == 0));
        }

        return slice;
    }
}
