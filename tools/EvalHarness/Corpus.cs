using System.Security.Cryptography;
using System.Text;

namespace EvalHarness;

/// <summary>The part of a corpus a run reads (ADR-0023): calibration (ticket 052) or the held-out gate (ticket 054).</summary>
public enum CorpusSplit
{
    /// <summary>Documents whose hash's first byte is below 128: threshold calibration.</summary>
    Calibration,

    /// <summary>Documents whose hash's first byte is 128 or more: the CI gate, held out from calibration.</summary>
    Gate,
}

/// <summary>One document of a corpus: a paragraph typed into one field from session start.</summary>
/// <param name="Language">The document's language (BCP-47), the name of its directory.</param>
/// <param name="Text">The document's text: one line of a corpus file.</param>
internal sealed record CorpusDocument(string Language, string Text);

/// <summary>
/// An evaluation corpus (ticket 050; the corpora are ticket 051's): <c>&lt;dir&gt;/&lt;language&gt;/*.txt</c>, UTF-8; each
/// non-empty line of a file is a document. A document belongs to the calibration or the gate split by the SHA-256 of its
/// UTF-8 text, so the split does not depend on the files' names, order or neighbours.
/// </summary>
internal static class Corpus
{
    /// <summary>Reads the documents of one split, by language (ordinal), file name (ordinal) and line.</summary>
    /// <param name="directory">The corpus directory.</param>
    /// <param name="split">The split to read.</param>
    /// <returns>The documents.</returns>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    internal static IReadOnlyList<CorpusDocument> Read(string directory, CorpusSplit split) =>
        [.. ReadFiles(directory, split).Select(document => document.Document)];

    /// <summary>Reads the documents of one split with the name of the file each is in (ticket 051: the stats report).</summary>
    /// <param name="directory">The corpus directory.</param>
    /// <param name="split">The split to read.</param>
    /// <returns>The documents and their files, by language (ordinal), file name (ordinal) and line.</returns>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    internal static IReadOnlyList<(string Language, string File, CorpusDocument Document)> ReadFiles(string directory, CorpusSplit split)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The corpus directory {directory} does not exist.");
        }

        List<(string Language, string File, CorpusDocument Document)> documents = [];
        foreach (string language in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            foreach (string file in Directory.GetFiles(language, "*.txt").Order(StringComparer.Ordinal))
            {
                documents.AddRange(File.ReadLines(file, Encoding.UTF8)
                    .Where(line => line.Length > 0 && SplitOf(line) == split)
                    .Select(line => (Path.GetFileName(language), Path.GetFileName(file), new CorpusDocument(Path.GetFileName(language), line))));
            }
        }

        return documents;
    }

    /// <summary>
    /// Reads every document of a directory in the corpus's form, whatever its split: the chat phrases (ticket 114), which no
    /// calibration reads.
    /// </summary>
    /// <param name="directory">The directory.</param>
    /// <returns>The documents, those of the calibration split first.</returns>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    internal static IReadOnlyList<CorpusDocument> ReadAll(string directory) =>
        [.. Read(directory, CorpusSplit.Calibration), .. Read(directory, CorpusSplit.Gate)];

    /// <summary>The split a document's text belongs to.</summary>
    /// <param name="text">The document's text.</param>
    internal static CorpusSplit SplitOf(string text) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(text))[0] < 128 ? CorpusSplit.Calibration : CorpusSplit.Gate;

    /// <summary>A document's tokens: its runs of characters that are no white space.</summary>
    /// <param name="text">The document's text.</param>
    internal static IReadOnlyList<string> Tokens(string text)
    {
        List<string> tokens = [];
        int start = -1;
        for (int i = 0; i <= text.Length; i++)
        {
            bool white = i == text.Length || char.IsWhiteSpace(text[i]);
            if (!white && start < 0)
            {
                start = i;
            }
            else if (white && start >= 0)
            {
                tokens.Add(text[start..i]);
                start = -1;
            }
        }

        return tokens;
    }
}
