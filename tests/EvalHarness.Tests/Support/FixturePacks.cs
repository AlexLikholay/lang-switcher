using LangSwitcher.LanguagePacks;

namespace EvalHarness.Tests.Support;

/// <summary>Small en, ru and uk packs of the fixture's words, in the real pack format (the command-line tests).</summary>
internal static class FixturePacks
{
    /// <summary>Writes <c>en.lspack</c>, <c>ru.lspack</c> and <c>uk.lspack</c> into a directory that exists.</summary>
    /// <param name="directory">The directory.</param>
    internal static void Write(string directory)
    {
        foreach (IGrouping<string, (string Language, string Word, byte Class)> language in Fixture.Words.GroupBy(word => word.Language))
        {
            Write(directory, language.Key, language);
        }
    }

    private static void Write(string directory, string language, IEnumerable<(string Language, string Word, byte Class)> words)
    {
        (string script, string alphabet, string inWord) = language switch
        {
            "en" => ("Latin", "abcdefghijklmnopqrstuvwxyz", "'-"),
            "ru" => ("Cyrillic", "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "-"),
            _ => ("Cyrillic", "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя", "'ʼ-"),
        };
        var manifest = new PackManifest(language, script, alphabet + alphabet.ToUpperInvariant(), inWord, 1, new Dictionary<char, char>(), [new PackSource("Fixture", "1", "Apache-2.0", "Lang Switcher tests")], ["Apache-2.0"]);
        var sections = new Dictionary<PackSectionType, ReadOnlyMemory<byte>>
        {
            [PackSectionType.Lexicon] = LexiconBuilder.Build(words.Select(word => (word.Word, word.Class)).OrderBy(word => word.Word, StringComparer.Ordinal)),
            [PackSectionType.CharModel] = CharModelBuilder.Build(words.Select(word => (word.Word, 1.0))),
        };
        using FileStream stream = File.Create(Path.Combine(directory, language + ".lspack"));
        PackWriter.Write(stream, "1.0.0", manifest, sections);
    }
}
