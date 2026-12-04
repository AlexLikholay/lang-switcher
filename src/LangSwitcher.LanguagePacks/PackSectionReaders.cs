using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The section readers of the packs the app loads (tickets 041, 042): the lexicon (<see cref="LexiconSection"/>) and the
/// character model (<see cref="CharModelSection"/>), each over the section's memory, without copying it.
/// </summary>
public sealed class PackSectionReaders : IPackSectionReaders
{
    /// <inheritdoc/>
    public ILexicon ReadLexicon(ReadOnlyMemory<byte> section) => LexiconSection.Read(section);

    /// <inheritdoc/>
    public ICharModel ReadCharModel(ReadOnlyMemory<byte> section) => CharModelSection.Read(section);
}
