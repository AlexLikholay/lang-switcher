using System.Globalization;
using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>The words of one file of a corpus in one split.</summary>
/// <param name="Language">The language.</param>
/// <param name="File">The file's name.</param>
/// <param name="Split">The split.</param>
/// <param name="Documents">The documents.</param>
/// <param name="Words">The tokens.</param>
/// <param name="CleanWords">The tokens a clean run types (<see cref="Evaluation.TypedIn"/>); the others it skips.</param>
internal sealed record CorpusStatsRow(string Language, string File, CorpusSplit Split, int Documents, int Words, int CleanWords);

/// <summary>
/// The stats report of a corpus (ticket 051): documents, words and clean words per language, file (one per source) and
/// split, and whether each language has the <see cref="MinimumCleanWords"/> clean words of ADR-0023 with both splits
/// non-empty.
/// </summary>
internal static class CorpusStats
{
    /// <summary>The minimum of clean words per language (ADR-0023).</summary>
    internal const int MinimumCleanWords = 300_000;

    /// <summary>Counts a corpus directory, by language, file (ordinal) and split.</summary>
    /// <param name="directory">The corpus: <c>&lt;language&gt;/*.txt</c>.</param>
    /// <param name="installed">The installed layouts; each language of the corpus has one.</param>
    /// <exception cref="InvalidOperationException">A language has no installed layout.</exception>
    internal static IReadOnlyList<CorpusStatsRow> Compute(string directory, IReadOnlyList<LayoutInfo> installed)
    {
        ArgumentNullException.ThrowIfNull(installed);
        List<CorpusStatsRow> rows = [];
        foreach (CorpusSplit split in (CorpusSplit[])[CorpusSplit.Calibration, CorpusSplit.Gate])
        {
            foreach (IGrouping<(string Language, string File), CorpusDocument> file in Corpus.ReadFiles(directory, split).GroupBy(pair => (pair.Language, pair.File), pair => pair.Document))
            {
                LayoutInfo own = installed.FirstOrDefault(layout => layout.Language == file.Key.Language)
                    ?? throw new InvalidOperationException($"No installed layout is of the corpus language {file.Key.Language}.");
                int words = 0;
                int clean = 0;
                foreach (string token in file.SelectMany(document => Corpus.Tokens(document.Text)))
                {
                    words++;
                    clean += Evaluation.TypedIn(token, own, installed) is null ? 0 : 1;
                }

                rows.Add(new CorpusStatsRow(file.Key.Language, file.Key.File, split, file.Count(), words, clean));
            }
        }

        return [.. rows.OrderBy(row => row.Language, StringComparer.Ordinal).ThenBy(row => row.File, StringComparer.Ordinal).ThenBy(row => row.Split)];
    }

    /// <summary>The report in Markdown.</summary>
    /// <param name="rows">The rows.</param>
    internal static string Markdown(IReadOnlyList<CorpusStatsRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var md = new StringBuilder();
        Line(md, "# Corpus stats");
        Line(md);
        Line(md, "Words are tokens (runs of characters that are no white space); clean words are those a clean run types, in the language's layout or after the user's own switch to another installed one; the others are skipped.");
        Line(md);
        Line(md, "| Language | File | Calibration documents | Calibration words | Calibration clean words | Gate documents | Gate words | Gate clean words | Clean words |");
        Line(md, "|---|---|---|---|---|---|---|---|---|");
        List<(string Language, int Clean, bool BothSplits)> totals = [];
        foreach (IGrouping<string, CorpusStatsRow> language in rows.GroupBy(row => row.Language))
        {
            foreach (IGrouping<string, CorpusStatsRow> file in language.GroupBy(row => row.File))
            {
                Row(md, language.Key, file.Key, file, bold: false);
            }

            Row(md, language.Key, "**total**", language, bold: true);
            totals.Add((
                language.Key,
                language.Sum(row => row.CleanWords),
                language.Any(row => row.Split == CorpusSplit.Calibration && row.Documents > 0) && language.Any(row => row.Split == CorpusSplit.Gate && row.Documents > 0)));
        }

        Line(md);
        Line(md, $"## Requirements (ADR-0023)");
        Line(md);
        Line(md, $"| Language | Clean words | ≥ {N(MinimumCleanWords)} | Both splits non-empty |");
        Line(md, "|---|---|---|---|");
        foreach ((string language, int clean, bool bothSplits) in totals)
        {
            Line(md, $"| {language} | {N(clean)} | {(clean >= MinimumCleanWords ? "yes" : "no")} | {(bothSplits ? "yes" : "no")} |");
        }

        return md.ToString();
    }

    private static void Row(StringBuilder md, string language, string file, IEnumerable<CorpusStatsRow> rows, bool bold)
    {
        CorpusStatsRow[] all = [.. rows];
        string Cells(CorpusSplit split) =>
            $"{N(all.Where(row => row.Split == split).Sum(row => row.Documents))} | {N(all.Where(row => row.Split == split).Sum(row => row.Words))} | {N(all.Where(row => row.Split == split).Sum(row => row.CleanWords))}";
        string clean = N(all.Sum(row => row.CleanWords));
        Line(md, $"| {language} | {file} | {Cells(CorpusSplit.Calibration)} | {Cells(CorpusSplit.Gate)} | {(bold ? $"**{clean}**" : clean)} |");
    }

    private static string N(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static void Line(StringBuilder md, string text = "") => md.Append(text).Append('\n');
}
