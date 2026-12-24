using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>How often a text stands in one clean corpus (ticket 038).</summary>
/// <param name="Corpus">The corpus: a language of the corpora (<c>en</c>), or of the authored sets (<c>authored en</c>).</param>
/// <param name="Count">Its tokens that are the text.</param>
internal sealed record CleanCount(string Corpus, int Count);

/// <summary>
/// A short-word rendering (CONTEXT; ticket 038): a word of 1–2 letters of a pack, typed with its own layout's keys while
/// another installed layout is current.
/// </summary>
/// <param name="Language">The word's language: the pack it is a word of.</param>
/// <param name="Word">The word, in the lowest case the lexicon holds it in.</param>
/// <param name="FrequencyClass">Its frequency class in the pack.</param>
/// <param name="Layout">The language of the layout current while it is typed.</param>
/// <param name="Rendering">What that layout types for the word's keys, in lower case.</param>
/// <param name="WordOf">The installed languages whose lexicon holds the rendering, in any case, by the veto's test.</param>
/// <param name="Clean">The clean corpora the rendering stands in, with how often; each would be a false positive.</param>
/// <param name="WinsBack">The word's tokens in its own corpus, each typed in the wrong layout in broken mode.</param>
internal sealed record ShortWordRendering(
    string Language,
    string Word,
    byte FrequencyClass,
    string Layout,
    string Rendering,
    IReadOnlyList<string> WordOf,
    IReadOnlyList<CleanCount> Clean,
    int WinsBack)
{
    /// <summary>Whether the rendering is no word of any installed language and stands in no clean corpus.</summary>
    internal bool IsCandidate => WordOf.Count == 0 && Clean.Count == 0;
}

/// <summary>Where a token stands in its document (ticket 112).</summary>
internal enum ShortWordPosition
{
    /// <summary>The document's first token: the first word of a field, no known sentence start (ADR-0035).</summary>
    First,

    /// <summary>After a token that ends in <c>.</c>, <c>!</c>, <c>?</c> or <c>…</c>: a known sentence start (ADR-0035).</summary>
    AfterSentenceEnd,

    /// <summary>Anywhere else.</summary>
    Elsewhere,
}

/// <summary>The case a short word is written in (ticket 112).</summary>
internal enum ShortWordCase
{
    /// <summary>No capital first letter: <c>vs</c>.</summary>
    Lower,

    /// <summary>A capital first letter, the second lower case or none: <c>Vs</c>, <c>I</c>.</summary>
    Title,

    /// <summary>Two capitals: <c>VS</c>.</summary>
    Upper,
}

/// <summary>How many tokens stand in one position and case (ticket 112).</summary>
/// <param name="Position">Their position.</param>
/// <param name="Case">Their case.</param>
/// <param name="Count">How many.</param>
internal sealed record ShortWordUse(ShortWordPosition Position, ShortWordCase Case, int Count);

/// <summary>
/// A blocked short word (CONTEXT; ticket 112): a short-word rendering that is a word of the current layout's language, so
/// that the veto keeps it as typed.
/// </summary>
/// <param name="Language">The word's language.</param>
/// <param name="Word">The word, in lower case.</param>
/// <param name="Layout">The language of the layout current while it is typed.</param>
/// <param name="Rendering">What that layout types for the word's keys, in lower case.</param>
/// <param name="BlockedIn">The cases the veto keeps the rendering in: by its exact form or its lower-cased one.</param>
/// <param name="Clean">The rendering's tokens in every clean corpus and authored set, by position and case.</param>
/// <param name="WinsBack">The word's tokens in its own corpus, by position and case.</param>
internal sealed record BlockedShortWord(
    string Language,
    string Word,
    string Layout,
    string Rendering,
    IReadOnlyList<ShortWordCase> BlockedIn,
    IReadOnlyList<ShortWordUse> Clean,
    IReadOnlyList<ShortWordUse> WinsBack);

/// <summary>
/// Short words measured for conversion on their own (ticket 038), from the packs and the corpora alone, without the engine.
/// A word is any string of 1–2 lower-case letters of its pack's alphabet that the lexicon holds in lower case, capitalised
/// or in upper case (the most frequent of them). Its rendering is what each other installed layout types for its keys.
/// A token stands for a text when the text is the token without its edges that are neither letters nor digits, or without
/// part of them, in any case: <c>(vs)</c> and <c>VS</c> are <c>vs</c>, <c>,s</c> is <c>,s</c> and <c>s</c> no <c>,s</c>.
/// </summary>
internal static class ShortWords
{
    /// <summary>The longest word measured: a short word has 1–2 characters (ADR-0006).</summary>
    private const int Longest = 2;

    /// <summary>Measures each short-word rendering of the installed layouts' packs.</summary>
    /// <param name="installed">The installed layouts, one per language with a pack.</param>
    /// <param name="packs">The packs.</param>
    /// <param name="corpus">The corpus documents of one split: clean text, and broken text in broken mode.</param>
    /// <param name="authored">The authored documents of the same split: clean text only, as calibration reads them.</param>
    /// <returns>The renderings, by language, layout and word.</returns>
    internal static IReadOnlyList<ShortWordRendering> Measure(
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider packs,
        IReadOnlyList<CorpusDocument> corpus,
        IReadOnlyList<CorpusDocument> authored)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(corpus);
        ArgumentNullException.ThrowIfNull(authored);

        var clean = new Dictionary<(string Corpus, string Text), int>();
        var typed = new Dictionary<(string Language, string Text), int>();
        CountClean(clean, corpus, string.Empty);
        CountClean(clean, authored, "authored ");
        string[] corpusNames = [.. clean.Keys.Select(key => key.Corpus).Distinct().Order(StringComparer.Ordinal)];
        foreach (CorpusDocument document in corpus)
        {
            LayoutInfo? own = installed.FirstOrDefault(layout => layout.Language == document.Language);
            foreach (string token in Corpus.Tokens(document.Text))
            {
                if (own is not null && Core(token) is { Length: > 0 and <= Longest } core && Evaluation.KeysOf(token, own) is not null)
                {
                    Add(typed, (document.Language, core.ToLowerInvariant()));
                }
            }
        }

        List<ShortWordRendering> rows = [];
        foreach (LayoutInfo own in installed)
        {
            if (packs.LanguageInfoFor(own.Language) is not { } info || packs.LexiconFor(own.Language) is not { } lexicon)
            {
                continue;
            }

            foreach (string text in Strings([.. info.Alphabet.Where(char.IsLower).Order()]))
            {
                if (Lookup(lexicon, text, 0) is not (string word, byte frequencyClass) || Evaluation.KeysOf(text, own) is not { } keys)
                {
                    continue;
                }

                foreach (LayoutInfo current in installed.Where(layout => layout != own))
                {
                    string rendering = Evaluation.AsTyped(keys, current.Map).ToLowerInvariant();
                    if (rendering.Length != text.Length || rendering == text)
                    {
                        continue;
                    }

                    string[] wordOf = [.. installed
                        .Where(layout => packs.LexiconFor(layout.Language) is { } other
                            && Lookup(other, rendering, packs.LanguageInfoFor(layout.Language)!.MinVetoFreq) is not null)
                        .Select(layout => layout.Language)];
                    CleanCount[] occurrences = [.. corpusNames
                        .Select(name => new CleanCount(name, clean.GetValueOrDefault((name, rendering))))
                        .Where(count => count.Count > 0)];
                    rows.Add(new ShortWordRendering(own.Language, word, frequencyClass, current.Language, rendering, wordOf, occurrences, typed.GetValueOrDefault((own.Language, text))));
                }
            }
        }

        return rows;
    }

    /// <summary>Measures each blocked short word of the installed layouts' packs by position and case (ticket 112).</summary>
    /// <param name="installed">The installed layouts, one per language with a pack.</param>
    /// <param name="packs">The packs.</param>
    /// <param name="corpus">The corpus documents of one split: clean text, and broken text in broken mode.</param>
    /// <param name="authored">The authored documents of the same split: clean text only.</param>
    /// <returns>The blocked short words, by language, layout and word.</returns>
    internal static IReadOnlyList<BlockedShortWord> MeasureBlocked(
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider packs,
        IReadOnlyList<CorpusDocument> corpus,
        IReadOnlyList<CorpusDocument> authored)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        ArgumentNullException.ThrowIfNull(authored);
        var clean = new Dictionary<(string Text, ShortWordPosition Position, ShortWordCase Case), int>();
        var typed = new Dictionary<(string Language, string Text, ShortWordPosition Position, ShortWordCase Case), int>();
        foreach ((CorpusDocument document, bool own) in corpus.Select(document => (document, true)).Concat(authored.Select(document => (document, false))))
        {
            LayoutInfo? layout = own ? installed.FirstOrDefault(layout => layout.Language == document.Language) : null;
            string? previous = null;
            foreach (string token in Corpus.Tokens(document.Text))
            {
                ShortWordPosition position = PositionAfter(previous);
                previous = token;
                foreach (string text in StandsFor(token.ToLowerInvariant()))
                {
                    Add(clean, (text, position, CaseOf(token)));
                }

                if (layout is not null && Core(token) is { Length: > 0 and <= Longest } core && Evaluation.KeysOf(token, layout) is not null)
                {
                    Add(typed, (document.Language, core.ToLowerInvariant(), position, CaseOf(core)));
                }
            }
        }

        List<BlockedShortWord> rows = [];
        foreach (ShortWordRendering row in Measure(installed, packs, [], []))
        {
            ILexicon lexicon = packs.LexiconFor(row.Layout)!;
            byte minimum = packs.LanguageInfoFor(row.Layout)!.MinVetoFreq;
            ShortWordCase[] blockedIn = [.. Enum.GetValues<ShortWordCase>()
                .Where(shape => (shape != ShortWordCase.Upper || row.Rendering.Length > 1)
                    && (Holds(lexicon, InCase(row.Rendering, shape), minimum) || Holds(lexicon, row.Rendering, minimum)))];
            if (blockedIn.Length == 0)
            {
                continue;
            }

            string word = row.Word.ToLowerInvariant();
            rows.Add(new BlockedShortWord(
                row.Language,
                word,
                row.Layout,
                row.Rendering,
                blockedIn,
                Uses((position, shape) => clean.GetValueOrDefault((row.Rendering, position, shape))),
                Uses((position, shape) => typed.GetValueOrDefault((row.Language, word, position, shape)))));
        }

        return rows;
    }

    /// <summary>The counts that are not zero, by position, then case.</summary>
    private static ShortWordUse[] Uses(Func<ShortWordPosition, ShortWordCase, int> count) =>
        [.. from position in Enum.GetValues<ShortWordPosition>()
            from shape in Enum.GetValues<ShortWordCase>()
            let use = new ShortWordUse(position, shape, count(position, shape))
            where use.Count > 0
            select use];

    /// <summary>The case of a token's letters.</summary>
    private static ShortWordCase CaseOf(string token)
    {
        char[] letters = [.. token.Where(char.IsLetter)];
        return letters.Length == 0 || !char.IsUpper(letters[0]) ? ShortWordCase.Lower
            : letters.Length > 1 && Array.TrueForAll(letters, char.IsUpper) ? ShortWordCase.Upper
            : ShortWordCase.Title;
    }

    /// <summary>A lower-case text in a case.</summary>
    internal static string InCase(string text, ShortWordCase shape) => shape switch
    {
        ShortWordCase.Lower => text,
        ShortWordCase.Title => string.Concat(char.ToUpperInvariant(text[0]).ToString(), text[1..]),
        _ => text.ToUpperInvariant(),
    };

    private static bool Holds(ILexicon lexicon, string form, byte minimum) =>
        lexicon.TryGetFrequency(form, out byte frequencyClass) && frequencyClass >= minimum;

    /// <summary>Counts each token once for each text of 1–2 characters it stands for, by corpus: the language with a prefix.</summary>
    private static void CountClean(Dictionary<(string Corpus, string Text), int> counts, IReadOnlyList<CorpusDocument> documents, string prefix)
    {
        foreach (CorpusDocument document in documents)
        {
            foreach (string token in Corpus.Tokens(document.Text))
            {
                foreach (string text in StandsFor(token.ToLowerInvariant()))
                {
                    Add(counts, (prefix + document.Language, text));
                }
            }
        }
    }

    /// <summary>The texts of 1–2 characters a (case-folded) token stands for: itself less some of its edges that are no letter or digit.</summary>
    private static IEnumerable<string> StandsFor(string token)
    {
        int lead = token.TakeWhile(character => !char.IsLetterOrDigit(character)).Count();
        if (lead == token.Length)
        {
            return Enumerable.Range(0, token.Length)
                .SelectMany(start => Enumerable.Range(1, Math.Min(Longest, token.Length - start)).Select(length => token.Substring(start, length)))
                .Distinct(StringComparer.Ordinal);
        }

        int trail = token.Reverse().TakeWhile(character => !char.IsLetterOrDigit(character)).Count();
        if (token.Length - lead - trail > Longest)
        {
            return [];
        }

        return Enumerable.Range(0, lead + 1)
            .SelectMany(start => Enumerable.Range(0, trail + 1).Select(cut => token[(lead - start)..(token.Length - trail + cut)]))
            .Where(text => text.Length <= Longest)
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>The position of the token after another, or of a document's first token.</summary>
    /// <param name="previous">The token before it; <see langword="null"/> where there is none.</param>
    internal static ShortWordPosition PositionAfter(string? previous) =>
        previous is null ? ShortWordPosition.First
        : TypoClassifier.IsSentenceStart(previous) ? ShortWordPosition.AfterSentenceEnd
        : ShortWordPosition.Elsewhere;

    /// <summary>A token without its edges that are no letter or digit.</summary>
    internal static string Core(string token) => token.Trim([.. token.Where(character => !char.IsLetterOrDigit(character)).Distinct()]);

    /// <summary>Every string of one or two of the letters, in order.</summary>
    private static IEnumerable<string> Strings(char[] letters) =>
        letters.Select(letter => letter.ToString()).Concat(letters.SelectMany(first => letters.Select(second => string.Concat(first, second))));

    /// <summary>The lowest-case form of a lower-case text the lexicon holds at the class given or more, with its highest class.</summary>
    private static (string Word, byte FrequencyClass)? Lookup(ILexicon lexicon, string text, byte minimum)
    {
        string[] forms = [text, string.Concat(char.ToUpperInvariant(text[0]).ToString(), text[1..]), text.ToUpperInvariant()];
        (string Word, byte FrequencyClass)? found = null;
        foreach (string form in forms.Distinct(StringComparer.Ordinal))
        {
            if (lexicon.TryGetFrequency(form, out byte frequencyClass) && frequencyClass >= minimum)
            {
                found = found is { } earlier ? (earlier.Word, Math.Max(earlier.FrequencyClass, frequencyClass)) : (form, frequencyClass);
            }
        }

        return found;
    }

    private static void Add<TKey>(Dictionary<TKey, int> counts, TKey key)
        where TKey : notnull =>
        counts[key] = counts.GetValueOrDefault(key) + 1;
}

/// <summary>
/// The short-word report (ticket 038): Markdown for review, with the candidates and the other renderings whose word wins
/// something back; TSV with every rendering. A direction is named as the run's report names it: the current layout's
/// language, then the word's.
/// </summary>
internal static class ShortWordsWriter
{
    /// <summary>The Markdown report.</summary>
    /// <param name="rows">The renderings.</param>
    /// <param name="split">The split measured.</param>
    /// <param name="packs">The packs and their SHA-256s.</param>
    /// <param name="corpusDocuments">The corpus documents read.</param>
    /// <param name="authoredDocuments">The authored documents read.</param>
    internal static string Markdown(IReadOnlyList<ShortWordRendering> rows, string split, IReadOnlyList<(string Language, string Sha256)> packs, int corpusDocuments, int authoredDocuments)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(packs);
        var md = new StringBuilder();
        Line(md, "# Short words measured for conversion on their own");
        Line(md);
        Line(md, "Each word of 1–2 letters of each pack, typed with its own layout's keys while another installed layout is current (ticket 038).");
        Line(md, "*Word of*: the installed languages whose lexicon holds the rendering. *Clean text*: the rendering's tokens in each clean corpus, each a false positive of a conversion. *Wins back*: the word's tokens in its own corpus, each typed in the wrong layout in broken mode. A candidate is no word of any installed language and stands in no clean text.");
        Line(md);
        Line(md, $"Split: {split}; {N(corpusDocuments)} corpus and {N(authoredDocuments)} authored documents. Packs: {string.Join(", ", packs.Select(pack => $"{pack.Language} `{pack.Sha256}`"))}.");
        Line(md);
        Line(md, "## Summary");
        Line(md);
        Line(md, "| Direction | Words | Words of a language | In clean text | Candidates | Wins back (candidates) |");
        Line(md, "|---|---|---|---|---|---|");
        foreach (IGrouping<string, ShortWordRendering> direction in rows.GroupBy(Direction).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            Line(md, $"| {direction.Key} | {N(direction.Count())} | {N(direction.Count(row => row.WordOf.Count > 0))} | {N(direction.Count(row => row.Clean.Count > 0))} | {N(direction.Count(row => row.IsCandidate))} | {N(direction.Where(row => row.IsCandidate).Sum(row => row.WinsBack))} |");
        }

        Section(md, "Candidates", "By what they win back", rows.Where(row => row.IsCandidate), "| Direction | Word | Class | Rendering | Wins back |", row => $"{Cell(row.Rendering)} | {N(row.WinsBack)}");
        Section(md, "Not candidates", "By what they would win back", rows.Where(row => !row.IsCandidate), "| Direction | Word | Class | Rendering | Word of | Clean text | Wins back |", row => $"{Cell(row.Rendering)} | {string.Join(", ", row.WordOf)} | {Clean(row)} | {N(row.WinsBack)}");
        return md.ToString();
    }

    /// <summary>A section of renderings that win something back, by what they win back; the others are counted.</summary>
    private static void Section(StringBuilder md, string title, string order, IEnumerable<ShortWordRendering> rows, string header, Func<ShortWordRendering, string> cells)
    {
        ShortWordRendering[] all = [.. rows];
        ShortWordRendering[] winning = [.. all.Where(row => row.WinsBack > 0).OrderByDescending(row => row.WinsBack).ThenBy(Direction, StringComparer.Ordinal).ThenBy(row => row.Word, StringComparer.Ordinal)];
        int rest = all.Length - winning.Length;
        Line(md);
        Line(md, $"## {title}");
        Line(md);
        Line(md, $"{order}; {N(rest)} more that {(rest == 1 ? "wins nothing back is" : "win nothing back are")} in `short-words.tsv`.");
        Line(md);
        Line(md, header);
        Line(md, $"|{string.Concat(Enumerable.Repeat("---|", header.Count(character => character == '|') - 1))}");
        foreach (ShortWordRendering row in winning)
        {
            Line(md, $"| {Direction(row)} | {row.Word} | {row.FrequencyClass} | {cells(row)} |");
        }
    }

    /// <summary>Every rendering, one per line, by direction and word.</summary>
    /// <param name="rows">The renderings.</param>
    internal static string Tsv(IReadOnlyList<ShortWordRendering> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var tsv = new StringBuilder();
        Line(tsv, "direction\tword\tclass\trendering\twordOf\tclean\twinsBack\tcandidate");
        foreach (ShortWordRendering row in rows.OrderBy(Direction, StringComparer.Ordinal).ThenBy(row => row.Word, StringComparer.Ordinal))
        {
            Line(tsv, $"{Direction(row)}\t{row.Word}\t{row.FrequencyClass}\t{row.Rendering}\t{string.Join(",", row.WordOf)}\t{Clean(row)}\t{row.WinsBack}\t{(row.IsCandidate ? "yes" : "no")}");
        }

        return tsv.ToString();
    }

    /// <summary>The blocked short words that win something back, by what they win back (ticket 112).</summary>
    /// <param name="rows">The blocked short words.</param>
    internal static string BlockedMarkdown(IReadOnlyList<BlockedShortWord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        BlockedShortWord[] winning = [.. rows.Where(row => row.WinsBack.Count > 0)
            .OrderByDescending(row => row.WinsBack.Sum(use => use.Count))
            .ThenBy(row => $"{row.Layout}→{row.Language} {row.Word}", StringComparer.Ordinal)];
        int rest = rows.Count - winning.Length;
        var md = new StringBuilder();
        Line(md, "# Short words the current layout's lexicon blocks, by position and case");
        Line(md);
        Line(md, "Each short word whose rendering is a word of the current layout's language (ticket 112). *Blocked in*: the cases the veto keeps. *Clean*: the rendering's tokens in every clean corpus and authored set. *Wins back*: the word's tokens in its own corpus. *First*: the document's first token; *after an end*: after a token ending in `.`, `!`, `?` or `…`. Each cell is lower case / capitalised; ALL CAPS, which the token filter keeps, is left out.");
        Line(md);
        Line(md, $"{N(rest)} more that {(rest == 1 ? "wins nothing back is" : "win nothing back are")} left out.");
        Line(md);
        Line(md, "| Direction | Word | Rendering | Blocked in | Clean, first | Clean, after an end | Clean, elsewhere | Wins back, first | Wins back, after an end | Wins back, elsewhere |");
        Line(md, "|---|---|---|---|---|---|---|---|---|---|");
        foreach (BlockedShortWord row in winning)
        {
            string counts = string.Join(" | ", new[] { row.Clean, row.WinsBack }.SelectMany(uses => Enum.GetValues<ShortWordPosition>()
                .Select(position => $"{N(Count(uses, position, ShortWordCase.Lower))} / {N(Count(uses, position, ShortWordCase.Title))}")));
            Line(md, $"| {row.Layout}→{row.Language} | {row.Word} | {Cell(row.Rendering)} | {string.Join(", ", row.BlockedIn.Select(shape => Cell(ShortWords.InCase(row.Rendering, shape))))} | {counts} |");
        }

        return md.ToString();
    }

    private static int Count(IReadOnlyList<ShortWordUse> uses, ShortWordPosition position, ShortWordCase shape) =>
        uses.Where(use => use.Position == position && use.Case == shape).Sum(use => use.Count);

    private static string Direction(ShortWordRendering row) => $"{row.Layout}→{row.Language}";

    private static string Clean(ShortWordRendering row) => string.Join(", ", row.Clean.Select(count => $"{count.Corpus} {count.Count}"));

    /// <summary>A rendering in a table cell, a pipe or backslash in it escaped.</summary>
    private static string Cell(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal);

    private static string N(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    private static void Line(StringBuilder text, string line = "") => text.Append(line).Append('\n');
}
