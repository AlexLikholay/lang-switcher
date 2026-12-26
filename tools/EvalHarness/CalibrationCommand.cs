using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// <c>eval calibrate --corpus &lt;dir&gt; --authored &lt;dir&gt; --packs &lt;dir&gt; --out &lt;dir&gt; [--corpus-typos &lt;dir&gt;]</c> (ticket 052): records the
/// calibration split of the corpus (clean and broken) and of the authored sets (clean only, pooled with the clean text of
/// their language) through the real engine on the packs, checks that a replay under the recording's thresholds decides
/// every token as the engine did, calibrates (<see cref="Calibrator"/>); then (ticket 084) records the typo modes with the
/// layout sets found (<see cref="TypoRecording"/>), checks its replay alike, calibrates the edit weight and the typo and
/// combined sets (<see cref="TypoCalibrator"/>, with the corpus typo list where given, ADR-0041), and writes
/// <c>thresholds.json</c> (format 3, with its provenance) and <c>calibration.md</c>, both identical for identical inputs. Exit codes: 0 done (whether or not the
/// targets were met: the report says), 1 the inputs cannot be used or the replay differs from the engine.
/// </summary>
internal static class CalibrationCommand
{
    /// <summary>The calibrator's version, in the provenance: the ticket and a revision of its method.</summary>
    internal const string Version = "117.1";

    /// <summary>The most recordings of the corpus.</summary>
    internal const int MaxRecordings = 4;

    /// <summary>Whether two thresholds have the same weights and sets.</summary>
    internal static bool SameValues(Thresholds a, Thresholds b) =>
        a.Weights == b.Weights && a.NormalVerified == b.NormalVerified && a.NormalUnverified == b.NormalUnverified
        && a.StrictVerified == b.StrictVerified && a.StrictUnverified == b.StrictUnverified && a.Pair == b.Pair && a.ShortVerified == b.ShortVerified && a.Typo == b.Typo;

    /// <summary>Runs the command.</summary>
    internal static int Run(string corpusDirectory, string authoredDirectory, string packDirectory, string outDirectory, string? corpusTyposDirectory, TextWriter output, TextWriter error)
    {
        try
        {
            Dictionary<string, string> packFiles = Directory.GetFiles(packDirectory, "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            using PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), NoDiagnostics.Instance);
            if (packs.LoadFailures.Count > 0)
            {
                error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                return 1;
            }

            LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
            IReadOnlyList<CorpusDocument> documents = Corpus.Read(corpusDirectory, CorpusSplit.Calibration);
            IReadOnlyList<CorpusDocument> authored = Corpus.Read(authoredDirectory, CorpusSplit.Calibration);
            CorpusTypoList corpusTypos = corpusTyposDirectory is null ? CorpusTypoList.Empty : CorpusTypoList.Load(corpusTyposDirectory);
            var corpora = new Dictionary<string, string>(StringComparer.Ordinal) { ["corpus"] = DirectoryHash(corpusDirectory), ["authored"] = DirectoryHash(authoredDirectory) };
            if (corpusTyposDirectory is not null)
            {
                corpora["corpusTypos"] = corpusTypos.Sha256;
            }

            var provenance = new ThresholdsProvenance(
                Version,
                "calibration",
                packFiles.ToDictionary(pack => pack.Key, pack => Cli.Sha256(pack.Value), StringComparer.Ordinal),
                corpora,
                "not calibrated yet");

            // The engine's own conversions change what it sees after them in mixed text (a switched token converted), so
            // the corpus is recorded again with the thresholds calibrated on it, until they repeat.
            Thresholds recordWith = Recording.Thresholds;
            List<Thresholds> recordings = [];
            RecordedCorpus corpus;
            CalibrationResult result;
            Thresholds thresholds;
            while (true)
            {
                output.WriteLine($"Recording {documents.Count} corpus and {authored.Count} authored documents of the calibration split ({recordings.Count + 1}).");
                corpus = Recording.Record(documents, authored, installed, packs, recordWith);
                recordings.Add(recordWith);
                long mismatches = Replay.Mismatches(corpus, recordWith);
                if (mismatches > 0)
                {
                    error.WriteLine($"The replay decides {mismatches} decisions otherwise than the engine: no calibration.");
                    return 1;
                }

                output.WriteLine($"{corpus.Runs.Sum(run => run.Decisions.Length)} decisions recorded, {corpus.ScoredDecisions} scored; the replay decides each as the engine did. Calibrating.");
                result = Calibrator.Calibrate(corpus, ThresholdGrid.Default);
                thresholds = result.ThresholdsWith(provenance);
                if (recordings.Count == MaxRecordings || SameValues(thresholds, recordWith))
                {
                    break;
                }

                recordWith = thresholds;
            }

            // Ticket 084: the typo modes, recorded with the layout sets found.
            if (CalibrateTypos(documents, authored, installed, packs, thresholds, corpusTypos, output, error) is not var (typoCorpus, typoResult))
            {
                return 1;
            }

            Thresholds calibrated = typoResult.With(thresholds);

            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "thresholds.json"), calibrated.ToJson());
            File.WriteAllText(Path.Combine(outDirectory, "calibration.md"), Report(corpus, result, thresholds, recordings) + TypoReport(typoCorpus, typoResult));
            output.WriteLine($"Calibrated thresholds written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// The SHA-256 of a corpus directory: of its <c>&lt;language&gt;/&lt;file&gt;.txt</c> paths, each with its file's SHA-256, one per
    /// line in ordinal order.
    /// </summary>
    internal static string DirectoryHash(string directory)
    {
        var lines = new StringBuilder();
        foreach (string file in Directory.GetFiles(directory, "*.txt", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal))
        {
            lines.Append(file).Append(' ').Append(Cli.Sha256(Path.Combine(directory, file))).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(lines.ToString())));
    }

    /// <summary>The calibration report: what was searched, what was chosen, and its metrics on the calibration split.</summary>
    internal static string Report(RecordedCorpus corpus, CalibrationResult result, Thresholds thresholds, IReadOnlyList<Thresholds> recordings)
    {
        var md = new StringBuilder();
        Line(md, "# Calibration report");
        Line(md);
        Line(md, $"Calibrator {Version}, calibration split. Packs: {string.Join(", ", thresholds.Provenance!.Packs.OrderBy(pack => pack.Key, StringComparer.Ordinal).Select(pack => $"{pack.Key} `{pack.Value}`"))}. Corpora: {string.Join(", ", thresholds.Provenance.Corpora.OrderBy(hash => hash.Key, StringComparer.Ordinal).Select(hash => $"{hash.Key} `{hash.Value}`"))}.");
        Line(md);
        Line(md, $"Recordings: {recordings.Count} (at most {MaxRecordings}). The first with every weight 1 and the lowest thresholds, each later one with the thresholds calibrated on the one before; the last calibration is the result{(SameValues(thresholds, recordings[^1]) ? ", the same thresholds as its recording's" : ", which differs from its recording's thresholds: the recordings did not settle")}.");
        Line(md);
        Line(md, $"Recorded: {corpus.Runs.Sum(run => run.Decisions.Length):N0} decisions, {corpus.ScoredDecisions:N0} of them scored; replayed under the recording's thresholds, every one is decided as the engine decided it.");
        Line(md);
        Line(md, "| Language | Clean words |");
        Line(md, "|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            Line(md, $"| {corpus.Languages[l]} | {corpus.CleanWords[l]:N0} |");
        }

        Line(md);
        Line(md, "## Chosen");
        Line(md);
        ScoringWeights weights = result.Chosen.Weights;
        Line(md, $"Weights: lexiconFrequency {N(weights.LexiconFrequency)}, charModel {N(weights.CharModel)}, contextPrior {N(weights.ContextPrior)}, userLexicon {N(weights.UserLexicon)} (not calibrated: no corpus has user data); the edit weight is the typo calibration's (below).");
        Line(md);
        Line(md, "| Set | act | margin | Targets met on the calibration split |");
        Line(md, "|---|---|---|---|");
        Line(md, $"| normal.verified | {N(result.Chosen.NormalVerified.Set.Act)} | {N(result.Chosen.NormalVerified.Set.Margin)} | {YesNo(result.Chosen.NormalVerified.Score.Feasible)} |");
        Line(md, $"| normal.unverified, strict.verified, strict.unverified | {N(result.Chosen.Stricter.Set.Act)} | {N(result.Chosen.Stricter.Set.Margin)} | {YesNo(result.Chosen.Stricter.Score.Feasible)} |");
        Line(md, $"| pair | {N(result.Pair.Set.Act)} | {N(result.Pair.Set.Margin)} | {YesNo(result.Pair.Score.Feasible)} |");
        Line(md, $"| short.verified | {N(result.Short.Set.Act)} | {N(result.Short.Set.Margin)} | {YesNo(result.Short.Score.Feasible)} |");
        Line(md);
        Metrics(md, "normal.verified (ALL CAPS with the stricter set)", result.Chosen.NormalVerified.Metrics, CalibrationTargets.NormalVerified);
        Metrics(md, "The stricter set (every token)", result.Chosen.Stricter.Metrics, CalibrationTargets.Stricter);
        PairMetrics(md, result.Pair.Metrics);
        ShortMetrics(md, result.Short.Metrics);

        Line(md, "## The weight grid");
        Line(md);
        Line(md, "Each point: the sets found, whether both meet their targets, and `normal.verified`'s lowest recall over the directions.");
        Line(md);
        Line(md, "| charModel | contextPrior | normal.verified | stricter | Targets met | Lowest recall % |");
        Line(md, "|---|---|---|---|---|---|");
        foreach (WeightResult point in result.Points)
        {
            Line(md, $"| {N(point.Weights.CharModel)} | {N(point.Weights.ContextPrior)} | {N(point.NormalVerified.Set.Act)} / {N(point.NormalVerified.Set.Margin)} | {N(point.Stricter.Set.Act)} / {N(point.Stricter.Set.Margin)} | {YesNo(point.Feasible)} | {Percent(point.NormalVerified.Score.MinimumRecall)} |");
        }

        return md.ToString();
    }

    /// <summary>The typo sections of the calibration report (ticket 084).</summary>
    internal static string TypoReport(RecordedTypoCorpus corpus, TypoCalibrationResult result)
    {
        var md = new StringBuilder();
        TypoPoint chosen = result.Chosen;
        Line(md, "## Typo correction");
        Line(md);
        Line(md, $"Recorded: {corpus.Tokens.Count:N0} tokens scored by the typo stage in clean, typo and combined mode (the typo mode `hint`, the layout sets above); replayed under the recording's typo sets, every one is decided as the engine decided it. The replay keeps the recording's context history: a typo correction's history label is not replayed (`eval run` measures the engine). A typo correction of a listed corpus misspelling into its word is a corpus typo fix, no false positive (ADR-0041).");
        Line(md);
        Line(md, $"Weights (ADR-0074): edit `w5` {N(chosen.Weights.Edit)}, length {N(chosen.Weights.Length)}, capital {N(chosen.Weights.Capital)}. Targets: typo corrections of clean text under 60 % of 1 / 30,000 words, combined ones under 80 % of 1 / 100,000, hints under 80 % of 1 / 1,000 per language; wrong fixes under 80 % of 1 / 1,000 typo tokens per language, 40 % without those of layout conversions, 60 % per combined direction (the whole where layout conversions alone fill that).{(chosen.CombinedAtBounds ? " **The combined auto sets meet no target at any cell: they are set at the grid's bound, so that combined corrections stay hints (ADR-0035).**" : string.Empty)}");
        Line(md);
        Line(md, "| Set | act | margin | Targets met on the calibration split | Lowest recall % |");
        Line(md, "|---|---|---|---|---|");
        foreach ((string name, SearchResultOf set) in new[]
        {
            ("typo.hint", chosen.TypoHint), ("typo.auto.verified", chosen.TypoVerified), ("typo.auto.unverified", chosen.TypoUnverified),
            ("combined.hint", chosen.CombinedHint), ("combined.auto.verified", chosen.CombinedVerified), ("combined.auto.unverified", chosen.CombinedUnverified),
        })
        {
            Line(md, $"| {name} | {N(set.Set.Act)} | {N(set.Set.Margin)} | {YesNo(set.Score.Feasible)} | {Percent(set.Score.MinimumRecall)} |");
        }

        Line(md);
        TypoReplayMetrics metrics = chosen.Metrics;
        Line(md, "Clean text of the corpus, then of the authored sets, each capped apart as the gate checks them (decision of the user of 2026-12-15); hints of both together.");
        Line(md);
        Line(md, "| Language | Text | Clean words | Typo corrections | Cap | Combined corrections | Cap |");
        Line(md, "|---|---|---|---|---|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            foreach ((string text, long words, long typo, long combined) in new[]
            {
                ("corpus", corpus.CleanWords[l], metrics.CleanTypo[l], metrics.CleanCombined[l]),
                ("authored", corpus.AuthoredWords[l], metrics.AuthoredTypo[l], metrics.AuthoredCombined[l]),
            })
            {
                Line(md, $"| {corpus.Languages[l]} | {text} | {words:N0} | {typo} | {N(Math.Round(CalibrationTargets.Typo * words, 2))} | {combined} | {N(Math.Round(CalibrationTargets.Combined * words, 2))} |");
            }
        }

        Line(md);
        Line(md, "| Language | Corpus typo fixes | Hints | Cap |");
        Line(md, "|---|---|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            long words = corpus.CleanWords[l] + corpus.AuthoredWords[l];
            Line(md, $"| {corpus.Languages[l]} | {metrics.CorpusFixes[l]} | {metrics.CleanHints[l]} | {N(Math.Round(CalibrationTargets.Hint * words, 2))} |");
        }

        Line(md);
        Line(md, "| Mode | Typo tokens | Correctable | Corrected | Recall % | Wrong fixes | Cap |");
        Line(md, "|---|---|---|---|---|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            Line(md, $"| {corpus.Languages[l]} typo | {corpus.TypoTokens[l]:N0} | {corpus.TypoCorrectable[l]:N0} | {metrics.TypoCorrected[l]:N0} | {Percent(Share(metrics.TypoCorrected[l], corpus.TypoCorrectable[l]))} | {metrics.TypoWrong[l]} | {N(Math.Round(CalibrationTargets.WrongFixWithConversions * corpus.TypoTokens[l], 2))} |");
        }

        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            (string from, string to) = corpus.Directions[d];
            Line(md, $"| {from}→{to} combined | {corpus.CombinedTokens[d]:N0} | {corpus.CombinedCorrectable[d]:N0} | {metrics.CombinedCorrected[d]:N0} | {Percent(Share(metrics.CombinedCorrected[d], corpus.CombinedCorrectable[d]))} | {metrics.CombinedWrong[d]} | {N(Math.Round(CalibrationTargets.CombinedWrongFix * corpus.CombinedTokens[d], 2))} |");
        }

        Line(md);
        Line(md, "### The weight grid");
        Line(md);
        Line(md, "| edit | length | capital | typo.auto.verified | Targets met | Lowest typo recall % | combined.auto.verified | Targets met | Lowest combined recall % |");
        Line(md, "|---|---|---|---|---|---|---|---|---|");
        foreach (TypoPoint point in result.Points)
        {
            Line(md, $"| {N(point.Weights.Edit)} | {N(point.Weights.Length)} | {N(point.Weights.Capital)} | {N(point.TypoVerified.Set.Act)} / {N(point.TypoVerified.Set.Margin)} | {YesNo(point.TypoVerified.Score.Feasible)} | {Percent(point.TypoVerified.Score.MinimumRecall)} | {N(point.CombinedVerified.Set.Act)} / {N(point.CombinedVerified.Set.Margin)} | {YesNo(point.CombinedVerified.Score.Feasible)}{(point.CombinedAtBounds ? " (at bounds)" : string.Empty)} | {Percent(point.CombinedVerified.Score.MinimumRecall)} |");
        }

        return md.ToString();
    }

    private static double Share(long count, long of) => of == 0 ? 0 : (double)count / of;

    private static void Metrics(StringBuilder md, string title, ReplayMetrics metrics, double falsePositiveRate)
    {
        RecordedCorpus corpus = metrics.Corpus;
        Line(md, $"### {title}");
        Line(md);
        Line(md, "| Language | False positives | Cap | FP / 10k |");
        Line(md, "|---|---|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            Line(md, $"| {corpus.Languages[l]} | {metrics.FalsePositives[l]} | {N(Math.Round(falsePositiveRate * corpus.CleanWords[l], 2))} | {PerTenThousand(metrics.FalsePositives[l], corpus.CleanWords[l])} |");
        }

        Line(md);
        Line(md, "| Direction | Correctable | Corrected | Recall % | Wrong | Cap | Wrong / 10k |");
        Line(md, "|---|---|---|---|---|---|---|");
        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            (string from, string to) = corpus.Directions[d];
            Line(md, $"| {from}→{to} | {corpus.Correctable[d]:N0} | {metrics.Corrected[d]:N0} | {Percent(metrics.Recall(d))} | {metrics.Wrong[d]} | {N(Math.Round(CalibrationTargets.WrongLanguage * corpus.BrokenWords[d], 2))} | {PerTenThousand(metrics.Wrong[d], corpus.BrokenWords[d])} |");
        }

        Line(md);
    }

    private static void PairMetrics(StringBuilder md, ReplayMetrics metrics)
    {
        RecordedCorpus corpus = metrics.Corpus;
        Line(md, "### pair (with normal.verified deciding the tokens)");
        Line(md);
        Line(md, "| Language | Pair false positives | Cap |");
        Line(md, "|---|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            Line(md, $"| {corpus.Languages[l]} | {metrics.PairFalsePositives[l]} | {N(Math.Round(CalibrationTargets.Pair * corpus.CleanWords[l], 2))} |");
        }

        Line(md);
        Line(md, "| Direction | Short words corrected | Short words wrong |");
        Line(md, "|---|---|---|");
        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            (string from, string to) = corpus.Directions[d];
            Line(md, $"| {from}→{to} | {metrics.PairCorrected[d]} | {metrics.PairWrong[d]} |");
        }

        Line(md);
    }

    /// <summary>The listed short words' metrics (ADR-0049) of a replay with <c>short.verified</c>.</summary>
    private static void ShortMetrics(StringBuilder md, ReplayMetrics metrics)
    {
        RecordedCorpus corpus = metrics.Corpus;
        Line(md, "### short.verified (the listed short words, with normal.verified deciding the other tokens)");
        Line(md);
        Line(md, "| Language | Listed short words in clean text | Cap |");
        Line(md, "|---|---|---|");
        for (int l = 0; l < corpus.Languages.Length; l++)
        {
            Line(md, $"| {corpus.Languages[l]} | {metrics.ShortFalsePositives[l]} | {N(Math.Round(CalibrationTargets.Short * corpus.CleanWords[l], 2))} |");
        }

        Line(md);
        Line(md, "| Direction | Listed short words corrected | Listed short words wrong |");
        Line(md, "|---|---|---|");
        for (int d = 0; d < corpus.Directions.Length; d++)
        {
            (string from, string to) = corpus.Directions[d];
            Line(md, $"| {from}→{to} | {metrics.ShortCorrected[d]} | {metrics.ShortWrong[d]} |");
        }

        Line(md);
    }

    /// <summary>
    /// Records the typo modes of the calibration split with the layout sets given and calibrates the typo and combined sets on them (ticket 084);
    /// <see langword="null"/>, its reason written, where the replay decides a token otherwise than the engine.
    /// </summary>
    private static (RecordedTypoCorpus Corpus, TypoCalibrationResult Result)? CalibrateTypos(
        IReadOnlyList<CorpusDocument> documents, IReadOnlyList<CorpusDocument> authored, LayoutInfo[] installed, PackLexiconProvider packs, Thresholds layout, CorpusTypoList corpusTypos, TextWriter output, TextWriter error)
    {
        output.WriteLine($"Recording the typo modes of {documents.Count} corpus and {authored.Count} authored documents of the calibration split.");
        RecordedTypoCorpus corpus = TypoRecording.Record(documents, authored, installed, packs, layout, corpusTypos);
        long mismatches = TypoRecording.Mismatches(corpus, TypoRecording.ThresholdsFor(layout));
        if (mismatches > 0)
        {
            error.WriteLine($"The typo replay decides {mismatches} tokens otherwise than the engine: no calibration.");
            return null;
        }

        output.WriteLine($"{corpus.Tokens.Count} tokens scored by the typo stage; the typo replay decides each as the engine did. Calibrating the typo sets.");
        return (corpus, TypoCalibrator.Calibrate(corpus, ThresholdGrid.Default, layout.Weights));
    }

    /// <summary>
    /// <c>calibrate-typo</c> (ticket 117): calibrates the typo and combined sets and their weights alone, on the layout sets of the thresholds given,
    /// which are kept with their provenance; writes <c>thresholds.json</c> and <c>typo-calibration.md</c>.
    /// </summary>
    internal static int RunTypo(string corpusDirectory, string authoredDirectory, string packDirectory, string thresholdsFile, string outDirectory, string? corpusTyposDirectory, TextWriter output, TextWriter error)
    {
        try
        {
            Thresholds given = Thresholds.Parse(File.ReadAllText(thresholdsFile));
            Dictionary<string, string> packFiles = Directory.GetFiles(packDirectory, "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            using PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), NoDiagnostics.Instance);
            if (packs.LoadFailures.Count > 0)
            {
                error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                return 1;
            }

            LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
            IReadOnlyList<CorpusDocument> documents = Corpus.Read(corpusDirectory, CorpusSplit.Calibration);
            IReadOnlyList<CorpusDocument> authored = Corpus.Read(authoredDirectory, CorpusSplit.Calibration);
            CorpusTypoList corpusTypos = corpusTyposDirectory is null ? CorpusTypoList.Empty : CorpusTypoList.Load(corpusTyposDirectory);
            if (CalibrateTypos(documents, authored, installed, packs, given, corpusTypos, output, error) is not var (corpus, result))
            {
                return 1;
            }

            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "thresholds.json"), result.With(given).ToJson());
            var md = new StringBuilder();
            Line(md, "# Calibration of the typo sets");
            Line(md);
            Line(md, $"Calibrator {Version}, calibration split, the layout weights and sets as given (tickets 084, 117). Packs: {string.Join(", ", packFiles.OrderBy(pack => pack.Key, StringComparer.Ordinal).Select(pack => $"{pack.Key} `{Cli.Sha256(pack.Value)}`"))}.{(corpusTyposDirectory is null ? string.Empty : $" Corpus typo list `{corpusTypos.Sha256}`.")}");
            Line(md);
            File.WriteAllText(Path.Combine(outDirectory, "typo-calibration.md"), md + TypoReport(corpus, result));
            output.WriteLine($"Calibrated typo sets written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException or InvalidDataException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// <c>eval calibrate-short</c> (ticket 039, ADR-0049): records the calibration split with the thresholds given, checks the
    /// replay, searches <c>short.verified</c> alone (<see cref="Calibrator.SearchShort(RecordedCorpus, ThresholdGrid, Thresholds)"/>)
    /// and writes the thresholds given with that set (every other value and the provenance as given) and
    /// <c>short-calibration.md</c>. Exit codes as <see cref="Run"/>'s.
    /// </summary>
    internal static int RunShort(string corpusDirectory, string authoredDirectory, string packDirectory, string thresholdsFile, string outDirectory, TextWriter output, TextWriter error)
    {
        try
        {
            Thresholds given = Thresholds.Parse(File.ReadAllText(thresholdsFile));
            Dictionary<string, string> packFiles = Directory.GetFiles(packDirectory, "*.lspack")
                .ToDictionary(file => Path.GetFileNameWithoutExtension(file), StringComparer.Ordinal);
            using PackLexiconProvider packs = PackLexiconProvider.Load(packFiles, new PackSectionReaders(), NoDiagnostics.Instance);
            if (packs.LoadFailures.Count > 0)
            {
                error.WriteLine($"Packs rejected: {string.Join(", ", packs.LoadFailures.OrderBy(failure => failure.Key, StringComparer.Ordinal).Select(failure => $"{failure.Key} ({failure.Value})"))}.");
                return 1;
            }

            LayoutInfo[] installed = [.. new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Where(layout => packFiles.ContainsKey(layout.Language))];
            IReadOnlyList<CorpusDocument> documents = Corpus.Read(corpusDirectory, CorpusSplit.Calibration);
            IReadOnlyList<CorpusDocument> authored = Corpus.Read(authoredDirectory, CorpusSplit.Calibration);
            output.WriteLine($"Recording {documents.Count} corpus and {authored.Count} authored documents of the calibration split with the thresholds given.");
            RecordedCorpus corpus = Recording.Record(documents, authored, installed, packs, given);
            long mismatches = Replay.Mismatches(corpus, given);
            if (mismatches > 0)
            {
                error.WriteLine($"The replay decides {mismatches} decisions otherwise than the engine: no calibration.");
                return 1;
            }

            SearchResult result = Calibrator.SearchShort(corpus, ThresholdGrid.Default, given);
            Thresholds calibrated = given.WithShortVerified(result.Set);
            Directory.CreateDirectory(outDirectory);
            File.WriteAllText(Path.Combine(outDirectory, "thresholds.json"), calibrated.ToJson());
            var md = new StringBuilder();
            Line(md, "# Calibration of short.verified");
            Line(md);
            Line(md, $"Calibrator {Version}, calibration split, the other sets as given (ADR-0049, ticket 039). Packs: {string.Join(", ", packFiles.OrderBy(pack => pack.Key, StringComparer.Ordinal).Select(pack => $"{pack.Key} `{Cli.Sha256(pack.Value)}`"))}.");
            Line(md);
            Line(md, $"short.verified: act {N(result.Set.Act)}, margin {N(result.Set.Margin)} (at least normal.verified's {N(given.NormalVerified.Act)}, {N(given.NormalVerified.Margin)}); targets met on the calibration split: {YesNo(result.Score.Feasible)}.");
            Line(md);
            ShortMetrics(md, result.Metrics);
            File.WriteAllText(Path.Combine(outDirectory, "short-calibration.md"), md.ToString());
            output.WriteLine($"short.verified calibrated: act {N(result.Set.Act)}, margin {N(result.Set.Margin)}; written to {outDirectory}.");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or ArgumentException or InvalidDataException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static string N(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Percent(double share) => (share * 100).ToString("0.00", CultureInfo.InvariantCulture);

    private static string PerTenThousand(long count, long words) => words == 0 ? "–" : (count * 10_000.0 / words).ToString("0.0000", CultureInfo.InvariantCulture);

    private static string YesNo(bool value) => value ? "yes" : "**no**";

    private static void Line(StringBuilder md, string text = "") => md.Append(text).Append('\n');
}
