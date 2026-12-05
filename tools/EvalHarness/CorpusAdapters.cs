using System.IO.Compression;
using System.Text;

namespace EvalHarness;

/// <summary>
/// The corpus adapters (ticket 051): what turns a source's downloaded files into documents, in the files' order.
/// <c>lines</c>: each non-empty line of a UTF-8 text file, plain or gzipped (<c>.gz</c>), is a document (Tatoeba).
/// <c>conllu</c>: the sentences' text (<c>#&#160;text&#160;=</c>) of a CoNLL-U file, joined by paragraph (UD treebanks).
/// <c>wikitext</c>: each file is a Wikipedia revision's wikitext; each prose paragraph is a document (<see cref="Wikitext"/>).
/// </summary>
internal static class CorpusAdapters
{
    /// <summary>The adapters' names.</summary>
    internal static IReadOnlyList<string> Names { get; } = ["conllu", "lines", "wikitext"];

    /// <summary>The documents of a source's files, in the files' order.</summary>
    /// <param name="adapter">The adapter's name, one of <see cref="Names"/>.</param>
    /// <param name="paths">The files.</param>
    /// <exception cref="ArgumentException">The adapter is unknown.</exception>
    internal static IEnumerable<string> Read(string adapter, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Func<TextReader, IEnumerable<string>> read = adapter switch
        {
            "lines" => Lines,
            "conllu" => Conllu,
            "wikitext" => reader => Wikitext.Paragraphs(reader.ReadToEnd()),
            _ => throw new ArgumentException($"Unknown corpus adapter '{adapter}'.", nameof(adapter)),
        };
        return paths.SelectMany(path => ReadFile(path, read));
    }

    /// <summary>The documents of a CoNLL-U file: the sentences' text, joined by paragraph.</summary>
    /// <param name="reader">The file.</param>
    /// <remarks>
    /// A <c># newdoc</c> or <c># newpar</c> comment starts a document; in a file with neither, each sentence is one.
    /// </remarks>
    internal static IEnumerable<string> Conllu(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        List<(bool Starts, string Text)> sentences = [];
        bool starts = false;
        bool marked = false;
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("# newdoc", StringComparison.Ordinal) || line.StartsWith("# newpar", StringComparison.Ordinal))
            {
                starts = true;
                marked = true;
            }
            else if (line.StartsWith("# text = ", StringComparison.Ordinal))
            {
                sentences.Add((starts, line["# text = ".Length..].Trim()));
                starts = false;
            }
        }

        List<string> documents = [];
        var document = new StringBuilder();
        foreach ((bool start, string text) in sentences)
        {
            if ((start || !marked) && document.Length > 0)
            {
                documents.Add(document.ToString());
                document.Clear();
            }

            document.Append(document.Length > 0 ? " " : string.Empty).Append(text);
        }

        if (document.Length > 0)
        {
            documents.Add(document.ToString());
        }

        return documents;
    }

    private static IEnumerable<string> Lines(TextReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            if (line.Trim().Length > 0)
            {
                yield return line.Trim();
            }
        }
    }

    private static IEnumerable<string> ReadFile(string path, Func<TextReader, IEnumerable<string>> read)
    {
        using Stream file = File.OpenRead(path);
        using Stream content = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionMode.Decompress) : file;
        using var reader = new StreamReader(content, Encoding.UTF8);
        foreach (string document in read(reader))
        {
            yield return document;
        }
    }
}
