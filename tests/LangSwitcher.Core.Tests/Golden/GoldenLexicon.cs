using System.Globalization;

namespace LangSwitcher.Core.Tests.Golden;

/// <summary>
/// The fixture lexicon of the golden suite (ticket 032): <c>tests/golden/lexicon.tsv</c>, authored for the tests and
/// copied next to them. Each word has its language, frequency class and character-model log-probability per character
/// and word end.
/// </summary>
internal static class GoldenLexicon
{
    /// <summary>The log-probability per character and word end of every string a language does not list.</summary>
    internal const double UnlistedPerSymbol = -4.5;

    private const string Header = "language\tword\tclass\tperSymbol";

    private static readonly Lazy<(string Language, string Word, byte Class, double PerSymbol)[]> _words = new(() => Parse(File.ReadAllLines(GoldenCase.PathOf("lexicon.tsv"))));

    /// <summary>Every word of the file, in its order.</summary>
    internal static IReadOnlyList<(string Language, string Word, byte Class, double PerSymbol)> Words => _words.Value;

    private static (string Language, string Word, byte Class, double PerSymbol)[] Parse(string[] lines)
    {
        string[] rows = [.. lines.Where(line => line.Length > 0 && !line.StartsWith('#'))];
        if (rows.Length == 0 || rows[0] != Header)
        {
            throw new FormatException($"lexicon.tsv: the header must be \"{Header}\".");
        }

        return [.. rows.Skip(1).Select(row => row.Split('\t') is [string language, string word, string frequencyClass, string perSymbol]
            ? (language, word, byte.Parse(frequencyClass, CultureInfo.InvariantCulture), double.Parse(perSymbol, CultureInfo.InvariantCulture))
            : throw new FormatException($"lexicon.tsv: \"{row}\" is no <language> <word> <class> <perSymbol>."))];
    }
}
