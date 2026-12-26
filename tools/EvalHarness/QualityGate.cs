using System.Globalization;
using System.Text;
using System.Text.Json;

namespace EvalHarness;

/// <summary>One check of the quality gate.</summary>
/// <param name="Corpus"><c>corpora</c> (the fetched corpora) or <c>authored</c> (the authored sets).</param>
/// <param name="Check">What is checked: <c>FP per 10k</c>, <c>Wrong per 10k</c>, <c>Recall %</c> or <c>Regression failures</c>.</param>
/// <param name="Scope">The language, the direction, or <c>all</c>.</param>
/// <param name="Value">The measured value as the report rounds it; <c>–</c> where nothing was counted.</param>
/// <param name="Limit">The limit, as written in the Markdown.</param>
/// <param name="Passed">Whether the value is within the limit.</param>
/// <param name="Gated">Whether the check is a gate; a check only reported passes (ticket 084).</param>
internal sealed record GateRow(string Corpus, string Check, string Scope, string Value, string Limit, bool Passed, bool Gated = true);

/// <summary>The quality gate's verdict on the corpora's and the authored sets' reports.</summary>
/// <param name="Set">The threshold set both reports measured.</param>
/// <param name="Rows">Every check, in order.</param>
internal sealed record GateResult(string Set, IReadOnlyList<GateRow> Rows)
{
    /// <summary>Whether every check passed.</summary>
    internal bool Passed => Rows.All(row => row.Passed);
}

/// <summary>
/// The quality gate of ticket 054 (ADR-0023, ADR-0039), read from the <c>report.json</c> of two <c>eval run</c>s with
/// one of the gated sets, <c>normal.verified</c> or <c>pair</c> (ADR-0061), on the gate split: the fetched corpora (with the regression set) and the authored sets. The corpora:
/// false positives at most 1 per 10,000 clean words per language, wrong-language conversions at most 1 per 10,000 broken
/// words and correctable recall at least 90 % per direction, and no failed regression case. The authored sets: false
/// positives alone, at the same limit. Each limit is checked on the counts, not the rounded rates; a rate with nothing counted
/// fails. The golden suite's differences on the real packs are a review list (ticket 050), not a failure. Ticket 084
/// (ADR-0035, ADR-0041): on both reports, typo corrections of clean text at most 1 per 30,000 words (<c>typo.auto</c>) and
/// combined corrections at most 1 per 100,000 (<c>combined.auto</c>) per language; on the corpora, wrong fixes at most 1 per
/// 1,000 typo tokens per language (typo mode) and direction (combined mode), and since ticket 130 typo recall
/// (<c>typo.auto</c>) at least 60 % per language; combined recall and the typo hints of clean text are reported, not gated.
/// ADR-0049: listed short words changed in clean text at most 1 per 100,000 words per language, on both reports; their
/// recall per direction reported.
/// </summary>
internal static class QualityGate
{
    /// <summary>The most false positives per 10,000 clean words (ADR-0023).</summary>
    internal const int MaxFalsePositivesPer10k = 1;

    /// <summary>The most wrong-language conversions per 10,000 broken words (ADR-0023).</summary>
    internal const int MaxWrongPer10k = 1;

    /// <summary>The lowest correctable recall, in percent (ADR-0023).</summary>
    internal const int MinRecallPercent = 90;

    /// <summary>The fewest clean words per typo correction of clean text (<c>typo.auto</c>, ADR-0035).</summary>
    internal const int WordsPerTypoCorrection = 30_000;

    /// <summary>The fewest clean words per combined correction of clean text (<c>combined.auto</c>, ADR-0035).</summary>
    internal const int WordsPerCombinedCorrection = 100_000;

    /// <summary>The fewest clean words per listed short word changed in clean text (ADR-0049).</summary>
    internal const int WordsPerShortWordConversion = 100_000;

    /// <summary>The clean words per moved Space, at least (ADR-0076).</summary>
    internal const int WordsPerMovedSpace = 100_000;

    /// <summary>The most wrong fixes per 1,000 typo tokens (ADR-0035), and per 1,000 Spaces typed one key early or late (ADR-0076).</summary>
    internal const int MaxWrongFixesPer1k = 1;

    /// <summary>The lowest typo recall, in percent (<c>typo.auto</c>, ADR-0035; gated since ticket 130).</summary>
    internal const int MinTypoRecallPercent = 60;

    /// <summary>The sets gated, each at the same limits: with the retroactive pair correction off and on (ADR-0061).</summary>
    private static readonly string[] _gatedSets = ["normal.verified", "pair"];

    private const string Reported = "reported";

    private const string Corpora = "corpora";

    private const string Authored = "authored";

    /// <summary>Applies the gate.</summary>
    /// <param name="corpusReport">The <c>report.json</c> of the fetched corpora, with the regression set.</param>
    /// <param name="authoredReport">The <c>report.json</c> of the authored sets.</param>
    /// <returns>Every check.</returns>
    /// <exception cref="InvalidOperationException">A report is not of a gated set on the gate split, the two are of
    /// different sets, one lacks a language
    /// or direction of its packs, or the corpora's report lacks the regression set.</exception>
    /// <exception cref="JsonException">A report is no JSON, or lacks a field the gate reads.</exception>
    internal static GateResult Evaluate(string corpusReport, string authoredReport)
    {
        using JsonDocument corpus = JsonDocument.Parse(corpusReport);
        using JsonDocument authored = JsonDocument.Parse(authoredReport);
        string set = GatedSet(Corpora, corpus.RootElement);
        if (GatedSet(Authored, authored.RootElement) is var other && other != set)
        {
            throw new InvalidOperationException($"The corpora's report is of the set '{set}', the authored sets' of '{other}'.");
        }

        List<GateRow> rows = [];
        rows.AddRange(FalsePositives(Corpora, corpus.RootElement));
        string[] languages = Languages(corpus.RootElement);
        foreach ((string from, string to) in languages.SelectMany(from => languages.Where(to => to != from).Select(to => (from, to))))
        {
            JsonElement broken = Find(corpus.RootElement, "broken", element => element.GetProperty("from").GetString() == from && element.GetProperty("to").GetString() == to, $"{from}→{to}");
            long wrong = broken.GetProperty("wrong").GetInt64();
            long words = broken.GetProperty("words").GetInt64();
            rows.Add(new GateRow(Corpora, "Wrong per 10k", $"{from}→{to}", Value(broken, "wrongPer10k"), $"≤ {MaxWrongPer10k}", words > 0 && wrong * 10_000 <= MaxWrongPer10k * words));
            long corrected = broken.GetProperty("correctableCorrected").GetInt64();
            long correctable = broken.GetProperty("correctable").GetInt64();
            rows.Add(new GateRow(Corpora, "Recall %", $"{from}→{to}", Value(broken, "recallPercent"), $"≥ {MinRecallPercent}", correctable > 0 && corrected * 100 >= MinRecallPercent * correctable));
            rows.Add(new GateRow(Corpora, "Short-word recall %", $"{from}→{to}", Value(broken, "listedShortWordRecallPercent"), Reported, Passed: true, Gated: false));
        }

        if (corpus.RootElement.GetProperty("regression") is not { ValueKind: JsonValueKind.Object } regression)
        {
            throw new InvalidOperationException("The corpora's report has no regression set: run it with --regression.");
        }

        int failures = regression.GetProperty("differences").GetArrayLength();
        rows.Add(new GateRow(Corpora, "Regression failures", "all", failures.ToString(CultureInfo.InvariantCulture), "0", failures == 0));
        rows.AddRange(TypoCorrections(Corpora, corpus.RootElement));
        rows.AddRange(TypoModes(corpus.RootElement, languages));
        rows.AddRange(SpaceSlips(corpus.RootElement));
        rows.AddRange(FalsePositives(Authored, authored.RootElement));
        rows.AddRange(TypoCorrections(Authored, authored.RootElement));
        return new GateResult(set, rows);
    }

    /// <summary>Typo and combined corrections of clean text per language (gated), and its typo hints (reported).</summary>
    private static IEnumerable<GateRow> TypoCorrections(string name, JsonElement report)
    {
        foreach (string language in Languages(report))
        {
            JsonElement clean = Find(report, "clean", element => element.GetProperty("language").GetString() == language, language);
            long words = clean.GetProperty("words").GetInt64();
            long typo = clean.GetProperty("typoCorrections").GetInt64();
            long combined = clean.GetProperty("combinedCorrections").GetInt64();
            yield return new GateRow(name, "Typo FP per 10k", language, Value(clean, "typoCorrectionsPer10k"), "≤ 1 / 30,000", words > 0 && typo * WordsPerTypoCorrection <= words);
            yield return new GateRow(name, "Combined FP per 10k", language, Value(clean, "combinedCorrectionsPer10k"), "≤ 1 / 100,000", words > 0 && combined * WordsPerCombinedCorrection <= words);
            long moved = clean.GetProperty("spaceCorrections").GetInt64();
            yield return new GateRow(name, "Moved-Space FP per 100k", language, Value(clean, "spaceCorrectionsPer100k"), "≤ 1 / 100,000", words > 0 && moved * WordsPerMovedSpace <= words);
            yield return new GateRow(name, "Typo hints per 1k", language, Value(clean, "typoHintsPer1k"), Reported, Passed: true, Gated: false);
            long shortWords = clean.GetProperty("shortWordConversions").GetInt64();
            yield return new GateRow(name, "Short-word FP per 100k", language, Value(clean, "shortWordConversionsPer100k"), "≤ 1 / 100,000", words > 0 && shortWords * WordsPerShortWordConversion <= words);
        }
    }

    /// <summary>The typo mode per language and the combined mode per direction: wrong fixes (gated), recall (gated in the typo mode, reported in the combined one).</summary>
    private static IEnumerable<GateRow> TypoModes(JsonElement report, string[] languages)
    {
        foreach (string language in languages)
        {
            JsonElement typo = Find(report, "typo", element => element.GetProperty("language").GetString() == language, $"{language} typo");
            foreach (GateRow row in TypoMode(typo, "Typo", language, MinTypoRecallPercent))
            {
                yield return row;
            }
        }

        foreach ((string from, string to) in languages.SelectMany(from => languages.Where(to => to != from).Select(to => (from, to))))
        {
            JsonElement combined = Find(report, "combined", element => element.GetProperty("from").GetString() == from && element.GetProperty("to").GetString() == to, $"{from}→{to} combined");
            foreach (GateRow row in TypoMode(combined, "Combined", $"{from}→{to}", minRecallPercent: null))
            {
                yield return row;
            }
        }
    }

    private static IEnumerable<GateRow> TypoMode(JsonElement mode, string name, string scope, int? minRecallPercent)
    {
        long tokens = mode.GetProperty("typoTokens").GetInt64();
        long wrong = mode.GetProperty("wrongFixes").GetInt64();
        yield return new GateRow(Corpora, $"{name} wrong fixes per 1k", scope, Value(mode, "wrongFixesPer1k"), $"≤ {MaxWrongFixesPer1k}", tokens > 0 && wrong * 1_000 <= MaxWrongFixesPer1k * tokens);
        long corrected = mode.GetProperty("correctableCorrected").GetInt64();
        long correctable = mode.GetProperty("correctable").GetInt64();
        yield return minRecallPercent is int min
            ? new GateRow(Corpora, $"{name} recall %", scope, Value(mode, "recallPercent"), $"≥ {min}", correctable > 0 && corrected * 100 >= min * correctable)
            : new GateRow(Corpora, $"{name} recall %", scope, Value(mode, "recallPercent"), Reported, Passed: true, Gated: false);
    }

    /// <summary>The Spaces typed one key early or late per direction, where the report has them (ADR-0076): wrong fixes.</summary>
    private static IEnumerable<GateRow> SpaceSlips(JsonElement report)
    {
        foreach (JsonElement slips in report.GetProperty("spaceSlips").EnumerateArray())
        {
            (string from, string to) = (slips.GetProperty("from").GetString()!, slips.GetProperty("to").GetString()!);
            long wrong = slips.GetProperty("wrongFixes").GetInt64();
            yield return new GateRow(
                Corpora, "Moved-Space wrong fixes per 1k", from == to ? to : $"{from}→{to}", Value(slips, "wrongFixesPer1k"), $"≤ {MaxWrongFixesPer1k}", wrong * 1_000 <= MaxWrongFixesPer1k * slips.GetProperty("slips").GetInt64());
        }
    }

    /// <summary>The gate's verdict as Markdown, for the job summary.</summary>
    internal static string Markdown(GateResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var md = new StringBuilder();
        md.Append("# Quality gate\n\n");
        md.Append(result.Passed ? "**Passed.**" : "**Failed.**");
        md.Append(CultureInfo.InvariantCulture, $" `{result.Set}` on the gate split (ADR-0023, ADR-0039, ADR-0061)");
        md.Append(": FP ≤ 1 per 10,000 clean words per language, wrong-language ≤ 1 per 10,000 broken words and correctable recall ≥ 90 % per direction, no failed regression case; the authored sets on FP alone. Typo correction (ADR-0035, ADR-0041): typo corrections of clean text ≤ 1 per 30,000 words and combined corrections ≤ 1 per 100,000 per language, on both; wrong fixes ≤ 1 per 1,000 typo tokens per language and combined direction; typo recall ≥ 60 % per language; combined recall and typo hints reported. Listed short words (ADR-0049): changed in clean text ≤ 1 per 100,000 words per language, on both; their recall per direction reported.\n\n");
        md.Append("| Corpus | Check | Scope | Value | Limit | Verdict |\n|---|---|---|---|---|---|\n");
        foreach (GateRow row in result.Rows)
        {
            md.Append(CultureInfo.InvariantCulture, $"| {row.Corpus} | {row.Check} | {row.Scope} | {row.Value} | {row.Limit} | {(!row.Gated ? Reported : row.Passed ? "pass" : "**fail**")} |\n");
        }

        return md.ToString();
    }

    /// <summary>The set a report measured, one of the gated ones on the gate split.</summary>
    private static string GatedSet(string name, JsonElement report)
    {
        JsonElement inputs = report.GetProperty("inputs");
        string? set = inputs.GetProperty("set").GetString();
        string? split = inputs.GetProperty("split").GetString();
        return _gatedSets.Contains(set) && split == "gate"
            ? set!
            : throw new InvalidOperationException($"The {name} report is of the set '{set}' on the {split} split: the gate reads {string.Join(" or ", _gatedSets)} on the gate split.");
    }

    private static IEnumerable<GateRow> FalsePositives(string name, JsonElement report)
    {
        foreach (string language in Languages(report))
        {
            JsonElement clean = Find(report, "clean", element => element.GetProperty("language").GetString() == language, language);
            long falsePositives = clean.GetProperty("falsePositives").GetInt64();
            long words = clean.GetProperty("words").GetInt64();
            yield return new GateRow(name, "FP per 10k", language, Value(clean, "falsePositivesPer10k"), $"≤ {MaxFalsePositivesPer10k}", words > 0 && falsePositives * 10_000 <= MaxFalsePositivesPer10k * words);
        }
    }

    /// <summary>The languages of a report's packs, in the report's order.</summary>
    private static string[] Languages(JsonElement report) =>
        [.. report.GetProperty("inputs").GetProperty("packs").EnumerateObject().Select(pack => pack.Name)];

    private static JsonElement Find(JsonElement report, string array, Func<JsonElement, bool> match, string what) =>
        report.GetProperty(array).EnumerateArray().Where(match).Cast<JsonElement?>().FirstOrDefault()
            ?? throw new InvalidOperationException($"The report has no {array} entry for {what}.");

    private static string Value(JsonElement element, string rate) =>
        element.GetProperty(rate) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble().ToString("0.####", CultureInfo.InvariantCulture) : "–";
}
