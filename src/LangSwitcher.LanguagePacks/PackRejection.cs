namespace LangSwitcher.LanguagePacks;

/// <summary>Why a pack was rejected. Content-free: counted as a diagnostic (ADR-0011).</summary>
public enum PackRejection
{
    /// <summary>The file could not be opened or read.</summary>
    Unreadable,

    /// <summary>The file is shorter than a header or larger than 2 GB.</summary>
    UnsupportedSize,

    /// <summary>The file does not start with <c>LSPK</c>.</summary>
    BadMagic,

    /// <summary>The format's major version is not the one this reader reads.</summary>
    UnsupportedFormatVersion,

    /// <summary>The pack version is no SemVer 2.0 version, or the language no BCP-47 tag.</summary>
    BadHeader,

    /// <summary>The SHA-256 of the body differs from the one in the header.</summary>
    ChecksumMismatch,

    /// <summary>A section lies outside the file, overlaps another or is not aligned, or a type is listed twice.</summary>
    BadSectionTable,

    /// <summary>The pack has no manifest section.</summary>
    MissingManifest,

    /// <summary>The manifest is no JSON object, or a field has a value of the wrong kind or out of range.</summary>
    ManifestInvalid,

    /// <summary>The manifest, or one of its sources, lacks a required field.</summary>
    ManifestFieldMissing,

    /// <summary>The manifest's language differs from the header's, or the pack is not of the language it was loaded for.</summary>
    LanguageMismatch,

    /// <summary>The pack lacks its lexicon or its character model.</summary>
    MissingSection,

    /// <summary>The lexicon or character-model reader could not read its section.</summary>
    SectionUnreadable,
}
