using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace EvalHarness;

/// <summary>What a run read: content-free, so that two runs on the same inputs can be compared.</summary>
/// <param name="Split">The corpus split.</param>
/// <param name="Packs">Each pack's language and the SHA-256 of its file, by language (ordinal).</param>
/// <param name="ThresholdsSha256">The SHA-256 of the thresholds file.</param>
/// <param name="Set">The threshold set measured (ticket 052).</param>
/// <param name="CorpusTyposSha256">The SHA-256 of the corpus typo list (ADR-0041, ticket 084); none where the run had none.</param>
internal sealed record EvalInputs(
    CorpusSplit Split,
    IReadOnlyList<(string Language, string Sha256)> Packs,
    string ThresholdsSha256,
    EvalSet Set = EvalSet.NormalVerified,
    string? CorpusTyposSha256 = null);

/// <summary>The deterministic report of a run (ADR-0023 metrics).</summary>
/// <param name="Inputs">What it read.</param>
/// <param name="Corpus">The corpus metrics.</param>
/// <param name="Golden">The golden suite on the real packs, where it ran.</param>
/// <param name="Regression">The regression set on the real packs, where it ran.</param>
internal sealed record EvalReport(EvalInputs Inputs, CorpusResult Corpus, GoldenResult? Golden, GoldenResult? Regression);

/// <summary>
/// Writes a run's reports (ticket 050): <c>report.json</c> (machine) and <c>report.md</c> (human), identical for identical
/// inputs, and <c>timing.json</c> and <c>timing.md</c>, the measured side (throughput, decision latency), which is not.
/// Rates are given with their counts: false positives and wrong-language conversions per 10,000 words, recall in percent,
/// each rounded to 4 decimals; <c>null</c> (Markdown: –) where nothing was counted. Ticket 080 adds the typo and combined
/// modes (<c>typo</c>, <c>combined</c>): typo recall in percent, wrong fixes and hints per 1,000 typo tokens; and on clean
/// text typo corrections per 10,000 words and typo hints per 1,000. Ticket 088 adds the real-typo mode (<c>realTypo</c>,
/// empty where no real-typo corpus was given), and in Markdown the edit kinds of real and synthetic typos side by side.
/// </summary>
internal static class ReportWriter
{
    /// <summary>The upper bounds of the decision-latency histogram's buckets, in microseconds; the last bucket is open.</summary>
    internal static IReadOnlyList<int> LatencyBucketsUs { get; } = [25, 50, 100, 250, 500, 1000, 2500, 5000];

    private static readonly JsonWriterOptions _json = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A threshold set's name as the thresholds file writes it (ticket 052).</summary>
    internal static string SetName(EvalSet set) => set switch
    {
        EvalSet.NormalVerified => "normal.verified",
        EvalSet.NormalUnverified => "normal.unverified",
        EvalSet.StrictVerified => "strict.verified",
        EvalSet.StrictUnverified => "strict.unverified",
        EvalSet.Pair => "pair",
        _ => throw new ArgumentOutOfRangeException(nameof(set), set, "An unknown set."),
    };

    /// <summary>What a set's run types the documents into.</summary>
    private static string SetDescription(EvalSet set) => set switch
    {
        EvalSet.NormalVerified => "A field whose text can be read, `normal` profile; an as-typed core in ALL CAPS decides with `normal.unverified`; the retroactive pair correction off.",
        EvalSet.NormalUnverified => "A field whose text cannot be read, `normal` profile, the retroactive pair correction on.",
        EvalSet.StrictVerified => "A field whose text can be read, `strict` profile; an as-typed core in ALL CAPS decides with `strict.unverified`; the retroactive pair correction on.",
        EvalSet.StrictUnverified => "A field whose text cannot be read, `strict` profile, the retroactive pair correction on.",
        _ => "A field whose text can be read, `normal` profile, the retroactive pair correction on: `Pair.Converted` counts the short words it converted (in clean text, each is a false positive of `pair`).",
    };

    /// <summary>The report as JSON.</summary>
    internal static string Json(EvalReport report)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, _json))
        {
            json.WriteStartObject();
            json.WriteNumber("format", 1);
            json.WriteStartObject("inputs");
            json.WriteString("split", Name(report.Inputs.Split));
            json.WriteStartObject("packs");
            foreach ((string language, string sha256) in report.Inputs.Packs)
            {
                json.WriteString(language, sha256);
            }

            json.WriteEndObject();
            json.WriteString("thresholdsSha256", report.Inputs.ThresholdsSha256);
            json.WriteString("set", SetName(report.Inputs.Set));
            if (report.Inputs.CorpusTyposSha256 is { } corpusTypos)
            {
                json.WriteString("corpusTyposSha256", corpusTypos);
            }
            else
            {
                json.WriteNull("corpusTyposSha256");
            }

            json.WriteEndObject();

            json.WriteStartArray("clean");
            foreach (CleanMetrics clean in report.Corpus.Clean)
            {
                json.WriteStartObject();
                json.WriteString("language", clean.Language);
                json.WriteNumber("documents", clean.Documents);
                json.WriteNumber("words", clean.Words);
                json.WriteNumber("skipped", clean.Skipped);
                json.WriteNumber("switched", clean.Switched);
                json.WriteNumber("falsePositives", clean.FalsePositives);
                Rate(json, "falsePositivesPer10k", PerTenThousand(clean.FalsePositives, clean.Words));
                json.WriteNumber("capitalisedWords", clean.CapitalisedWords);
                json.WriteNumber("capitalisedFalsePositives", clean.CapitalisedFalsePositives);
                Rate(json, "capitalisedFalsePositivesPer10k", PerTenThousand(clean.CapitalisedFalsePositives, clean.CapitalisedWords));
                json.WriteNumber("typoCorrections", clean.TypoCorrections);
                Rate(json, "typoCorrectionsPer10k", PerTenThousand(clean.TypoCorrections, clean.Words));
                json.WriteNumber("combinedCorrections", clean.CombinedCorrections);
                Rate(json, "combinedCorrectionsPer10k", PerTenThousand(clean.CombinedCorrections, clean.Words));
                json.WriteNumber("spaceCorrections", clean.SpaceCorrections);
                Rate(json, "spaceCorrectionsPer100k", PerHundredThousand(clean.SpaceCorrections, clean.Words));
                json.WriteNumber("corpusTypoFixes", clean.CorpusTypoFixes);
                json.WriteNumber("typoHints", clean.TypoHints);
                Rate(json, "typoHintsPer1k", PerThousand(clean.TypoHints, clean.Words));
                json.WriteNumber("corpusTypoHints", clean.CorpusTypoHints);
                ShortWordChanges(json, clean.ShortWordChanges);
                json.WriteNumber("shortWordConversions", clean.ShortWordConversions);
                Rate(json, "shortWordConversionsPer100k", PerHundredThousand(clean.ShortWordConversions, clean.Words));
                Counts(json, clean.Counters);
                json.WriteEndObject();
            }

            json.WriteEndArray();

            json.WriteStartArray("broken");
            foreach (BrokenMetrics broken in report.Corpus.Broken)
            {
                json.WriteStartObject();
                json.WriteString("from", broken.From);
                json.WriteString("to", broken.To);
                json.WriteNumber("words", broken.Words);
                json.WriteNumber("broken", broken.Broken);
                json.WriteNumber("corrected", broken.Corrected);
                json.WriteNumber("wrong", broken.Wrong);
                Rate(json, "wrongPer10k", PerTenThousand(broken.Wrong, broken.Words));
                json.WriteNumber("correctable", broken.Correctable);
                json.WriteNumber("correctableCorrected", broken.CorrectableCorrected);
                Rate(json, "recallPercent", Percent(broken.CorrectableCorrected, broken.Correctable));
                Rate(json, "rawRecallPercent", Percent(broken.Corrected, broken.Broken));
                json.WriteNumber("capitalisedCorrectable", broken.CapitalisedCorrectable);
                json.WriteNumber("capitalisedCorrected", broken.CapitalisedCorrected);
                Rate(json, "capitalisedRecallPercent", Percent(broken.CapitalisedCorrected, broken.CapitalisedCorrectable));
                json.WriteNumber("classZeroCorrectable", broken.ClassZeroCorrectable);
                json.WriteNumber("classZeroCorrected", broken.ClassZeroCorrected);
                Rate(json, "classZeroRecallPercent", Percent(broken.ClassZeroCorrected, broken.ClassZeroCorrectable));
                json.WriteNumber("lengthRuleCost", broken.LengthRuleCost);
                json.WriteStartObject("notCorrectable");
                foreach ((Correctability reason, int count) in broken.NotCorrectable)
                {
                    json.WriteNumber(reason.ToString(), count);
                }

                json.WriteEndObject();
                ShortWordChanges(json, broken.ShortWordChanges);
                json.WriteNumber("listedShortWords", broken.ListedShortWords);
                json.WriteNumber("listedShortWordsCorrected", broken.ListedShortWordsCorrected);
                Rate(json, "listedShortWordRecallPercent", Percent(broken.ListedShortWordsCorrected, broken.ListedShortWords));
                Counts(json, broken.Counters);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            Typos(json, "typo", report.Corpus.Typo);
            Typos(json, "combined", report.Corpus.Combined);
            Typos(json, "realTypo", report.Corpus.RealTypo, real: true);
            Phrases(json, report.Corpus.Phrases);
            Messages(json, report.Corpus.Messages);
            TypoPhrases(json, report.Corpus.TypoPhrases);
            KeyTimes(json, report.Corpus.KeyTimes);
            SpaceSlips(json, report.Corpus.SpaceSlips);
            SameScript(json, report.Corpus.SameScript);
            Golden(json, "golden", report.Golden);
            Golden(json, "regression", report.Regression);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>The short words changed, in ordinal order (ADR-0048).</summary>
    private static void ShortWordChanges(Utf8JsonWriter json, SortedDictionary<ShortWordChange, int> changes)
    {
        json.WriteStartArray("shortWordChanges");
        foreach ((ShortWordChange change, int count) in changes)
        {
            json.WriteStartObject();
            json.WriteString("text", change.Text);
            json.WriteString("became", change.Became);
            json.WriteNumber("count", count);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The most frequent changes of each run the short words section lists.</summary>
    private const int ShortWordRows = 10;

    /// <summary>
    /// The short words section (ADR-0048, ticket 037): the tokens of 1–2 keys the run changed, which only the retroactive
    /// pair changes; per direction how many, how many became their own text and how many another; then the most frequent
    /// changes of each run, in clean text every one a false positive. Empty where nothing changed one.
    /// </summary>
    internal static string ShortWords(IReadOnlyList<CleanMetrics> clean, IReadOnlyList<BrokenMetrics> broken)
    {
        (string Name, SortedDictionary<ShortWordChange, int> Changes, bool Broken)[] runs =
        [
            .. clean.Select(metrics => ($"{metrics.Language} clean", metrics.ShortWordChanges, false)),
            .. broken.Select(metrics => ($"{metrics.From}→{metrics.To}", metrics.ShortWordChanges, true)),
        ];
        if (runs.All(run => run.Changes.Count == 0))
        {
            return string.Empty;
        }

        var md = new StringBuilder();
        Line(md);
        Line(md, "### Short words changed");
        Line(md);
        Line(md, "Tokens of 1–2 keys the engine changed; only the retroactive pair changes them (ADR-0048). Right: the token's own text.");
        Line(md);
        Line(md, "| Run | Changed | Right | Wrong |");
        Line(md, "|---|---|---|---|");
        foreach ((string name, SortedDictionary<ShortWordChange, int> changes, bool isBroken) in runs)
        {
            int all = changes.Values.Sum();
            int right = isBroken ? changes.Where(change => change.Key.Text == change.Key.Became).Sum(change => change.Value) : 0;
            Line(md, $"| {name} | {N(all)} | {N(right)} | {N(all - right)} |");
        }

        Line(md);
        Line(md, $"| Run | Word | Became | Count | Right |");
        Line(md, "|---|---|---|---|---|");
        foreach ((string name, SortedDictionary<ShortWordChange, int> changes, bool isBroken) in runs)
        {
            foreach ((ShortWordChange change, int count) in changes.OrderByDescending(change => change.Value).Take(ShortWordRows))
            {
                Line(md, $"| {name} | {change.Text} | {change.Became} | {N(count)} | {(isBroken && change.Text == change.Became ? "yes" : "no")} |");
            }
        }

        return md.ToString();
    }

    /// <summary>The report as Markdown.</summary>
    internal static string Markdown(EvalReport report)
    {
        var md = new StringBuilder();
        Line(md, "# EvalHarness report");
        Line(md);
        Line(md, $"Split: {Name(report.Inputs.Split)}. Thresholds: `{report.Inputs.ThresholdsSha256}`. Packs: {string.Join(", ", report.Inputs.Packs.Select(pack => $"{pack.Language} `{pack.Sha256}`"))}.");
        Line(md);
        Line(md, $"Set: `{SetName(report.Inputs.Set)}`. {SetDescription(report.Inputs.Set)}");
        if (report.Inputs.CorpusTyposSha256 is { } corpusTypos)
        {
            Line(md);
            Line(md, $"With the corpus typo list `{corpusTypos}` (ADR-0041): a typo correction of a listed misspelling into its word is a corpus typo fix, no false positive.");
        }
        Line(md);
        Line(md, "Every document is typed into a field of its own from session start, once in its own layout (clean) and once with its layout's keys in each other installed layout (broken); the engine's switches are refused. In clean text a token its layout cannot type is typed in another installed layout after the user's own switch (Switched); one no installed layout types is skipped. Rates per 10,000 words; recall over correctable tokens (ADR-0023), raw recall over broken tokens.");
        Line(md);
        Line(md, "## Clean text");
        Line(md);
        Line(md, "| Language | Documents | Words | Skipped | Switched | False positives | FP / 10k | Capitalised words | Capitalised FP | Capitalised FP / 10k |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|");
        foreach (CleanMetrics clean in report.Corpus.Clean)
        {
            Line(md, $"| {clean.Language} | {N(clean.Documents)} | {N(clean.Words)} | {N(clean.Skipped)} | {N(clean.Switched)} | {N(clean.FalsePositives)} | {R(PerTenThousand(clean.FalsePositives, clean.Words))} | {N(clean.CapitalisedWords)} | {N(clean.CapitalisedFalsePositives)} | {R(PerTenThousand(clean.CapitalisedFalsePositives, clean.CapitalisedWords))} |");
        }

        Line(md);
        Line(md, "## Broken text");
        Line(md);
        Line(md, "| Direction | Words | Broken | Corrected | Raw recall % | Correctable | Corrected | Recall % | Wrong | Wrong / 10k | Capitalised recall % | Class-0 recall % | Length-rule cost |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (BrokenMetrics broken in report.Corpus.Broken)
        {
            Line(md, $"| {broken.From}→{broken.To} | {N(broken.Words)} | {N(broken.Broken)} | {N(broken.Corrected)} | {R(Percent(broken.Corrected, broken.Broken))} | {N(broken.Correctable)} | {N(broken.CorrectableCorrected)} | {R(Percent(broken.CorrectableCorrected, broken.Correctable))} | {N(broken.Wrong)} | {R(PerTenThousand(broken.Wrong, broken.Words))} | {R(Percent(broken.CapitalisedCorrected, broken.CapitalisedCorrectable))} ({N(broken.CapitalisedCorrected)}/{N(broken.CapitalisedCorrectable)}) | {R(Percent(broken.ClassZeroCorrected, broken.ClassZeroCorrectable))} ({N(broken.ClassZeroCorrected)}/{N(broken.ClassZeroCorrectable)}) | {N(broken.LengthRuleCost)} |");
        }

        Line(md);
        Line(md, "### Broken tokens that are not correctable");
        Line(md);
        Correctability[] reasons = [.. Enum.GetValues<Correctability>().Where(reason => reason is not Correctability.Correctable and not Correctability.NotBroken)];
        Line(md, $"| Direction | {string.Join(" | ", reasons)} |");
        Line(md, $"|---|{string.Concat(reasons.Select(_ => "---|"))}");
        foreach (BrokenMetrics broken in report.Corpus.Broken)
        {
            Line(md, $"| {broken.From}→{broken.To} | {string.Join(" | ", reasons.Select(reason => N(broken.NotCorrectable.GetValueOrDefault(reason))))} |");
        }

        md.Append(ShortWords(report.Corpus.Clean, report.Corpus.Broken));
        Typos(md, report.Corpus);
        RealTypos(md, report.Corpus);
        Phrases(md, report.Corpus.Phrases);
        Messages(md, report.Corpus.Messages);
        TypoPhrases(md, report.Corpus.TypoPhrases);
        KeyTimes(md, report.Corpus.KeyTimes);
        SpaceSlips(md, report.Corpus);
        SameScript(md, report.Corpus.SameScript);
        Line(md);
        Line(md, "## Engine counters");
        Line(md);
        (string Name, Counters Counters)[] runs =
        [
            .. report.Corpus.Clean.Select(clean => ($"{clean.Language} clean", clean.Counters)),
            .. report.Corpus.Broken.Select(broken => ($"{broken.From}→{broken.To}", broken.Counters)),
            .. report.Corpus.Typo.Select(typo => ($"{typo.To} typo", typo.Counters)),
            .. report.Corpus.Combined.Select(combined => ($"{combined.From}→{combined.To} combined", combined.Counters)),
            .. report.Corpus.RealTypo.Select(real => ($"{real.To} real typo", real.Counters)),
        ];
        string[] names = [.. runs.SelectMany(run => run.Counters.Counts.Keys).Distinct().Order(StringComparer.Ordinal)];
        Line(md, $"| Counter | {string.Join(" | ", runs.Select(run => run.Name))} |");
        Line(md, $"|---|{string.Concat(runs.Select(_ => "---|"))}");
        foreach (string name in names)
        {
            Line(md, $"| {name} | {string.Join(" | ", runs.Select(run => N(run.Counters.Counts.GetValueOrDefault(name))))} |");
        }

        Golden(md, "Golden suite on the real packs", "differences from the fixture lexicon's outcomes, for review", report.Golden);
        Golden(md, "Regression set", "failures", report.Regression);
        return md.ToString();
    }

    /// <summary>
    /// The typo, combined and real-typo modes as JSON (tickets 080, 088): rates <c>null</c> where nothing was counted; the
    /// real-typo mode adds its skipped typos and its edits made with a neighbouring key.
    /// </summary>
    private static void Typos(Utf8JsonWriter json, string name, IReadOnlyList<TypoMetrics> runs, bool real = false)
    {
        json.WriteStartArray(name);
        foreach (TypoMetrics typo in runs)
        {
            json.WriteStartObject();
            if (typo.Combined)
            {
                json.WriteString("from", typo.From);
                json.WriteString("to", typo.To);
            }
            else
            {
                json.WriteString("language", typo.To);
            }

            json.WriteNumber("documents", typo.Documents);
            json.WriteNumber("words", typo.Words);
            json.WriteNumber("typoTokens", typo.TypoTokens);
            json.WriteStartObject("kinds");
            foreach (TypoEditKind kind in Enum.GetValues<TypoEditKind>())
            {
                json.WriteNumber(kind.ToString(), typo.Kinds.GetValueOrDefault(kind));
            }

            json.WriteEndObject();
            if (real)
            {
                json.WriteNumber("skipped", typo.Skipped);
                json.WriteNumber("neighbourKeys", typo.NeighbourKeys);
            }

            json.WriteNumber("correctable", typo.Correctable);
            json.WriteNumber("correctableCorrected", typo.CorrectableCorrected);
            Rate(json, "recallPercent", Percent(typo.CorrectableCorrected, typo.Correctable));
            json.WriteNumber("corrected", typo.Corrected);
            json.WriteNumber("wrongFixes", typo.WrongFixes);
            Rate(json, "wrongFixesPer1k", PerThousand(typo.WrongFixes, typo.TypoTokens));
            json.WriteNumber("hints", typo.Hints);
            Rate(json, "hintsPer1k", PerThousand(typo.Hints, typo.TypoTokens));
            json.WriteStartObject("notCorrectable");
            foreach ((TypoCorrectability reason, int count) in typo.NotCorrectable)
            {
                json.WriteNumber(reason.ToString(), count);
            }

            json.WriteEndObject();
            Counts(json, typo.Counters);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The chat phrases as JSON (ticket 114); an empty array where none were given.</summary>
    private static void Phrases(Utf8JsonWriter json, IReadOnlyList<PhraseMetrics> runs)
    {
        json.WriteStartArray("phrases");
        foreach (PhraseMetrics phrases in runs)
        {
            json.WriteStartObject();
            json.WriteString("from", phrases.From);
            json.WriteString("to", phrases.To);
            json.WriteNumber("phrases", phrases.Phrases);
            json.WriteNumber("phrasesBroken", phrases.PhrasesBroken);
            json.WriteNumber("phrasesCorrected", phrases.PhrasesCorrected);
            json.WriteNumber("words", phrases.Words);
            json.WriteNumber("wrong", phrases.Wrong);
            Words(json, "first", phrases.First);
            Words(json, "later", phrases.Later);
            json.WriteStartArray("misses");
            foreach ((PhraseMiss miss, int count) in phrases.Misses)
            {
                json.WriteStartObject();
                json.WriteString("text", miss.Text);
                json.WriteBoolean("first", miss.IsFirst);
                json.WriteString("became", miss.Became);
                json.WriteString("cause", miss.Cause);
                json.WriteNumber("count", count);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();

        static void Words(Utf8JsonWriter json, string name, PhraseWords words)
        {
            json.WriteStartObject(name);
            json.WriteNumber("broken", words.Broken);
            json.WriteNumber("corrected", words.Corrected);
            Rate(json, "rawRecallPercent", Percent(words.Corrected, words.Broken));
            json.WriteNumber("correctable", words.Correctable);
            json.WriteNumber("correctableCorrected", words.CorrectableCorrected);
            Rate(json, "recallPercent", Percent(words.CorrectableCorrected, words.Correctable));
            json.WriteEndObject();
        }
    }

    /// <summary>The chat phrases of the Markdown report (ticket 114); no section where none were given.</summary>
    private static void Phrases(StringBuilder md, IReadOnlyList<PhraseMetrics> runs)
    {
        if (runs.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "## Chat phrases");
        Line(md);
        Line(md, "Everyday phrases written for the project, each typed in a field of its own, the first word of a phrase counted apart. Raw recall over the words whose keys type other text, short words included; recall over the correctable ones (ADR-0023). Reported, not gated.");
        Line(md);
        Line(md, "| Direction | Phrases | Broken | Whole phrase corrected | First words: raw recall % | First words: recall % | Later words: raw recall % | Later words: recall % | Wrong |");
        Line(md, "|---|---|---|---|---|---|---|---|---|");
        foreach (PhraseMetrics phrases in runs.Where(run => run.From != run.To))
        {
            Line(md, $"| {phrases.From}→{phrases.To} | {N(phrases.Phrases)} | {N(phrases.PhrasesBroken)} | {N(phrases.PhrasesCorrected)} ({Share(phrases.PhrasesCorrected, phrases.PhrasesBroken)}) | {Raw(phrases.First)} | {Recall(phrases.First)} | {Raw(phrases.Later)} | {Recall(phrases.Later)} | {N(phrases.Wrong)} |");
        }

        Line(md);
        Line(md, $"Typed in their own layout, words changed: {string.Join(", ", runs.Where(run => run.From == run.To).Select(run => $"{run.To} {N(run.Wrong)} of {N(run.Words)}"))}.");
        Line(md);
        Line(md, "### Words that did not end as their own text");
        Line(md);
        Line(md, "| Direction | Place | Word | Became | Cause | Count |");
        Line(md, "|---|---|---|---|---|---|");
        foreach (PhraseMetrics phrases in runs)
        {
            foreach ((PhraseMiss miss, int count) in phrases.Misses)
            {
                Line(md, $"| {phrases.From}→{phrases.To} | {(miss.IsFirst ? "first" : "later")} | {Cell(miss.Text)} | {Cell(miss.Became)} | {miss.Cause} | {N(count)} |");
            }
        }

        static string Raw(PhraseWords words) => $"{R(Percent(words.Corrected, words.Broken))} ({N(words.Corrected)}/{N(words.Broken)})";

        static string Recall(PhraseWords words) => $"{R(Percent(words.CorrectableCorrected, words.Correctable))} ({N(words.CorrectableCorrected)}/{N(words.Correctable)})";
    }

    /// <summary>The messages as JSON (ADR-0062); an empty array where they were not typed.</summary>
    private static void Messages(Utf8JsonWriter json, IReadOnlyList<MessageMetrics> runs)
    {
        json.WriteStartArray("messages");
        foreach (MessageMetrics messages in runs)
        {
            json.WriteStartObject();
            json.WriteString("from", messages.From);
            json.WriteString("to", messages.To);
            json.WriteString("beside", messages.Beside);
            json.WriteString("lastManual", messages.LastManual);
            json.WriteNumber("messages", messages.Messages);
            json.WriteNumber("words", messages.Words);
            json.WriteNumber("wrong", messages.Wrong);
            Rate(json, "wrongPer10k", PerTenThousand(messages.Wrong, messages.Words));
            json.WriteNumber("correctable", messages.Correctable);
            json.WriteNumber("correctableCorrected", messages.CorrectableCorrected);
            Rate(json, "recallPercent", Percent(messages.CorrectableCorrected, messages.Correctable));
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The messages of the Markdown report (ADR-0062); no section where they were not typed.</summary>
    private static void Messages(StringBuilder md, IReadOnlyList<MessageMetrics> runs)
    {
        if (runs.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "## Messages in one field");
        Line(md);
        Line(md, $"Documents of {MessageMode.MinWords} to {MessageMode.MaxWords} words typed as messages, {MessageMode.PerField} in one field, each ended by Enter: of one language, or of two in turn (*beside*). *Last manual*: the Cyrillic layout the user switched to before the first message. Wrong: words changed into a text that is not their own, in the messages' own layout every change. Reported, not gated (ADR-0062).");
        Line(md);
        Line(md, "| Direction | Beside | Last manual | Messages | Words | Wrong | Wrong / 10k | Recall % |");
        Line(md, "|---|---|---|---|---|---|---|---|");
        foreach (MessageMetrics messages in runs)
        {
            Line(md, $"| {messages.From}→{messages.To} | {messages.Beside} | {messages.LastManual ?? "none"} | {N(messages.Messages)} | {N(messages.Words)} | {N(messages.Wrong)} | {R(PerTenThousand(messages.Wrong, messages.Words))} | {R(Percent(messages.CorrectableCorrected, messages.Correctable))} |");
        }
    }

    /// <summary>The documents typed on the other layouts of their script as JSON (ADR-0079); an empty array where they were not typed.</summary>
    private static void SameScript(Utf8JsonWriter json, IReadOnlyList<SameScriptMetrics> runs)
    {
        json.WriteStartArray("sameScript");
        foreach (SameScriptMetrics run in runs)
        {
            json.WriteStartObject();
            json.WriteString("from", run.From);
            json.WriteString("to", run.To);
            json.WriteNumber("documents", run.Documents);
            json.WriteNumber("words", run.Words);
            json.WriteNumber("different", run.Different);
            json.WriteNumber("right", run.Right);
            json.WriteNumber("left", run.Left);
            Rate(json, "leftPercent", Percent(run.Left, run.Different));
            json.WriteNumber("wrong", run.Wrong);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The documents typed on the other layouts of their script of the Markdown report (ADR-0079); no section where they were not typed.</summary>
    private static void SameScript(StringBuilder md, IReadOnlyList<SameScriptMetrics> runs)
    {
        if (runs.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "## Typed on the other layout of the script");
        Line(md);
        Line(md, "Each document typed whole with its layout's keys in another layout of its script, the engine's switches honoured. Different: the words that layout types otherwise; right: those that ended as their own text, converted or typed after a switch; left: as typed. Wrong: words that ended as a third text. Reported, not gated (ADR-0079).");
        Line(md);
        Line(md, "| Direction | Documents | Words | Different | Right | Left | Left % | Wrong |");
        Line(md, "|---|---|---|---|---|---|---|---|");
        foreach (SameScriptMetrics run in runs)
        {
            Line(md, $"| {run.From}→{run.To} | {N(run.Documents)} | {N(run.Words)} | {N(run.Different)} | {N(run.Right)} | {N(run.Left)} | {R(Percent(run.Left, run.Different))} | {N(run.Wrong)} |");
        }
    }

    /// <summary>The phrases with one typo as JSON (ADR-0072); an empty array where they were not typed.</summary>
    private static void TypoPhrases(Utf8JsonWriter json, IReadOnlyList<TypoPhraseMetrics> runs)
    {
        json.WriteStartArray("typoPhrases");
        foreach (TypoPhraseMetrics phrases in runs)
        {
            json.WriteStartObject();
            json.WriteString("from", phrases.From);
            json.WriteString("to", phrases.To);
            json.WriteNumber("phrases", phrases.Phrases);
            json.WriteNumber("phrasesCorrected", phrases.PhrasesCorrected);
            Rate(json, "phrasesCorrectedPercent", Percent(phrases.PhrasesCorrected, phrases.Phrases));
            json.WriteNumber("typoCorrected", phrases.TypoCorrected);
            Rate(json, "typoRecallPercent", Percent(phrases.TypoCorrected, phrases.Phrases));
            json.WriteNumber("wrongFixes", phrases.WrongFixes);
            Rate(json, "wrongFixesPer1k", PerThousand(phrases.WrongFixes, phrases.Phrases));
            json.WriteNumber("shortBefore", phrases.ShortBefore);
            json.WriteNumber("shortBeforeCorrected", phrases.ShortBeforeCorrected);
            Rate(json, "shortBeforePercent", Percent(phrases.ShortBeforeCorrected, phrases.ShortBefore));
            json.WriteNumber("otherWords", phrases.OtherWords);
            json.WriteNumber("otherWrong", phrases.OtherWrong);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The phrases with one typo of the Markdown report (ADR-0072); no section where they were not typed.</summary>
    private static void TypoPhrases(StringBuilder md, IReadOnlyList<TypoPhraseMetrics> runs)
    {
        if (runs.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "## Phrases with one typo");
        Line(md);
        Line(md, $"Runs of {TypoPhraseMode.WordsPerPhrase} words of the documents, one word with a synthetic typo, each typed in another layout in a field of its own. Typo recall over every phrase, its typo correctable or not; wrong fixes per 1,000 phrases; short words: those of 1–2 characters before the typo word; other wrong: words without a typo changed into a text that is not their own. Reported, not gated (ADR-0072).");
        Line(md);
        Line(md, "| Direction | Phrases | Right as a whole | % | Typo recall % | Wrong fixes | Wrong fixes / 1k | Short words before | Corrected % | Other words | Other wrong |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (TypoPhraseMetrics phrases in runs)
        {
            Line(md, $"| {phrases.From}→{phrases.To} | {N(phrases.Phrases)} | {N(phrases.PhrasesCorrected)} | {R(Percent(phrases.PhrasesCorrected, phrases.Phrases))} | {R(Percent(phrases.TypoCorrected, phrases.Phrases))} | {N(phrases.WrongFixes)} | {R(PerThousand(phrases.WrongFixes, phrases.Phrases))} | {N(phrases.ShortBefore)} | {R(Percent(phrases.ShortBeforeCorrected, phrases.ShortBefore))} | {N(phrases.OtherWords)} | {N(phrases.OtherWrong)} |");
        }
    }

    /// <summary>The extra neighbouring letters with key times as JSON (ADR-0075); an empty array where they were not typed.</summary>
    private static void KeyTimes(Utf8JsonWriter json, IReadOnlyList<KeyTimeMetrics> runs)
    {
        json.WriteStartArray("keyTimes");
        foreach (KeyTimeMetrics times in runs)
        {
            json.WriteStartObject();
            json.WriteString("from", times.From);
            json.WriteString("to", times.To);
            json.WriteNumber("correctable", times.Correctable);
            json.WriteNumber("extra", times.Extra);
            json.WriteNumber("extraCorrectable", times.ExtraCorrectable);
            json.WriteNumber("corrected", times.Corrected);
            json.WriteNumber("correctedTogether", times.CorrectedTogether);
            json.WriteNumber("wrongFixes", times.WrongFixes);
            json.WriteNumber("wrongFixesTogether", times.WrongFixesTogether);
            Rate(json, "gainPoints", times.GainPoints);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The extra neighbouring letters with key times of the Markdown report (ADR-0075); no section where they were not typed.</summary>
    private static void KeyTimes(StringBuilder md, IReadOnlyList<KeyTimeMetrics> runs)
    {
        if (runs.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "## Keys pressed together");
        Line(md);
        Line(md, $"The typo tokens with an extra neighbouring letter, typed without key times and with that letter's key and its neighbour together. Gain: the points of typo recall over every correctable typo token, where {R(100 * KeyTimeMetrics.ShareTogether)} % of such slips have the sign. Reported, not gated (ADR-0075).");
        Line(md);
        Line(md, "| Direction | Extra letters | Correctable | Corrected % | Corrected together % | Wrong fixes | Wrong fixes together | Gain, points |");
        Line(md, "|---|---|---|---|---|---|---|---|");
        foreach (KeyTimeMetrics times in runs)
        {
            Line(md, $"| {(times.From == times.To ? times.To : $"{times.From}→{times.To}")} | {N(times.Extra)} | {N(times.ExtraCorrectable)} | {R(Percent(times.Corrected, times.ExtraCorrectable))} | {R(Percent(times.CorrectedTogether, times.ExtraCorrectable))} | {N(times.WrongFixes)} | {N(times.WrongFixesTogether)} | {R(times.GainPoints)} |");
        }
    }

    /// <summary>The Spaces typed one key early or late as JSON (ADR-0076); an empty array where they were not typed.</summary>
    private static void SpaceSlips(Utf8JsonWriter json, IReadOnlyList<SpaceSlipMetrics> runs)
    {
        json.WriteStartArray("spaceSlips");
        foreach (SpaceSlipMetrics slips in runs)
        {
            json.WriteStartObject();
            json.WriteString("from", slips.From);
            json.WriteString("to", slips.To);
            json.WriteNumber("early", slips.Early);
            json.WriteNumber("earlyCorrected", slips.EarlyCorrected);
            json.WriteNumber("late", slips.Late);
            json.WriteNumber("lateCorrected", slips.LateCorrected);
            json.WriteNumber("slips", slips.Slips);
            json.WriteNumber("wrongFixes", slips.WrongFixes);
            Rate(json, "wrongFixesPer1k", PerThousand(slips.WrongFixes, slips.Slips));
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The moved Spaces of the Markdown report (ADR-0076): of clean text, and the slips where they were typed; no section with neither.</summary>
    private static void SpaceSlips(StringBuilder md, CorpusResult corpus)
    {
        if (corpus.SpaceSlips.Count == 0 && corpus.Clean.All(clean => clean.SpaceCorrections == 0))
        {
            return;
        }

        Line(md);
        Line(md, "## A Space one key early or late");
        Line(md);
        Line(md, $"Moved in clean text, listed slips left out: {string.Join(", ", corpus.Clean.Select(clean => $"{clean.Language} {N(clean.SpaceCorrections)}"))} (ADR-0076: at most 1 per 100,000 words, and 1 wrong fix per 1,000 slips).");
        if (corpus.SpaceSlips.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "| Direction | Early | Corrected % | Late | Corrected % | Wrong fixes | Wrong fixes / 1k |");
        Line(md, "|---|---|---|---|---|---|---|");
        foreach (SpaceSlipMetrics slips in corpus.SpaceSlips)
        {
            Line(md, $"| {(slips.From == slips.To ? slips.To : $"{slips.From}→{slips.To}")} | {N(slips.Early)} | {R(Percent(slips.EarlyCorrected, slips.Early))} | {N(slips.Late)} | {R(Percent(slips.LateCorrected, slips.Late))} | {N(slips.WrongFixes)} | {R(PerThousand(slips.WrongFixes, slips.Slips))} |");
        }
    }

    /// <summary>The typo sections of the Markdown report (ticket 080).</summary>
    private static void Typos(StringBuilder md, CorpusResult corpus)
    {
        Line(md);
        Line(md, "## Typo correction");
        Line(md);
        Line(md, "Documents with synthetic typos (ADR-0035: one edit of a token of 5 letters or more, never of its first letter, whose result is no word of an enabled language), typed in their own layout (typo) and with its keys in each other installed layout (combined); only documents with a typo are typed, only typo tokens are scored. Typo recall over correctable typo tokens; wrong fixes (changed into neither the original nor the as-typed text) and hints per 1,000 typo tokens.");
        Line(md);
        Line(md, "### Clean text");
        Line(md);
        Line(md, "Typo and combined corrections are false positives; corpus typo fixes and hints (ADR-0041) are not, and are left out of the false positives and the typo hints.");
        Line(md);
        Line(md, "| Language | Words | Typo corrections | Typo corrections / 10k | Combined corrections | Combined corrections / 10k | Corpus typo fixes | Typo hints | Typo hints / 1k | Corpus typo hints |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|");
        foreach (CleanMetrics clean in corpus.Clean)
        {
            Line(md, $"| {clean.Language} | {N(clean.Words)} | {N(clean.TypoCorrections)} | {R(PerTenThousand(clean.TypoCorrections, clean.Words))} | {N(clean.CombinedCorrections)} | {R(PerTenThousand(clean.CombinedCorrections, clean.Words))} | {N(clean.CorpusTypoFixes)} | {N(clean.TypoHints)} | {R(PerThousand(clean.TypoHints, clean.Words))} | {N(clean.CorpusTypoHints)} |");
        }

        TypoMetrics[] runs = [.. corpus.Typo, .. corpus.Combined];
        Line(md);
        Line(md, "### Typo and combined text");
        Line(md);
        Line(md, "| Mode | Documents | Words | Typo tokens | Correctable | Corrected | Typo recall % | All corrected | Wrong fixes | Wrong fixes / 1k | Hints | Hints / 1k |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (TypoMetrics typo in runs)
        {
            Line(md, $"| {ModeName(typo)} | {N(typo.Documents)} | {N(typo.Words)} | {N(typo.TypoTokens)} | {N(typo.Correctable)} | {N(typo.CorrectableCorrected)} | {R(Percent(typo.CorrectableCorrected, typo.Correctable))} | {N(typo.Corrected)} | {N(typo.WrongFixes)} | {R(PerThousand(typo.WrongFixes, typo.TypoTokens))} | {N(typo.Hints)} | {R(PerThousand(typo.Hints, typo.TypoTokens))} |");
        }

        TypoEditKind[] kinds = Enum.GetValues<TypoEditKind>();
        Line(md);
        Line(md, "### Edit kinds");
        Line(md);
        Line(md, $"| Mode | {string.Join(" | ", kinds)} |");
        Line(md, $"|---|{string.Concat(kinds.Select(_ => "---|"))}");
        foreach (TypoMetrics typo in runs)
        {
            Line(md, $"| {ModeName(typo)} | {string.Join(" | ", kinds.Select(kind => $"{N(typo.Kinds.GetValueOrDefault(kind))} ({R(Percent(typo.Kinds.GetValueOrDefault(kind), typo.TypoTokens))} %)"))} |");
        }

        NotCorrectable(md, "### Typo tokens that are not correctable", runs, ModeName);
    }

    /// <summary>The typo tokens of each run that are not correctable, by the first rule that rules them out.</summary>
    private static void NotCorrectable(StringBuilder md, string heading, IEnumerable<TypoMetrics> runs, Func<TypoMetrics, string> name)
    {
        TypoCorrectability[] reasons = [.. Enum.GetValues<TypoCorrectability>().Where(reason => reason is not TypoCorrectability.Correctable and not TypoCorrectability.NotBroken)];
        Line(md);
        Line(md, heading);
        Line(md);
        Line(md, $"| Mode | {string.Join(" | ", reasons)} |");
        Line(md, $"|---|{string.Concat(reasons.Select(_ => "---|"))}");
        foreach (TypoMetrics typo in runs)
        {
            Line(md, $"| {name(typo)} | {string.Join(" | ", reasons.Select(reason => N(typo.NotCorrectable.GetValueOrDefault(reason))))} |");
        }
    }

    /// <summary>
    /// The real-typo sections of the Markdown report (ticket 088): the real-typo mode per language, the edit kinds of the
    /// real typos beside those of the synthetic ones (typo mode) in percent, with the share of real substitutions and
    /// insertions made with a neighbouring key, and the real typo tokens that are not correctable.
    /// </summary>
    private static void RealTypos(StringBuilder md, CorpusResult corpus)
    {
        Line(md);
        Line(md, "## Real typos");
        Line(md);
        if (corpus.RealTypo.Count == 0)
        {
            Line(md, "Not run.");
            return;
        }

        Line(md, "Documents of the real-typo corpora (ticket 088): real misspellings of one edit of a token of 5 letters or more whose first letter is kept, every other correction applied, typed in their own layout as typo mode types synthetic typos. A real typo may be any letter and may make a word; one whose typo or original its layout cannot type is skipped. Typo recall over correctable typo tokens; wrong fixes and hints per 1,000 typo tokens.");
        Line(md);
        Line(md, "| Mode | Documents | Words | Typo tokens | Skipped | Correctable | Corrected | Typo recall % | All corrected | Wrong fixes | Wrong fixes / 1k | Hints | Hints / 1k |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (TypoMetrics real in corpus.RealTypo)
        {
            Line(md, $"| {RealName(real)} | {N(real.Documents)} | {N(real.Words)} | {N(real.TypoTokens)} | {N(real.Skipped)} | {N(real.Correctable)} | {N(real.CorrectableCorrected)} | {R(Percent(real.CorrectableCorrected, real.Correctable))} | {N(real.Corrected)} | {N(real.WrongFixes)} | {R(PerThousand(real.WrongFixes, real.TypoTokens))} | {N(real.Hints)} | {R(PerThousand(real.Hints, real.TypoTokens))} |");
        }

        TypoEditKind[] kinds = Enum.GetValues<TypoEditKind>();
        Line(md);
        Line(md, "### Edit kinds: synthetic and real");
        Line(md);
        Line(md, "Each kind's share of the typo tokens of typo mode (synthetic) and of real-typo mode (real). Every synthetic substitution and insertion is a neighbouring key; the last column counts the real ones that are, with their share of the real substitutions and insertions.");
        Line(md);
        Line(md, $"| Language | {string.Join(" | ", kinds.Select(kind => $"{kind} synthetic | {kind} real"))} | Neighbouring keys (real) |");
        Line(md, $"|---|{string.Concat(kinds.Select(_ => "---|---|"))}---|");
        foreach (TypoMetrics real in corpus.RealTypo)
        {
            TypoMetrics? synthetic = corpus.Typo.FirstOrDefault(typo => typo.To == real.To);
            int keyed = real.Kinds.GetValueOrDefault(TypoEditKind.Substitution) + real.Kinds.GetValueOrDefault(TypoEditKind.Insertion);
            string shares = string.Join(" | ", kinds.Select(kind =>
                $"{Share(synthetic?.Kinds.GetValueOrDefault(kind) ?? 0, synthetic?.TypoTokens ?? 0)} | {Share(real.Kinds.GetValueOrDefault(kind), real.TypoTokens)}"));
            Line(md, $"| {real.To} | {shares} | {N(real.NeighbourKeys)} ({Share(real.NeighbourKeys, keyed)}) |");
        }

        NotCorrectable(md, "### Real typo tokens that are not correctable", corpus.RealTypo, RealName);
    }

    private static string RealName(TypoMetrics real) => $"{real.To} real typo";

    /// <summary>A count's share in percent, or – where nothing was counted.</summary>
    private static string Share(int count, int of) => of == 0 ? "–" : $"{R(Percent(count, of))} %";

    private static string ModeName(TypoMetrics typo) => typo.Combined ? $"{typo.From}→{typo.To} combined" : $"{typo.To} typo";

    /// <summary>The timing as JSON.</summary>
    internal static string TimingJson(EvalTiming timing)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, _json))
        {
            json.WriteStartObject();
            json.WriteNumber("format", 1);
            json.WriteStartArray("throughput");
            foreach ((string language, (long words, TimeSpan elapsed)) in timing.ByLanguage)
            {
                json.WriteStartObject();
                json.WriteString("language", language);
                json.WriteNumber("words", words);
                json.WriteNumber("seconds", Math.Round(elapsed.TotalSeconds, 3));
                Rate(json, "wordsPerSecond", WordsPerSecond(words, elapsed));
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartObject("decisionLatency");
            json.WriteNumber("decisions", timing.Decisions.Count);
            Rate(json, "p50Us", Quantile(timing.Decisions, 0.50));
            Rate(json, "p99Us", Quantile(timing.Decisions, 0.99));
            Rate(json, "maxUs", timing.Decisions.Count == 0 ? null : Math.Round(timing.Decisions.Max().TotalMicroseconds, 1));
            json.WriteStartArray("histogram");
            foreach ((string bucket, int count) in Histogram(timing.Decisions))
            {
                json.WriteStartObject();
                json.WriteString("bucketUs", bucket);
                json.WriteNumber("count", count);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>The timing as Markdown.</summary>
    internal static string TimingMarkdown(EvalTiming timing)
    {
        var md = new StringBuilder();
        Line(md, "# EvalHarness timing");
        Line(md);
        Line(md, "Measured, so it differs between runs. Words: the tokens typed in every mode (clean and each broken direction); the time includes the fake platform's simulation.");
        Line(md);
        Line(md, "| Language | Words | Seconds | Words / second |");
        Line(md, "|---|---|---|---|");
        foreach ((string language, (long words, TimeSpan elapsed)) in timing.ByLanguage)
        {
            Line(md, $"| {language} | {N(words)} | {elapsed.TotalSeconds.ToString("0.000", CultureInfo.InvariantCulture)} | {R(WordsPerSecond(words, elapsed))} |");
        }

        Line(md);
        Line(md, $"Decision latency (`EngineMetric.Decision`, {N(timing.Decisions.Count)} decisions): p50 {R(Quantile(timing.Decisions, 0.50))} µs, p99 {R(Quantile(timing.Decisions, 0.99))} µs, max {R(timing.Decisions.Count == 0 ? null : Math.Round(timing.Decisions.Max().TotalMicroseconds, 1))} µs.");
        Line(md);
        Line(md, "| Bucket (µs) | Decisions |");
        Line(md, "|---|---|");
        foreach ((string bucket, int count) in Histogram(timing.Decisions))
        {
            Line(md, $"| {bucket} | {N(count)} |");
        }

        return md.ToString();
    }

    /// <summary>The histogram's buckets: <c>&lt; 25</c>, <c>&lt; 50</c>, …, <c>≥ 5000</c>, with their counts.</summary>
    internal static IReadOnlyList<(string Bucket, int Count)> Histogram(IReadOnlyList<TimeSpan> durations)
    {
        int[] counts = new int[LatencyBucketsUs.Count + 1];
        foreach (TimeSpan duration in durations)
        {
            int bucket = 0;
            while (bucket < LatencyBucketsUs.Count && duration.TotalMicroseconds >= LatencyBucketsUs[bucket])
            {
                bucket++;
            }

            counts[bucket]++;
        }

        return
        [
            .. LatencyBucketsUs.Select((bound, i) => ($"< {bound}", counts[i])),
            ($"≥ {LatencyBucketsUs[^1]}", counts[^1]),
        ];
    }

    /// <summary>A quantile of durations in microseconds (nearest rank), rounded to 0.1; <c>null</c> for none.</summary>
    internal static double? Quantile(IReadOnlyList<TimeSpan> durations, double q)
    {
        if (durations.Count == 0)
        {
            return null;
        }

        TimeSpan[] sorted = [.. durations.Order()];
        int rank = (int)Math.Ceiling(q * sorted.Length);
        return Math.Round(sorted[Math.Clamp(rank, 1, sorted.Length) - 1].TotalMicroseconds, 1);
    }

    private static double? PerTenThousand(int count, int words) => words == 0 ? null : Math.Round(count * 10_000.0 / words, 4);

    private static double? PerHundredThousand(int count, int words) => words == 0 ? null : Math.Round(count * 100_000.0 / words, 4);

    private static double? PerThousand(int count, int of) => of == 0 ? null : Math.Round(count * 1_000.0 / of, 4);

    private static double? Percent(int count, int of) => of == 0 ? null : Math.Round(count * 100.0 / of, 4);

    private static double? WordsPerSecond(long words, TimeSpan elapsed) => elapsed <= TimeSpan.Zero ? null : Math.Round(words / elapsed.TotalSeconds, 0);

    private static string Name(CorpusSplit split) => split == CorpusSplit.Calibration ? "calibration" : "gate";

    private static void Rate(Utf8JsonWriter json, string name, double? value)
    {
        if (value is { } number)
        {
            json.WriteNumber(name, number);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static void Counts(Utf8JsonWriter json, Counters counters)
    {
        json.WriteStartObject("counters");
        foreach ((string name, int count) in counters.Counts)
        {
            json.WriteNumber(name, count);
        }

        json.WriteEndObject();
    }

    private static void Golden(Utf8JsonWriter json, string name, GoldenResult? result)
    {
        if (result is null)
        {
            json.WriteNull(name);
            return;
        }

        json.WriteStartObject(name);
        json.WriteNumber("cases", result.Cases);
        json.WriteStartArray("differences");
        foreach (GoldenDifference difference in result.Differences)
        {
            json.WriteStartObject();
            json.WriteString("id", difference.Id);
            json.WriteString("file", difference.File);
            json.WriteNumber("line", difference.Line);
            json.WriteString("expected", difference.Expected);
            json.WriteString("actual", difference.Actual);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void Golden(StringBuilder md, string title, string what, GoldenResult? result)
    {
        Line(md);
        Line(md, $"## {title}");
        Line(md);
        if (result is null)
        {
            Line(md, "Not run.");
            return;
        }

        Line(md, $"{N(result.Cases)} cases, {N(result.Differences.Count)} {what}.");
        if (result.Differences.Count == 0)
        {
            return;
        }

        Line(md);
        Line(md, "| Case | Line | Expected | Actual |");
        Line(md, "|---|---|---|---|");
        foreach (GoldenDifference difference in result.Differences)
        {
            Line(md, $"| `{difference.Id}` | {difference.File}:{difference.Line} | {Cell(difference.Expected)} | {Cell(difference.Actual)} |");
        }
    }

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal);

    private static string N(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string R(double? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "–";

    private static void Line(StringBuilder md, string text = "") => md.Append(text).Append('\n');
}
