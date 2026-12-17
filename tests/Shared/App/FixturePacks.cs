using LangSwitcher.LanguagePacks;

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// Small real packs for the composed app's tests (ticket 090): a lexicon and a character model built from a few words by
/// the builders the real packs come from, written as <c>&lt;language&gt;.lspack</c>, so that the app loads them through
/// <see cref="PackLexiconProvider"/> as it loads the real ones.
/// </summary>
internal static class FixturePacks
{
    /// <summary>The frequency class of every fixture word: well above the calibrated thresholds' needs.</summary>
    internal const byte FrequencyClass = 20;

    /// <summary>English words of the fixture.</summary>
    internal static readonly string[] English = ["hello", "world", "how", "are", "you", "good", "morning", "the", "and", "test"];

    /// <summary>Russian words of the fixture.</summary>
    internal static readonly string[] Russian = ["привет", "как", "дела", "мир", "хорошо", "доброе", "утро", "это", "тест"];

    /// <summary>Writes the en and ru packs of the fixture, with the extra words given, into a directory.</summary>
    internal static void WriteEnglishAndRussian(string directory, IEnumerable<string>? extraRussian = null)
    {
        Write(directory, "en", English);
        Write(directory, "ru", [.. Russian, .. extraRussian ?? []]);
    }

    /// <summary>Writes the pack of a language (en or ru) with the words given.</summary>
    internal static string Write(string directory, string language, IEnumerable<string> words)
    {
        string[] sorted = [.. words.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        PackManifest manifest = language switch
        {
            "en" => Manifest("en", "Latin", "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ", "'-"),
            "ru" => Manifest("ru", "Cyrillic", "абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ", "-"),
            _ => throw new ArgumentException("The fixture has en and ru only.", nameof(language)),
        };
        var sections = new Dictionary<PackSectionType, ReadOnlyMemory<byte>>
        {
            [PackSectionType.Lexicon] = LexiconBuilder.Build(sorted.Select(word => (word, FrequencyClass))),
            [PackSectionType.CharModel] = CharModelBuilder.Build(sorted.Select(word => (word, 1.0))),
        };
        _ = Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, $"{language}.lspack");
        using FileStream file = File.Create(path);
        PackWriter.Write(file, "1.0.0", manifest, sections);
        return path;
    }

    private static PackManifest Manifest(string language, string script, string alphabet, string inWordChars) => new(
        language,
        script,
        alphabet,
        inWordChars,
        MinVetoFreq: 0,
        SpellingVariants: new Dictionary<char, char>(),
        Sources: [new PackSource("Test fixture", "1", "CC0-1.0", "Lang Switcher tests")],
        Licenses: ["CC0-1.0"]);
}
