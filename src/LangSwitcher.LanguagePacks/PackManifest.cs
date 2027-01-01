namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The manifest of a pack (section <see cref="PackSectionType.Manifest"/>, UTF-8 JSON with these fields in camelCase;
/// ARCHITECTURE §7.1). Every field is required but <c>spellingVariants</c>, <c>shortWords</c>, <c>sentenceStartWords</c>, <c>preferredTwins</c> and <c>dominantTwins</c>; fields a reader does not know are ignored.
/// </summary>
/// <param name="Language">The BCP-47 language; the same as the header's.</param>
/// <param name="Script">The script of the language, e.g. <c>Latin</c>, <c>Cyrillic</c> (CONTEXT: script); not empty.</param>
/// <param name="Alphabet">Every letter of the language, lower and upper case; not empty, no characters outside the BMP.</param>
/// <param name="InWordChars">The in-word characters (CONTEXT); may be empty, no characters outside the BMP.</param>
/// <param name="MinVetoFreq">The lowest frequency class at which an as-typed word vetoes conversion (ADR-0005).</param>
/// <param name="SpellingVariants">
/// The spelling variants (ADR-0035, ticket 058): each variant letter to the base letter it folds into, both lower-case
/// letters of the alphabet, the variant letters no base letters; capital letters follow their lower case. Optional in
/// the JSON: a pack built before ticket 058 has none.
/// </param>
/// <param name="Sources">The licence ledger: every upstream source of the pack.</param>
/// <param name="Licenses">The licences of the pack, as SPDX ids.</param>
/// <param name="ShortWords">
/// The listed short words (ADR-0049, ADR-0081): each word, 1 or 2 lower-case letters of the alphabet, to the other languages
/// from whose layouts it may be typed (at least one, none twice, never the pack's own). Optional in the JSON: a pack
/// without it lists none; <see langword="null"/> here is none.
/// </param>
/// <param name="SentenceStartWords">
/// The sentence-start words (ADR-0056, ticket 112), as <paramref name="ShortWords"/> but each word of 2 letters or more (ADR-0069); no word is in both.
/// </param>
/// <param name="PreferredTwins">
/// The preferred twins (ADR-0063, ticket 120), as <paramref name="ShortWords"/> but each word of 3 letters or more.
/// </param>
/// <param name="DominantTwins">
/// The dominant twins (ADR-0078, ticket 137), as <paramref name="PreferredTwins"/>; no word is in both.
/// </param>
public sealed record PackManifest(
    string Language,
    string Script,
    string Alphabet,
    string InWordChars,
    byte MinVetoFreq,
    IReadOnlyDictionary<char, char> SpellingVariants,
    IReadOnlyList<PackSource> Sources,
    IReadOnlyList<string> Licenses,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? ShortWords = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? SentenceStartWords = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? PreferredTwins = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? DominantTwins = null)
{
    /// <summary>The listed short words; empty where the pack lists none.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ShortWords { get; init; } = ShortWords ?? new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>The sentence-start words; empty where the pack lists none.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> SentenceStartWords { get; init; } = SentenceStartWords ?? new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>The preferred twins; empty where the pack lists none.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> PreferredTwins { get; init; } = PreferredTwins ?? new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>The dominant twins; empty where the pack lists none.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> DominantTwins { get; init; } = DominantTwins ?? new Dictionary<string, IReadOnlyList<string>>();
}
