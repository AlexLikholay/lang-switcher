using System.Collections.Frozen;
using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>The facts of a pack for the engine, from its manifest.</summary>
internal sealed class PackLanguageInfo(PackManifest manifest) : ILanguageInfo
{
    public string Language { get; } = manifest.Language;

    public string Script { get; } = manifest.Script;

    public IReadOnlySet<char> Alphabet { get; } = manifest.Alphabet.ToFrozenSet();

    public IReadOnlySet<char> InWordChars { get; } = manifest.InWordChars.ToFrozenSet();

    public byte MinVetoFreq { get; } = manifest.MinVetoFreq;

    public IReadOnlyDictionary<char, char> SpellingVariants { get; } = BothCases(manifest.SpellingVariants);

    public IReadOnlyDictionary<string, IReadOnlySet<string>> ShortWords { get; } = Listed(manifest.ShortWords);

    public IReadOnlyDictionary<string, IReadOnlySet<string>> SentenceStartWords { get; } = Listed(manifest.SentenceStartWords);

    public IReadOnlyDictionary<string, IReadOnlySet<string>> PreferredTwins { get; } = Listed(manifest.PreferredTwins);

    public IReadOnlyDictionary<string, IReadOnlySet<string>> DominantTwins { get; } = Listed(manifest.DominantTwins);

    /// <summary>A list of the manifest: each word to the languages from whose layouts it may be typed.</summary>
    private static FrozenDictionary<string, IReadOnlySet<string>> Listed(IReadOnlyDictionary<string, IReadOnlyList<string>> words) => words.ToFrozenDictionary(
        word => word.Key, IReadOnlySet<string> (word) => word.Value.ToFrozenSet(StringComparer.Ordinal), StringComparer.Ordinal);

    /// <summary>The manifest's lower-case pairs with their capital letters: <c>ґ → г</c> gives <c>Ґ → Г</c> too.</summary>
    private static FrozenDictionary<char, char> BothCases(IReadOnlyDictionary<char, char> variants)
    {
        Dictionary<char, char> pairs = [];
        foreach ((char variant, char letter) in variants)
        {
            pairs[variant] = letter;
            pairs[char.ToUpperInvariant(variant)] = char.ToUpperInvariant(letter);
        }

        return pairs.ToFrozenDictionary();
    }
}
