using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>
/// Stands in for the lexicon (041) and character-model (042) readers: it keeps the section it was given, so a test can
/// see which bytes reached it, and throws for a payload that starts with <see cref="Unreadable"/>.
/// </summary>
internal sealed class FakeSectionReaders : IPackSectionReaders
{
    public const byte Unreadable = 0xFF;

    public ILexicon ReadLexicon(ReadOnlyMemory<byte> section) => new SectionLexicon(Check(section));

    public ICharModel ReadCharModel(ReadOnlyMemory<byte> section) => new SectionCharModel(Check(section));

    private static ReadOnlyMemory<byte> Check(ReadOnlyMemory<byte> section) =>
        !section.IsEmpty && section.Span[0] == Unreadable ? throw new InvalidDataException("unreadable section") : section;

    internal sealed class SectionLexicon(ReadOnlyMemory<byte> section) : ILexicon
    {
        public ReadOnlyMemory<byte> Section { get; } = section;

        public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass)
        {
            frequencyClass = 0;
            return false;
        }
    }

    internal sealed class SectionCharModel(ReadOnlyMemory<byte> section) : ICharModel
    {
        public ReadOnlyMemory<byte> Section { get; } = section;

        public double LogProb(ReadOnlySpan<char> word) => -1.0;
    }
}
