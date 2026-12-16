namespace LangPackBuilder.Tests;

/// <summary>
/// Ticket 046: the committed <c>data/packs/spot-words.json</c>, copied next to the tests: the spot list of ticket 045,
/// which CI's report finds in the real packs, with one entry for each committed source manifest's language.
/// </summary>
public sealed class RepositorySpotWordsTests
{
    private static readonly string _path = Path.Combine(AppContext.BaseDirectory, "packs", "spot-words.json");

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> SpotWords => LangPackBuilder.SpotWords.Parse(File.ReadAllText(_path), _path);

    [Fact]
    public void TheSpotWords_HaveTheLanguagesOfTheCommittedSourceManifests()
    {
        string[] languages = [.. Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "sources"), "*.json")
            .Select(path => SourceManifest.Parse(File.ReadAllText(path), path).Language)
            .Order(StringComparer.Ordinal)];

        Assert.Equal(languages, SpotWords.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("en", "hello")]
    [InlineData("en", "don't")]
    [InlineData("ru", "привет")]
    [InlineData("ru", "люблю")]
    [InlineData("ru", "ещё")]
    [InlineData("ru", "еще")]
    [InlineData("uk", "привіт")]
    [InlineData("uk", "дякую")]
    [InlineData("uk", "люблю")]
    [InlineData("uk", "п'ять")]
    [InlineData("uk", "пʼять")]
    public void TheSpotWords_HoldTheSpotListOfTicket045(string language, string word) =>
        Assert.Contains(word, SpotWords[language]);

    [Theory]
    [InlineData("colour")]
    [InlineData("favourite")]
    [InlineData("centre")]
    [InlineData("travelling")]
    [InlineData("organised")]
    [InlineData("realise")]
    [InlineData("metres")]
    [InlineData("behaviour")]
    public void TheSpotWords_HoldBritishSpellingsOfTicket089(string word) =>
        Assert.Contains(word, SpotWords["en"]);
}
