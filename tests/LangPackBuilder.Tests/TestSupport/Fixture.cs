using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace LangPackBuilder.Tests.TestSupport;

/// <summary>
/// A small Ukrainian fixture pack: two word-form sources (one writes the apostrophe as U+2019, one as U+02BC) and a
/// frequency list, served by a <see cref="FakeHttpHandler"/>, never downloaded.
/// </summary>
internal static class Fixture
{
    public const string WordsUrl = "https://example.org/uk/words.txt";
    public const string MoreWordsUrl = "https://example.org/uk/more-words.txt";
    public const string FrequencyUrl = "https://example.org/uk/frequency.txt";

    public static readonly byte[] Words = Encoding.UTF8.GetBytes("привіт\nдякую\nп’ять\n\nлюблю\n");
    public static readonly byte[] MoreWords = Encoding.UTF8.GetBytes("пʼять\nКиїв\nдякую\n");
    public static readonly byte[] Frequency = Encoding.UTF8.GetBytes("дякую 1000\nпривіт 300\nп'ять 40\nщось 7\n");

    public static FakeHttpHandler Handler() => new FakeHttpHandler()
        .Serve(WordsUrl, Words)
        .Serve(MoreWordsUrl, MoreWords)
        .Serve(FrequencyUrl, Frequency);

    public static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The source manifest of the fixture pack, as a JSON object to change before writing it.</summary>
    public static JsonObject Manifest() => new()
    {
        ["language"] = "uk",
        ["packVersion"] = "0.1.0",
        ["script"] = "Cyrillic",
        ["alphabet"] = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ",
        ["inWordChars"] = "'ʼ-",
        ["minVetoFreq"] = 1,
        ["spellingVariants"] = new JsonObject { ["ґ"] = "г" },
        ["oneLetterWords"] = new JsonArray("а", "б", "в", "є", "ж", "з", "і", "й", "о", "у", "я"),
        ["shortWords"] = new JsonObject(),
        ["sentenceStartWords"] = new JsonObject(),
        ["preferredTwins"] = new JsonObject(),
        ["dominantTwins"] = new JsonObject(),
        ["notWords"] = new JsonArray(),
        ["sources"] = new JsonArray(
            Source("Fixture words", "word-list", "1.0", WordsUrl, Sha256(Words), "MPL-1.1", "Fixture words © Example authors"),
            Source("Fixture more words", "word-list", "2.3", MoreWordsUrl, Sha256(MoreWords), "CC-BY-SA-4.0", "More words, Example"),
            Source("Fixture frequency", "frequency-list", "2018", FrequencyUrl, Sha256(Frequency), "CC-BY-SA-4.0", "Frequency, Example")),
    };

    public static JsonObject Source(string name, string adapter, string version, string url, string sha256, string license, string attribution) => new()
    {
        ["name"] = name,
        ["adapter"] = adapter,
        ["version"] = version,
        ["url"] = url,
        ["sha256"] = sha256,
        ["license"] = license,
        ["attribution"] = attribution,
        ["nonCommercial"] = false,
        ["noDerivatives"] = false,
    };

    public static JsonObject FirstSource(this JsonObject manifest) => (JsonObject)manifest["sources"]![0]!;

    public static string Text(this JsonObject manifest) => manifest.ToJsonString();
}
