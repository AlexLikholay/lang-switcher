using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The byte layout of a <c>.lspack</c> file (ARCHITECTURE §7.1), little-endian:
/// <code>
/// header   magic "LSPK" · formatVersion u16 · packVersion (u8 length, ASCII) · language (u8 length, ASCII) · SHA-256 of the body (32 bytes)
/// body     section count u16 · entries (type u16, offset u32, length u32) in ascending type order
///          · the sections in the same order, each at an offset that is a multiple of 8 (zero padding before it)
/// </code>
/// Offsets count from the start of the file. The body is everything after the SHA-256, so the checksum covers the
/// section table too.
/// </summary>
internal static partial class PackLayout
{
    public const int EntrySize = 2 + 4 + 4;
    public const int SectionAlignment = 8;
    public const int Sha256Size = 32;

    /// <summary>The shortest header: magic, version, two empty strings and the checksum.</summary>
    public const int MinimumHeaderSize = 4 + 2 + 1 + 1 + Sha256Size;

    public static ReadOnlySpan<byte> Magic => "LSPK"u8;

    /// <summary>A SemVer 2.0 version (semver.org's regular expression, ASCII digits only).</summary>
    [GeneratedRegex(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-((?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*))*))?(?:\+([0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?$", RegexOptions.CultureInvariant)]
    public static partial Regex SemVer();

    /// <summary>A BCP-47 tag as packs use them: a primary language subtag, then subtags of letters and digits.</summary>
    [GeneratedRegex(@"^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{1,8})*$", RegexOptions.CultureInvariant)]
    public static partial Regex Bcp47();

    public static int Align(int offset) => (offset + SectionAlignment - 1) / SectionAlignment * SectionAlignment;

    public static int HeaderSize(string packVersion, string language) => MinimumHeaderSize + packVersion.Length + language.Length;

    public static int TableSize(int sectionCount) => 2 + (sectionCount * EntrySize);

    public static void WriteEntry(Span<byte> destination, PackSectionEntry entry)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(destination, (ushort)entry.Type);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[2..], (uint)entry.Offset);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[6..], (uint)entry.Length);
    }

    public static (PackSectionType Type, uint Offset, uint Length) ReadEntry(ReadOnlySpan<byte> source) => (
        (PackSectionType)BinaryPrimitives.ReadUInt16LittleEndian(source),
        BinaryPrimitives.ReadUInt32LittleEndian(source[2..]),
        BinaryPrimitives.ReadUInt32LittleEndian(source[6..]));
}
