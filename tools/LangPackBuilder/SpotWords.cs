using System.Text.Json;
using System.Text.Json.Nodes;

namespace LangPackBuilder;

/// <summary>
/// The spot words of the real packs (CONTEXT: spot list; ticket 046, <c>data/packs/spot-words.json</c>): a JSON object
/// with one array of words per language, every one of which the report must find in that language's pack.
/// </summary>
public static class SpotWords
{
    /// <summary>Reads a spot-word file.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="origin">The file, named in problems.</param>
    /// <returns>The words of each language, in the file's order.</returns>
    /// <exception cref="BuildException">The file is not an object of non-empty arrays of non-empty strings.</exception>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Parse(string json, string origin)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new BuildException($"{origin}: not JSON ({exception.Message}).", exception);
        }

        if (root is not JsonObject languages)
        {
            throw new BuildException($"{origin}: expected an object with an array of spot words per language.");
        }

        Dictionary<string, IReadOnlyList<string>> words = new(StringComparer.Ordinal);
        foreach ((string language, JsonNode? value) in languages)
        {
            if (value is not JsonArray array || array.Count == 0
                || array.Any(word => word is not JsonValue item || !item.TryGetValue(out string? text) || string.IsNullOrWhiteSpace(text)))
            {
                throw new BuildException($"{origin}: '{language}' must be a non-empty array of non-empty words.");
            }

            words[language] = [.. array.Select(word => word!.GetValue<string>())];
        }

        return words;
    }
}
