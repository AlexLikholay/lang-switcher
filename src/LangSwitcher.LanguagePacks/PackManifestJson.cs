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

            PackManifest manifest = new(
                Language: String(root, "language"),
                Script: String(root, "script", allowEmpty: false),
                Alphabet: Characters(root, "alphabet", allowEmpty: false),
                InWordChars: Characters(root, "inWordChars", allowEmpty: true),
                MinVetoFreq: Byte(root, "minVetoFreq"),
                Sources: [.. Array(root, "sources").Select(Source)],
                Licenses: [.. Array(root, "licenses").Select(license => StringValue(license, allowEmpty: false))]);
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
