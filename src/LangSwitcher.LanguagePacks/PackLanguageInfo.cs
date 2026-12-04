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
}
