using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// Reads the lexicon and character-model sections of a pack (formats: tickets 041, 042). The section is memory over the
/// mapped file, valid as long as the provider that loaded it; a reader keeps it, it does not copy it. A reader throws
/// when it cannot read a section: the pack is then rejected (<see cref="PackRejection.SectionUnreadable"/>).
/// </summary>
public interface IPackSectionReaders
{
    /// <summary>Reads a <see cref="PackSectionType.Lexicon"/> section.</summary>
    /// <param name="section">The section's bytes.</param>
    /// <returns>The lexicon over the section.</returns>
    ILexicon ReadLexicon(ReadOnlyMemory<byte> section);

    /// <summary>Reads a <see cref="PackSectionType.CharModel"/> section.</summary>
    /// <param name="section">The section's bytes.</param>
    /// <returns>The character model over the section.</returns>
    ICharModel ReadCharModel(ReadOnlyMemory<byte> section);
}
