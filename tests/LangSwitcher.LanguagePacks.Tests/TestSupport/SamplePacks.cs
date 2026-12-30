using System.Text;
using System.Text.Json.Nodes;

namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>Synthetic packs: a valid manifest, opaque section payloads and raw manifests with a field removed.</summary>
internal static class SamplePacks
{
    public const string PackVersion = "1.2.3-beta.1+build.7";

    public static PackManifest Manifest(string language = "uk") => new(
        Language: language,
        Script: "Cyrillic",
        Alphabet: "абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ",
        InWordChars: "'ʼ-",
        MinVetoFreq: 3,
        SpellingVariants: new Dictionary<char, char> { ['ґ'] = 'г' },
        Sources: [new PackSource("Hunspell uk_UA", "6.5.3", "MPL-1.1", "dict_uk authors"), new PackSource("Frequencies", "2018", "CC-BY-SA-4.0", "OpenSubtitles")],
        Licenses: ["MPL-1.1", "CC-BY-SA-4.0"],
        ShortWords: new Dictionary<string, IReadOnlyList<string>> { ["чи"] = ["en"], ["ні"] = ["en", "pl"] },
        SentenceStartWords: new Dictionary<string, IReadOnlyList<string>> { ["ми"] = ["en"] },
        PreferredTwins: new Dictionary<string, IReadOnlyList<string>> { ["добрий"] = ["en", "pl"] },
        DominantTwins: new Dictionary<string, IReadOnlyList<string>> { ["мені"] = ["pl"] });

    public static Dictionary<PackSectionType, ReadOnlyMemory<byte>> Sections() => new()
    {
        [PackSectionType.Lexicon] = Payload(seed: 2, length: 1000),
        [PackSectionType.CharModel] = Payload(seed: 3, length: 333),
    };

    public static byte[] Payload(int seed, int length)
    {
        byte[] bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    public static byte[] Write(PackManifest manifest, IReadOnlyDictionary<PackSectionType, ReadOnlyMemory<byte>> sections, string packVersion = PackVersion)
    {
        using MemoryStream stream = new();
        PackWriter.Write(stream, packVersion, manifest, sections);
        return stream.ToArray();
    }

    public static byte[] Write() => Write(Manifest(), Sections());

    /// <summary>
    /// The manifest of <see cref="Manifest"/> as a JSON object, for tests that remove or change a field; it has no
    /// <c>spellingVariants</c>, as a pack built before ticket 058.
    /// </summary>
    public static JsonObject ManifestJson() => new()
    {
        ["language"] = "uk",
        ["script"] = "Cyrillic",
        ["alphabet"] = "абвАБВ",
        ["inWordChars"] = "'-",
        ["minVetoFreq"] = 3,
        ["sources"] = new JsonArray(new JsonObject
        {
            ["name"] = "Hunspell uk_UA",
            ["version"] = "6.5.3",
            ["license"] = "MPL-1.1",
            ["attribution"] = "dict_uk authors",
        }),
        ["licenses"] = new JsonArray("MPL-1.1"),
    };

    /// <summary>A pack whose manifest section holds the given JSON as it is, with the sample lexicon and character model.</summary>
    public static byte[] WriteRaw(JsonObject manifest, string language = "uk") => WriteRaw(manifest.ToJsonString(), language);

    /// <summary>A pack whose manifest section holds the given text as it is (JSON a <see cref="JsonObject"/> cannot hold, such as a repeated name).</summary>
    public static byte[] WriteRaw(string manifest, string language = "uk")
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = Sections();
        sections[PackSectionType.Manifest] = Encoding.UTF8.GetBytes(manifest);
        using MemoryStream stream = new();
        PackWriter.WriteRaw(stream, PackVersion, language, sections);
        return stream.ToArray();
    }
}
