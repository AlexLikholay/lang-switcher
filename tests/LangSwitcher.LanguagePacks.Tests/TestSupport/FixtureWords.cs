namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>
/// The fixture word lists of the character model's tests (ticket 042, <c>Fixtures/words-*.txt</c>): real words authored
/// for the tests, whitespace-separated, <c>#</c> starting a comment line.
/// </summary>
internal static class FixtureWords
{
    /// <summary>The distinct words of a language's list, in the list's order.</summary>
    public static IReadOnlyList<string> Of(string language)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", $"words-{language}.txt");
        return
        [
            .. File.ReadLines(path)
                .Where(line => !line.StartsWith('#'))
                .SelectMany(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                .Distinct(StringComparer.Ordinal),
        ];
    }
}
