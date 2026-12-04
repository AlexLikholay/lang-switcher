namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The type id of a section of a <c>.lspack</c> file (ARCHITECTURE §7.1). Stored as a u16; a reader ignores the types it
/// does not know, so any value may appear.
/// </summary>
public enum PackSectionType : ushort
{
    /// <summary>The manifest: UTF-8 JSON (<see cref="PackManifest"/>). Every pack has one.</summary>
    Manifest = 0x01,

    /// <summary>The lexicon: word forms → quantized frequency class (format: ticket 041).</summary>
    Lexicon = 0x02,

    /// <summary>The character n-gram model (format: ticket 042).</summary>
    CharModel = 0x03,

    /// <summary>Reserved for the word n-gram model of phase 2 (ADR-0019); ignored in v1.</summary>
    WordModel = 0x10,
}
