using System.Security.Cryptography;
using System.Text;

namespace EvalHarness;

/// <summary>One source's part of a corpus: its documents, written to <see cref="CorpusBuilder.FileName"/> of its name.</summary>
/// <param name="Source">The source's name.</param>
/// <param name="Documents">Its documents, in the source's order.</param>
internal sealed record CorpusPart(string Source, IReadOnlyList<string> Documents);

/// <summary>
/// Assembles a language's corpus from its sources' documents (ticket 051): each document normalised
/// (<see cref="CorpusText"/>); empty ones dropped; a document met before, in this source or an earlier one, dropped, so
/// that a text falls into one split once; then a source with a word limit is sampled down to it. The sample is the
/// documents in the order of the SHA-256 of <c>sample\n</c> and their text (a hash other than the split's, so that the
/// sample does not lean to one split), taken while fewer words than the limit are taken, and kept in the source's order.
/// </summary>
internal static class CorpusBuilder
{
    /// <summary>Normalises, deduplicates and samples the sources' documents.</summary>
    /// <param name="sources">Each source's name, documents and word limit, in the manifest's order.</param>
    internal static IReadOnlyList<CorpusPart> Assemble(IEnumerable<(string Source, IEnumerable<string> Documents, int? MaxWords)> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<CorpusPart> parts = [];
        foreach ((string source, IEnumerable<string> documents, int? maxWords) in sources)
        {
            List<string> kept = [.. documents.Select(CorpusText.Normalize).Where(document => document.Length > 0 && seen.Add(document))];
            parts.Add(new CorpusPart(source, maxWords is { } limit ? Sample(kept, limit) : kept));
        }

        return parts;
    }

    /// <summary>The name of a source's file in the corpus directory: its name in lower case, other characters as dashes.</summary>
    /// <param name="source">The source's name.</param>
    internal static string FileName(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var name = new StringBuilder();
        foreach (char character in source.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(character) || character == '.')
            {
                name.Append(character);
            }
            else if (name.Length > 0 && name[^1] != '-')
            {
                name.Append('-');
            }
        }

        return name.ToString().TrimEnd('-') + ".txt";
    }

    private static List<string> Sample(List<string> documents, int maxWords)
    {
        HashSet<string> taken = new(StringComparer.Ordinal);
        int words = 0;
        foreach (string document in documents.OrderBy(SampleKey, StringComparer.Ordinal))
        {
            if (words >= maxWords)
            {
                break;
            }

            taken.Add(document);
            words += Corpus.Tokens(document).Count;
        }

        return [.. documents.Where(taken.Contains)];
    }

    private static string SampleKey(string document) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("sample\n" + document)));
}
