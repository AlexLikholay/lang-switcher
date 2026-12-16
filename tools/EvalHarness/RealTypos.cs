using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>A document of a real-typo corpus (ticket 088): its text as typed, with real typos, and its text corrected.</summary>
/// <param name="Language">The document's language, the name of its directory.</param>
/// <param name="Typed">The text as typed: <paramref name="Text"/> with its real typo tokens in place of their originals.</param>
/// <param name="Text">The text corrected; its split is that of a corpus document of this text.</param>
internal sealed record RealTypoDocument(string Language, string Typed, string Text);

/// <summary>
/// Real typos (ticket 088): the pairs of a correction that EvalHarness types as typos, as ticket 080's synthetic typos are:
/// one edit (Damerau–Levenshtein 1) of a token's core of <see cref="TypoGenerator.MinLetters"/> letters or more, letters
/// only, whose first letter is kept, the token's edges (the characters before its first letter and after its last) the same.
/// The edit's kind and position are those of <see cref="TypoGenerator"/>'s edits: a letter added next to the same letter
/// is a doubled letter, at the second of the two; of the letters that could have gone or come, the first after the first
/// letter is named. Unlike the synthetic ones, a real typo may be any letter and may make a word.
/// </summary>
internal static class RealTypoPairs
{
    /// <summary>The real typo of a token, or none.</summary>
    /// <param name="original">The token corrected.</param>
    /// <param name="typed">The token as typed.</param>
    internal static TypoEdit? EditOf(string original, string typed)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(typed);
        if (Split(original) is not { } o || Split(typed) is not { } t || o.Before != t.Before || o.After != t.After)
        {
            return null;
        }

        return EditOfCores(o.Core, t.Core) is { } edit ? new TypoEdit(typed, edit.Kind, edit.Position) : null;
    }

    /// <summary>
    /// The token to type for a pair of a correction: the original's edges around the typed core, where the cores are a real
    /// typo; none otherwise.
    /// </summary>
    /// <param name="original">The token corrected.</param>
    /// <param name="typed">The token as typed.</param>
    internal static string? TypedToken(string original, string typed)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(typed);
        return Split(original) is { } o && Split(typed) is { } t && EditOfCores(o.Core, t.Core) is not null ? o.Before + t.Core + o.After : null;
    }

    /// <summary>
    /// Whether a real typo's letter was typed with a key that neighbours the letters' own (<see cref="IsoKeyboard"/>): a
    /// substitution by a neighbour of the letter replaced, an insertion of a neighbour of the letter before or after it. The
    /// synthetic typos of these two kinds are all so (ticket 080).
    /// </summary>
    /// <param name="original">The token corrected.</param>
    /// <param name="edit">Its real typo.</param>
    /// <param name="layout">The layout both are typed in.</param>
    internal static bool ByNeighbourKey(string original, TypoEdit edit, LayoutInfo layout)
    {
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(layout);
        if (edit.Kind is not (TypoEditKind.Substitution or TypoEditKind.Insertion) || Split(original) is not { } o || Split(edit.Typo) is not { } t
            || Evaluation.KeysOf(o.Core, layout) is not { } keys || keys.Length != o.Core.Length
            || Evaluation.KeysOf(t.Core[edit.Position].ToString(), layout) is not [Keystroke typedKey])
        {
            return false;
        }

        int p = edit.Position;
        return edit.Kind == TypoEditKind.Substitution
            ? IsoKeyboard.AreNeighbours(keys[p].Code, typedKey.Code)
            : IsoKeyboard.AreNeighbours(keys[p - 1].Code, typedKey.Code) || (p < keys.Length && IsoKeyboard.AreNeighbours(keys[p].Code, typedKey.Code));
    }

    /// <summary>
    /// A text with real typos and its correction, aligned token by token (both normalised as <see cref="CorpusText"/> does):
    /// the correction's tokens, but where a run of tokens is replaced by as many, each pair that is a real typo keeps its typed
    /// token (<see cref="TypedToken"/>); every other correction is applied. None where no real typo is left.
    /// </summary>
    /// <param name="source">The text as written.</param>
    /// <param name="correction">The text corrected.</param>
    internal static (string Typed, string Text)? Align(string source, string correction)
    {
        IReadOnlyList<string> s = Corpus.Tokens(CorpusText.Normalize(source));
        IReadOnlyList<string> c = Corpus.Tokens(CorpusText.Normalize(correction));
        int[,] longest = new int[s.Count + 1, c.Count + 1];
        for (int i = s.Count - 1; i >= 0; i--)
        {
            for (int j = c.Count - 1; j >= 0; j--)
            {
                longest[i, j] = s[i] == c[j] ? longest[i + 1, j + 1] + 1 : Math.Max(longest[i + 1, j], longest[i, j + 1]);
            }
        }

        List<string> typed = [];
        List<string> removed = [];
        List<string> added = [];
        bool typo = false;
        void Flush()
        {
            for (int k = 0; k < added.Count; k++)
            {
                string? token = removed.Count == added.Count ? TypedToken(added[k], removed[k]) : null;
                typo |= token is not null;
                typed.Add(token ?? added[k]);
            }

            removed.Clear();
            added.Clear();
        }

        for (int i = 0, j = 0; i < s.Count || j < c.Count;)
        {
            if (i < s.Count && j < c.Count && s[i] == c[j] && longest[i, j] == longest[i + 1, j + 1] + 1)
            {
                Flush();
                typed.Add(c[j]);
                i++;
                j++;
            }
            else if (j < c.Count && (i == s.Count || longest[i, j + 1] >= longest[i + 1, j]))
            {
                added.Add(c[j++]);
            }
            else
            {
                removed.Add(s[i++]);
            }
        }

        Flush();
        return typo ? (string.Join(' ', typed), string.Join(' ', c)) : null;
    }

    /// <summary>A token's edges and core: the letters from its first to its last; none where the core is no letters only.</summary>
    private static (string Before, string Core, string After)? Split(string token)
    {
        if (!token.Any(char.IsLetter))
        {
            return null;
        }

        int first = token.TakeWhile(character => !char.IsLetter(character)).Count();
        int last = token.Length - 1 - token.Reverse().TakeWhile(character => !char.IsLetter(character)).Count();
        string core = token[first..(last + 1)];
        return core.All(char.IsLetter) ? (token[..first], core, token[(last + 1)..]) : null;
    }

    /// <summary>The edit of two cores, letters only, that is a real typo; none otherwise.</summary>
    private static (TypoEditKind Kind, int Position)? EditOfCores(string original, string typed)
    {
        if (original.Length < TypoGenerator.MinLetters || typed.Length == 0 || original == typed || original[0] != typed[0])
        {
            return null;
        }

        if (typed.Length == original.Length - 1)
        {
            for (int i = 1; i < original.Length; i++)
            {
                if (string.CompareOrdinal(original.Remove(i, 1), typed) == 0)
                {
                    return (TypoEditKind.Deletion, i);
                }
            }
        }
        else if (typed.Length == original.Length + 1)
        {
            for (int i = 1; i < typed.Length; i++)
            {
                if (string.CompareOrdinal(typed.Remove(i, 1), original) == 0)
                {
                    return typed[i] == typed[i - 1] ? (TypoEditKind.DoubledLetter, i)
                        : i + 1 < typed.Length && typed[i] == typed[i + 1] ? (TypoEditKind.DoubledLetter, i + 1)
                        : (TypoEditKind.Insertion, i);
                }
            }
        }
        else if (typed.Length == original.Length)
        {
            int[] differ = [.. Enumerable.Range(0, original.Length).Where(i => original[i] != typed[i])];
            if (differ is [int at])
            {
                return (TypoEditKind.Substitution, at);
            }

            if (differ is [int a, int b] && b == a + 1 && original[a] == typed[b] && original[b] == typed[a])
            {
                return (TypoEditKind.Swap, a);
            }
        }

        return null;
    }
}

/// <summary>
/// The real-typo adapters (ticket 088): what turns a real-typo source's downloaded files into pairs of a text as typed and
/// corrected (<see cref="RealTypoPairs.Align"/>), in the files' order. <c>ua-gec</c>: an annotated file of UA-GEC
/// (<c>{error=&gt;edit:::error_type=Type}</c>); each non-empty line is a paragraph, every annotation applied but the
/// <c>Spelling</c> ones whose error and edit hold no white space, which stay as written. <c>spellcheck-benchmark</c>: JSON
/// lines of ai-forever's spellcheck benchmark, each a sentence (<c>source</c>) and its correction (<c>correction</c>).
/// <c>misspellings</c>: the wikitext of Wikipedia's list of common misspellings for machines, each line
/// <c>misspelling-&gt;correction</c>; a line of one correction and no white space is a document of one word.
/// </summary>
internal static partial class RealTypoAdapters
{
    /// <summary>The adapters' names.</summary>
    internal static IReadOnlyList<string> Names { get; } = ["misspellings", "spellcheck-benchmark", "ua-gec"];

    /// <summary>The pairs of a source's files, in the files' order.</summary>
    /// <param name="adapter">The adapter's name, one of <see cref="Names"/>.</param>
    /// <param name="paths">The files.</param>
    /// <exception cref="ArgumentException">The adapter is unknown.</exception>
    internal static IEnumerable<(string Typed, string Text)> Read(string adapter, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Func<TextReader, IEnumerable<(string Typed, string Text)>> read = adapter switch
        {
            "ua-gec" => reader => UaGec(reader.ReadToEnd()),
            "spellcheck-benchmark" => SpellcheckBenchmark,
            "misspellings" => reader => Misspellings(reader.ReadToEnd()),
            _ => throw new ArgumentException($"Unknown real-typo adapter '{adapter}'.", nameof(adapter)),
        };
        return paths.SelectMany(path => ReadFile(path, read));
    }

    /// <summary>The pairs of an annotated UA-GEC file, one per paragraph with a real typo.</summary>
    /// <param name="annotated">The file's text.</param>
    internal static IEnumerable<(string Typed, string Text)> UaGec(string annotated)
    {
        ArgumentNullException.ThrowIfNull(annotated);
        foreach (string line in annotated.Split('\n'))
        {
            string source = Annotation().Replace(line, match =>
                match.Groups[3].Value == "Spelling" && !match.Groups[1].Value.Any(char.IsWhiteSpace) && !match.Groups[2].Value.Any(char.IsWhiteSpace)
                    ? match.Groups[1].Value
                    : match.Groups[2].Value);
            string correction = Annotation().Replace(line, match => match.Groups[2].Value);
            if (RealTypoPairs.Align(source, correction) is { } pair)
            {
                yield return pair;
            }
        }
    }

    /// <summary>The pairs of the spellcheck benchmark's JSON lines, one per sentence with a real typo.</summary>
    /// <param name="reader">The file.</param>
    internal static IEnumerable<(string Typed, string Text)> SpellcheckBenchmark(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        while (reader.ReadLine() is { } line)
        {
            if (line.Trim().Length == 0)
            {
                continue;
            }

            using JsonDocument json = JsonDocument.Parse(line);
            string source = json.RootElement.GetProperty("source").GetString() ?? string.Empty;
            string correction = json.RootElement.GetProperty("correction").GetString() ?? string.Empty;
            if (RealTypoPairs.Align(source, correction) is { } pair)
            {
                yield return pair;
            }
        }
    }

    /// <summary>The pairs of the list of common misspellings for machines: each a document of one word.</summary>
    /// <param name="wikitext">The list's wikitext.</param>
    internal static IEnumerable<(string Typed, string Text)> Misspellings(string wikitext)
    {
        ArgumentNullException.ThrowIfNull(wikitext);
        foreach (string line in wikitext.Split('\n'))
        {
            int arrow = line.IndexOf("->", StringComparison.Ordinal);
            if (arrow < 0)
            {
                continue;
            }

            string typed = CorpusText.Normalize(line[..arrow].Trim());
            string text = CorpusText.Normalize(line[(arrow + 2)..].Trim());
            if (typed.Length > 0 && text.Length > 0 && !typed.Contains(' ', StringComparison.Ordinal) && !text.Contains(' ', StringComparison.Ordinal)
                && !text.Contains(',', StringComparison.Ordinal) && RealTypoPairs.EditOf(text, typed) is not null)
            {
                yield return (typed, text);
            }
        }
    }

    /// <summary>An annotation of UA-GEC: the error, the edit, the error type.</summary>
    [GeneratedRegex(@"\{([^{}]*?)=>([^{}]*?):::error_type=([^{}]*?)\}")]
    private static partial Regex Annotation();

    private static IEnumerable<(string Typed, string Text)> ReadFile(string path, Func<TextReader, IEnumerable<(string Typed, string Text)>> read)
    {
        using Stream file = File.OpenRead(path);
        using Stream content = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionMode.Decompress) : file;
        using var reader = new StreamReader(content, Encoding.UTF8);
        foreach ((string Typed, string Text) pair in read(reader))
        {
            yield return pair;
        }
    }
}

/// <summary>
/// A real-typo corpus (ticket 088): <c>&lt;dir&gt;/&lt;language&gt;/*.tsv</c>, UTF-8; each non-empty line a document,
/// <c>typed&#9;text</c>, two texts of as many tokens that differ only in their real typo tokens. A document belongs to the
/// split of a corpus document of its corrected text (<see cref="Corpus.SplitOf"/>).
/// </summary>
internal static class RealTypoCorpus
{
    /// <summary>The sources' pairs as lines, a pair met before, in the same source or an earlier one, dropped.</summary>
    /// <param name="sources">Each source's name and pairs, in the manifest's order.</param>
    internal static IReadOnlyList<(string Source, IReadOnlyList<string> Lines)> Assemble(IEnumerable<(string Source, IEnumerable<(string Typed, string Text)> Pairs)> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        HashSet<string> seen = new(StringComparer.Ordinal);
        return [.. sources.Select(source => (source.Source, (IReadOnlyList<string>)[.. source.Pairs.Select(pair => $"{pair.Typed}\t{pair.Text}").Where(seen.Add)]))];
    }

    /// <summary>Reads the documents of one split, by language (ordinal), file name (ordinal) and line.</summary>
    /// <param name="directory">The real-typo corpus directory.</param>
    /// <param name="split">The split to read.</param>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    /// <exception cref="FormatException">A line is no pair of texts of as many tokens.</exception>
    internal static IReadOnlyList<RealTypoDocument> Read(string directory, CorpusSplit split)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The real-typo corpus directory {directory} does not exist.");
        }

        List<RealTypoDocument> documents = [];
        foreach (string language in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            foreach (string file in Directory.GetFiles(language, "*.tsv").Order(StringComparer.Ordinal))
            {
                int number = 0;
                foreach (string line in File.ReadLines(file, Encoding.UTF8))
                {
                    number++;
                    if (line.Length == 0)
                    {
                        continue;
                    }

                    string[] texts = line.Split('\t');
                    if (texts.Length != 2 || Corpus.Tokens(texts[0]).Count != Corpus.Tokens(texts[1]).Count)
                    {
                        throw new FormatException($"{file}:{number}: not two texts of as many tokens, separated by a tab.");
                    }

                    if (Corpus.SplitOf(texts[1]) == split)
                    {
                        documents.Add(new RealTypoDocument(Path.GetFileName(language), texts[0], texts[1]));
                    }
                }
            }
        }

        return documents;
    }
}
