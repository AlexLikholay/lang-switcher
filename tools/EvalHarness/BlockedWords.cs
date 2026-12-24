using System.Globalization;
using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>How many tokens stand in each position of a document (ticket 123).</summary>
/// <param name="First">The document's first token.</param>
/// <param name="AfterSentenceEnd">After a token that ends in <c>.</c>, <c>!</c>, <c>?</c> or <c>…</c>.</param>
/// <param name="Elsewhere">Anywhere else.</param>
internal readonly record struct PositionCounts(int First, int AfterSentenceEnd, int Elsewhere)
{
    /// <summary>Every token.</summary>
    internal int Total => First + AfterSentenceEnd + Elsewhere;

    /// <summary>The counts with one token more.</summary>
    internal PositionCounts With(ShortWordPosition position) => position switch
    {
        ShortWordPosition.First => this with { First = First + 1 },
        ShortWordPosition.AfterSentenceEnd => this with { AfterSentenceEnd = AfterSentenceEnd + 1 },
        _ => this with { Elsewhere = Elsewhere + 1 },
    };
}

/// <summary>
/// A blocked word (CONTEXT; ticket 123): a word of a pack, in one case, whose keys type, in the current layout of another
/// script, a word of that layout's language (the veto keeps it, ADR-0005) or of another installed language of its script (ADR-0036).
/// </summary>
/// <param name="Language">The word's language.</param>
/// <param name="Word">The word, in the case typed.</param>
/// <param name="FrequencyClass">Its frequency class.</param>
/// <param name="Layout">The language of the layout current while it is typed.</param>
/// <param name="AsTyped">What that layout types for the word's keys, punctuation at its edges included.</param>
/// <param name="Blocker">The as-typed core, the word that is kept.</param>
/// <param name="BlockedBy">The languages it is a word of, the current layout's first where it is one.</param>
/// <param name="BlockerClass">Its highest frequency class among them.</param>
/// <param name="Lead">The word's score less the blocker's best one among them, each without context.</param>
/// <param name="Clean">The blocker's tokens, in this case, in every clean corpus and authored set.</param>
/// <param name="WinsBack">The word's tokens, in this case, in its own corpus.</param>
internal sealed record BlockedWord(
    string Language,
    string Word,
    byte FrequencyClass,
    string Layout,
    string AsTyped,
    string Blocker,
    IReadOnlyList<string> BlockedBy,
    byte BlockerClass,
    double Lead,
    PositionCounts Clean,
    PositionCounts WinsBack)
{
    /// <summary>The direction as a run's report names it: the current layout's language, then the word's.</summary>
    internal string Direction => $"{Layout}→{Language}";
}

/// <summary>
/// The blocked words of every length (ticket 123), from the packs and the corpora alone, without the engine. Every form of a
/// pack's lexicon is typed as the lexicon holds it and, where it is in lower case, with a capital first letter, in each other
/// installed layout of another script; ALL CAPS of 2 letters or more is left out, as the token filter keeps most of it. The
/// target words are walked, not the blockers, so that a word typed with punctuation keys at its edges is found too
/// (<c>будь</c> is <c>,elm</c>), and words the corpora lack.
/// </summary>
internal static class BlockedWords
{
    /// <summary>Measures the blocked words of the installed layouts' packs.</summary>
    /// <param name="installed">The installed layouts, one per language with a pack.</param>
    /// <param name="packs">The packs.</param>
    /// <param name="forms">Every form of each language's lexicon.</param>
    /// <param name="weights">The weights the scores are taken with.</param>
    /// <param name="corpus">The corpus documents: clean text, and broken text in broken mode.</param>
    /// <param name="authored">The authored documents: clean text only.</param>
    /// <returns>The blocked words, by direction, then by what they win back, their lead and the word.</returns>
    internal static IReadOnlyList<BlockedWord> Measure(
        IReadOnlyList<LayoutInfo> installed,
        ILexiconProvider packs,
        IReadOnlyDictionary<string, IEnumerable<string>> forms,
        ScoringWeights weights,
        IReadOnlyList<CorpusDocument> corpus,
        IReadOnlyList<CorpusDocument> authored)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(corpus);
        ArgumentNullException.ThrowIfNull(authored);
        var clean = new Dictionary<string, PositionCounts>(StringComparer.Ordinal);
        var typed = new Dictionary<(string Language, string Word), PositionCounts>();
        Count(corpus.Concat(authored), (_, core, position) => clean[core] = clean.GetValueOrDefault(core).With(position));
        Count(corpus, (language, core, position) => typed[(language, core)] = typed.GetValueOrDefault((language, core)).With(position));

        var scorer = new Scorer(weights, new Evaluation.NoUserData());
        List<BlockedWord> rows = [];
        foreach (LayoutInfo own in installed)
        {
            if (packs.LanguageInfoFor(own.Language) is not { } facts || packs.LexiconFor(own.Language) is not { } lexicon || packs.CharModelFor(own.Language) is not { } charModel)
            {
                continue;
            }

            Dictionary<char, Keystroke> keysOf = SelectionConversion.KeysOf(own.Map);
            foreach (LayoutInfo current in installed)
            {
                if (packs.LanguageInfoFor(current.Language) is not { } currentFacts || currentFacts.Script == facts.Script)
                {
                    continue;
                }

                LayoutInfo[] keepers = [.. installed
                    .Where(layout => packs.LanguageInfoFor(layout.Language)?.Script == currentFacts.Script && packs.LexiconFor(layout.Language) is not null && packs.CharModelFor(layout.Language) is not null)
                    .OrderBy(layout => layout != current)];
                foreach (string word in forms[own.Language].SelectMany(Cases).Distinct(StringComparer.Ordinal))
                {
                    if (AsTyped(word, keysOf, current.Map) is not var (asTyped, blocker))
                    {
                        continue;
                    }

                    string[] blockedBy = [.. keepers.Select(layout => layout.Language).Where(language =>
                        packs.LexiconFor(language)!.TryGetFrequency(blocker, out byte blockerClass) && blockerClass >= packs.LanguageInfoFor(language)!.MinVetoFreq)];
                    if (blockedBy.Length == 0)
                    {
                        continue;
                    }

                    ScoreTerms target = scorer.Terms(word, own.Language, lexicon, charModel);
                    ScoreTerms[] readings = [.. blockedBy.Select(language => scorer.Terms(blocker, language, packs.LexiconFor(language)!, packs.CharModelFor(language)!))];
                    rows.Add(new BlockedWord(
                        own.Language,
                        word,
                        target.FrequencyClass,
                        current.Language,
                        asTyped,
                        blocker,
                        blockedBy,
                        readings.Max(reading => reading.FrequencyClass),
                        target.ScoreWith(weights, 0) - readings.Max(reading => reading.ScoreWith(weights, 0)),
                        clean.GetValueOrDefault(blocker),
                        typed.GetValueOrDefault((own.Language, word))));
                }
            }
        }

        return [.. rows
            .OrderBy(row => row.Direction, StringComparer.Ordinal)
            .ThenByDescending(row => row.WinsBack.Total)
            .ThenByDescending(row => row.Lead)
            .ThenBy(row => row.Word, StringComparer.Ordinal)];
    }

    /// <summary>The cases a form is typed in: its own and, for one in lower case, with a capital first letter; none in ALL CAPS.</summary>
    private static IEnumerable<string> Cases(string form)
    {
        if (form.Length > 1 && !form.Any(char.IsLower))
        {
            yield break;
        }

        yield return form;
        if (!form.Any(char.IsUpper))
        {
            yield return string.Concat(char.ToUpperInvariant(form[0]).ToString(), form.AsSpan(1));
        }
    }

    /// <summary>What a word's keys type in another layout, and its core there; <see langword="null"/> where either layout lacks a key or the core is empty.</summary>
    private static (string AsTyped, string Core)? AsTyped(string word, Dictionary<char, Keystroke> keysOf, LayoutMap current)
    {
        var keys = new Keystroke[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            if (!keysOf.TryGetValue(word[i], out keys[i]))
            {
                return null;
            }
        }

        return Segmentation.Interpret(keys, current) is { } reading
            && Rendering.Render(keys, current) is { } asTyped
            && Rendering.Render(keys.AsSpan()[reading.Core], current) is { Length: > 0 } core
                ? (asTyped, core)
                : null;
    }

    /// <summary>Gives each token's language, its text without the edges that are no letter or digit, and its position.</summary>
    private static void Count(IEnumerable<CorpusDocument> documents, Action<string, string, ShortWordPosition> count)
    {
        foreach (CorpusDocument document in documents)
        {
            string? previous = null;
            foreach (string token in Corpus.Tokens(document.Text))
            {
                ShortWordPosition position = ShortWords.PositionAfter(previous);
                previous = token;
                if (ShortWords.Core(token) is { Length: > 0 } core)
                {
                    count(document.Language, core, position);
                }
            }
        }
    }
}

/// <summary>The blocked words' report (ticket 123): Markdown for review, TSV with every row.</summary>
internal static class BlockedWordsWriter
{
    /// <summary>The fewest tokens a word wins back to be in the Markdown.</summary>
    internal const int FewestTokens = 5;

    /// <summary>The lowest class of a word in the Markdown that wins less back: about 4 of a million tokens, words the corpora may lack.</summary>
    internal const int CommonClass = 13;

    /// <summary>The Markdown report: the words that win back <see cref="FewestTokens"/> or more, then the other common ones.</summary>
    /// <param name="rows">The blocked words.</param>
    internal static string Markdown(IReadOnlyList<BlockedWord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var md = new StringBuilder();
        Line(md, "# Words the current layout's lexicon blocks");
        Line(md);
        Line(md, "Each word, in one case, whose keys type a word of the current layout's language, or of another installed one of its script (ticket 123). *By*: the languages the blocker is a word of. *Class*: the word's, then its blocker's. *Lead*: the word's score less the blocker's, without context. *Clean*: the blocker's tokens in this case in every clean corpus and authored set. *Wins back*: the word's tokens in its own corpus. Counts are first in a document / after a sentence's end / elsewhere.");
        foreach (IGrouping<string, BlockedWord> direction in rows.GroupBy(row => row.Direction))
        {
            BlockedWord[] winning = [.. direction.Where(row => row.WinsBack.Total >= FewestTokens)];
            BlockedWord[] common = [.. direction.Where(row => row.WinsBack.Total < FewestTokens && row.FrequencyClass >= CommonClass)
                .OrderByDescending(row => row.FrequencyClass).ThenByDescending(row => row.Lead).ThenBy(row => row.Word, StringComparer.Ordinal)];
            Line(md);
            Line(md, $"## {direction.Key}");
            Line(md);
            Line(md, $"{N(direction.Count())} blocked words; {N(winning.Length)} win back {FewestTokens} tokens or more, {N(winning.Sum(row => row.WinsBack.Total))} in all; {N(common.Length)} others are in class {CommonClass} or higher.");
            Table(md, winning);
            Table(md, common);
        }

        return md.ToString();
    }

    /// <summary>Every blocked word, one per line.</summary>
    /// <param name="rows">The blocked words.</param>
    internal static string Tsv(IReadOnlyList<BlockedWord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var tsv = new StringBuilder();
        Line(tsv, "direction\tword\tclass\tasTyped\tblocker\tblockedBy\tblockerClass\tlead\tcleanFirst\tcleanAfterEnd\tcleanElsewhere\twinsFirst\twinsAfterEnd\twinsElsewhere");
        foreach (BlockedWord row in rows)
        {
            Line(tsv, string.Join('\t', row.Direction, row.Word, row.FrequencyClass, row.AsTyped, row.Blocker, string.Join(',', row.BlockedBy), row.BlockerClass, Lead(row),
                row.Clean.First, row.Clean.AfterSentenceEnd, row.Clean.Elsewhere, row.WinsBack.First, row.WinsBack.AfterSentenceEnd, row.WinsBack.Elsewhere));
        }

        return tsv.ToString();
    }

    private static void Table(StringBuilder md, BlockedWord[] rows)
    {
        if (rows.Length == 0)
        {
            return;
        }

        Line(md);
        Line(md, "| Word | As typed | By | Class | Lead | Clean | Wins back |");
        Line(md, "|---|---|---|---|---|---|---|");
        foreach (BlockedWord row in rows)
        {
            Line(md, $"| {row.Word} | {row.AsTyped.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal)} | {string.Join(", ", row.BlockedBy)} | {row.FrequencyClass}, {row.BlockerClass} | {Lead(row)} | {Counts(row.Clean)} | {Counts(row.WinsBack)} |");
        }
    }

    private static string Lead(BlockedWord row) => row.Lead.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Counts(PositionCounts counts) => $"{N(counts.First)} / {N(counts.AfterSentenceEnd)} / {N(counts.Elsewhere)}";

    private static string N(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static void Line(StringBuilder text, string line = "") => text.Append(line).Append('\n');
}
