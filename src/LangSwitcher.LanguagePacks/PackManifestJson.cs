using System.Text.Encodings.Web;
using System.Text.Json;

namespace LangSwitcher.LanguagePacks;

/// <summary>The JSON of the manifest section: written in a fixed field order, read with every rule of <see cref="PackManifest"/>.</summary>
internal static class PackManifestJson
{
    private static readonly JsonWriterOptions _writerOptions = new()
    {
        Indented = true,
        // Letters stay readable in the file; the JSON is never embedded in HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static byte[] Serialize(PackManifest manifest)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, _writerOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("language", manifest.Language);
            writer.WriteString("script", manifest.Script);
            writer.WriteString("alphabet", manifest.Alphabet);
            writer.WriteString("inWordChars", manifest.InWordChars);
            writer.WriteNumber("minVetoFreq", manifest.MinVetoFreq);
            writer.WriteStartObject("spellingVariants");
            foreach ((char variant, char letter) in manifest.SpellingVariants.OrderBy(pair => pair.Key))
            {
                writer.WriteString(variant.ToString(), letter.ToString());
            }

            writer.WriteEndObject();
            WriteList(writer, "shortWords", manifest.ShortWords);
            WriteList(writer, "sentenceStartWords", manifest.SentenceStartWords);
            WriteList(writer, "preferredTwins", manifest.PreferredTwins);
            WriteList(writer, "dominantTwins", manifest.DominantTwins);
            writer.WriteStartArray("sources");
            foreach (PackSource source in manifest.Sources)
            {
                writer.WriteStartObject();
                writer.WriteString("name", source.Name);
                writer.WriteString("version", source.Version);
                writer.WriteString("license", source.License);
                writer.WriteString("attribution", source.Attribution);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("licenses");
            foreach (string license in manifest.Licenses)
            {
                writer.WriteStringValue(license);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteList(Utf8JsonWriter writer, string name, IReadOnlyDictionary<string, IReadOnlyList<string>> list)
    {
        writer.WriteStartObject(name);
        foreach ((string word, IReadOnlyList<string> languages) in list.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.WriteStartArray(word);
            foreach (string language in languages)
            {
                writer.WriteStringValue(language);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    /// <summary>Reads a manifest section of a pack whose header names <paramref name="language"/>.</summary>
    /// <exception cref="PackFormatException">The manifest breaks a rule.</exception>
    public static PackManifest Parse(ReadOnlyMemory<byte> json, string language)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new PackFormatException(PackRejection.ManifestInvalid, exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new PackFormatException(PackRejection.ManifestInvalid);
            }

            string alphabet = Characters(root, "alphabet", allowEmpty: false);
            PackManifest manifest = new(
                Language: String(root, "language"),
                Script: String(root, "script", allowEmpty: false),
                Alphabet: alphabet,
                InWordChars: Characters(root, "inWordChars", allowEmpty: true),
                MinVetoFreq: Byte(root, "minVetoFreq"),
                SpellingVariants: SpellingVariants(root, alphabet),
                Sources: [.. Array(root, "sources").Select(Source)],
                Licenses: [.. Array(root, "licenses").Select(license => StringValue(license, allowEmpty: false))],
                ShortWords: WordList(root, "shortWords", alphabet, language, length => length is 1 or 2),
                SentenceStartWords: WordList(root, "sentenceStartWords", alphabet, language, length => length >= 2),
                PreferredTwins: WordList(root, "preferredTwins", alphabet, language, length => length >= 3),
                DominantTwins: WordList(root, "dominantTwins", alphabet, language, length => length >= 3));
            if (manifest.SentenceStartWords.Keys.Any(manifest.ShortWords.ContainsKey) || manifest.DominantTwins.Keys.Any(manifest.PreferredTwins.ContainsKey))
            {
                throw new PackFormatException(PackRejection.ManifestInvalid);
            }

            return manifest.Language == language ? manifest : throw new PackFormatException(PackRejection.LanguageMismatch);
        }
    }

    private static PackSource Source(JsonElement source) => source.ValueKind == JsonValueKind.Object
        ? new PackSource(
            String(source, "name", allowEmpty: false),
            String(source, "version", allowEmpty: false),
            String(source, "license", allowEmpty: false),
            String(source, "attribution", allowEmpty: false))
        : throw new PackFormatException(PackRejection.ManifestInvalid);

    private static JsonElement Field(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) ? value : throw new PackFormatException(PackRejection.ManifestFieldMissing);

    private static string String(JsonElement element, string name, bool allowEmpty = true) => StringValue(Field(element, name), allowEmpty);

    private static string StringValue(JsonElement value, bool allowEmpty) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is { } text && (allowEmpty || text.Length > 0)
            ? text
            : throw new PackFormatException(PackRejection.ManifestInvalid);

    /// <summary>A string read as a set of characters: <see cref="Core.ILanguageInfo"/> holds <see cref="char"/>s, so no surrogates.</summary>
    private static string Characters(JsonElement element, string name, bool allowEmpty)
    {
        string text = String(element, name, allowEmpty);
        return text.Any(char.IsSurrogate) ? throw new PackFormatException(PackRejection.ManifestInvalid) : text;
    }

    /// <summary>
    /// The <c>spellingVariants</c> object, none where a pack built before ticket 058 lacks it: each name and value one
    /// lower-case letter of the alphabet, a variant once, never its own base and never a base letter.
    /// </summary>
    private static Dictionary<char, char> SpellingVariants(JsonElement root, string alphabet)
    {
        Dictionary<char, char> variants = [];
        if (!root.TryGetProperty("spellingVariants", out JsonElement value))
        {
            return variants;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new PackFormatException(PackRejection.ManifestInvalid);
        }

        foreach (JsonProperty pair in value.EnumerateObject())
        {
            char variant = LowerCaseLetter(pair.Name, alphabet);
            char letter = LowerCaseLetter(StringValue(pair.Value, allowEmpty: false), alphabet);
            if (variant == letter || !variants.TryAdd(variant, letter))
            {
                throw new PackFormatException(PackRejection.ManifestInvalid);
            }
        }

        return variants.Values.Any(variants.ContainsKey) ? throw new PackFormatException(PackRejection.ManifestInvalid) : variants;
    }

    /// <summary>
    /// The <c>shortWords</c> (ADR-0049), <c>sentenceStartWords</c> (ADR-0056), <c>preferredTwins</c> (ADR-0063) or <c>dominantTwins</c> (ADR-0078) object, none where a pack lacks it: each name lower-case letters of the alphabet, as many as the list takes,
    /// once; each value an array of at least one language, not empty, none twice, never the pack's own.
    /// </summary>
    private static Dictionary<string, IReadOnlyList<string>> WordList(JsonElement root, string name, string alphabet, string language, Func<int, bool> takesLength)
    {
        Dictionary<string, IReadOnlyList<string>> words = new(StringComparer.Ordinal);
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return words;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new PackFormatException(PackRejection.ManifestInvalid);
        }

        foreach (JsonProperty word in value.EnumerateObject())
        {
            bool isWord = takesLength(word.Name.Length) && word.Name.All(letter => LowerCaseLetter(letter.ToString(), alphabet) == letter);
            if (!isWord || word.Value.ValueKind != JsonValueKind.Array)
            {
                throw new PackFormatException(PackRejection.ManifestInvalid);
            }

            List<string> languages = [.. word.Value.EnumerateArray().Select(source => StringValue(source, allowEmpty: false))];
            if (languages.Count == 0 || languages.Contains(language, StringComparer.Ordinal) || languages.Distinct(StringComparer.Ordinal).Count() != languages.Count
                || !words.TryAdd(word.Name, languages))
            {
                throw new PackFormatException(PackRejection.ManifestInvalid);
            }
        }

        return words;
    }

    private static char LowerCaseLetter(string text, string alphabet) =>
        text.Length == 1 && alphabet.Contains(text[0], StringComparison.Ordinal) && char.ToLowerInvariant(text[0]) == text[0] && char.IsLetter(text[0])
            ? text[0]
            : throw new PackFormatException(PackRejection.ManifestInvalid);

    private static byte Byte(JsonElement element, string name)
    {
        JsonElement value = Field(element, name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetByte(out byte number)
            ? number
            : throw new PackFormatException(PackRejection.ManifestInvalid);
    }

    private static JsonElement.ArrayEnumerator Array(JsonElement element, string name)
    {
        JsonElement value = Field(element, name);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : throw new PackFormatException(PackRejection.ManifestInvalid);
    }
}
