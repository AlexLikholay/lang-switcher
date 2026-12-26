using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace EvalHarness;

/// <summary>
/// The corpus typo list (ADR-0041, ticket 084): misspellings found in the clean evaluation text, each with the word meant,
/// reviewed by hand. A typo correction of a clean token from a listed misspelling into its word is a <em>corpus typo fix</em>,
/// not a false positive. Files <c>&lt;language&gt;.tsv</c>, one entry a line, <c>&lt;as-typed&gt;\t&lt;word&gt;</c>, both lower-cased
/// cores (letters and in-word characters, no edge); empty lines and lines starting with <c>#</c> are skipped. Evaluation data:
/// words of the corpora, never user data.
/// </summary>
internal sealed class CorpusTypoList
{
    private readonly Dictionary<(string Language, string AsTyped), string> _entries;

    private CorpusTypoList(Dictionary<(string Language, string AsTyped), string> entries, string sha256)
    {
        _entries = entries;
        Sha256 = sha256;
    }

    /// <summary>No list: every change of clean text is a false positive.</summary>
    internal static CorpusTypoList Empty { get; } = Parse(new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>The entries of every language.</summary>
    internal int Count => _entries.Count;

    /// <summary>The SHA-256 of the files, by language in ordinal order, each its name, a line feed and its text: the report's provenance.</summary>
    internal string Sha256 { get; }

    /// <summary>Parses the lists of each language.</summary>
    /// <param name="files">Each language's file text, by language.</param>
    /// <returns>The list.</returns>
    /// <exception cref="FormatException">A line is not an entry: its language and line are named.</exception>
    internal static CorpusTypoList Parse(IReadOnlyDictionary<string, string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        Dictionary<(string Language, string AsTyped), string> entries = [];
        var hashed = new StringBuilder();
        foreach ((string language, string text) in files.OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            hashed.Append(language).Append('\n').Append(text);
            string[] lines = text.ReplaceLineEndings("\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                string[] fields = line.Split('\t');
                if (fields.Length != 2 || !IsEntry(fields[0]) || !IsEntry(fields[1]) || fields[0] == fields[1] || fields[0].Count(' ') != fields[1].Count(' '))
                {
                    throw new FormatException($"The corpus typo list of {language}, line {i + 1}: an entry is a misspelt lower-case core, a tab and a different lower-case core, or two such cores and a Space on both sides of the tab.");
                }

                if (!entries.TryAdd((language, fields[0]), fields[1]))
                {
                    throw new FormatException($"The corpus typo list of {language}, line {i + 1}: '{fields[0]}' is listed twice.");
                }
            }
        }

        string sha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashed.ToString())));
        return new CorpusTypoList(entries, sha256);
    }

    /// <summary>Reads the <c>&lt;language&gt;.tsv</c> files of a directory.</summary>
    /// <param name="directory">The directory.</param>
    /// <returns>The list.</returns>
    /// <exception cref="FormatException">A line is not an entry.</exception>
    internal static CorpusTypoList Load(string directory) =>
        Parse(Directory.GetFiles(directory, "*.tsv").ToDictionary(file => Path.GetFileNameWithoutExtension(file), File.ReadAllText, StringComparer.Ordinal));

    /// <summary>Whether a change of a clean token of a language is a corpus typo fix: its core, lower-cased, a listed misspelling and its new core that misspelling's word.</summary>
    /// <param name="language">The token's language.</param>
    /// <param name="asTyped">The token as typed, edges included.</param>
    /// <param name="changed">The token after the change.</param>
    internal bool IsFix(string language, string asTyped, string changed) =>
        _entries.TryGetValue((language, Core(asTyped).ToLower(CultureInfo.InvariantCulture)), out string? word)
        && Core(changed).ToLower(CultureInfo.InvariantCulture) == word;

    /// <summary>A token without the characters before its first letter and after its last.</summary>
    internal static string Core(string token)
    {
        int start = 0;
        int end = token.Length;
        while (start < end && !char.IsLetter(token[start]))
        {
            start++;
        }

        while (end > start && !char.IsLetter(token[end - 1]))
        {
            end--;
        }

        return token[start..end];
    }

    /// <summary>A core, or two with a Space typed in the wrong place (ADR-0076).</summary>
    private static bool IsEntry(string field) => field.Split(' ') is { Length: 1 or 2 } cores && Array.TrueForAll(cores, IsLowerCore);

    private static bool IsLowerCore(string field) =>
        field.Length > 0 && Core(field) == field && field == field.ToLower(CultureInfo.InvariantCulture) && !field.Any(char.IsWhiteSpace);
}
