using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// An open <c>.lspack</c> file (<see cref="PackLayout"/>), memory-mapped and checked when opened: magic, format version,
/// header, the SHA-256 of the body, the section table and the manifest. Sections are handed out as memory over the
/// mapping, never copied; they are valid until the reader is disposed. Immutable once open, so safe from any thread.
/// </summary>
public sealed class PackReader : IDisposable
{
    private readonly MappedMemory _memory;
    private readonly Dictionary<PackSectionType, PackSectionEntry> _sectionsByType;

    private PackReader(
        MappedMemory memory,
        PackFormatVersion formatVersion,
        string packVersion,
        string language,
        ReadOnlyMemory<byte> bodySha256,
        IReadOnlyList<PackSectionEntry> sections)
    {
        _memory = memory;
        FormatVersion = formatVersion;
        PackVersion = packVersion;
        Language = language;
        BodySha256 = bodySha256;
        Sections = sections;
        _sectionsByType = sections.ToDictionary(section => section.Type);
        Manifest = TryGetSection(PackSectionType.Manifest, out ReadOnlyMemory<byte> manifest)
            ? PackManifestJson.Parse(manifest, language)
            : throw new PackFormatException(PackRejection.MissingManifest);
    }

    /// <summary>The format version the pack was written in; its major is <see cref="PackFormatVersion.Current"/>'s.</summary>
    public PackFormatVersion FormatVersion { get; }

    /// <summary>The version of the pack's data (SemVer 2.0).</summary>
    public string PackVersion { get; }

    /// <summary>The pack's BCP-47 language; the manifest's too.</summary>
    public string Language { get; }

    /// <summary>The SHA-256 of the body, as the header records it and the body matches.</summary>
    public ReadOnlyMemory<byte> BodySha256 { get; }

    /// <summary>The section table in file order, unknown types included.</summary>
    public IReadOnlyList<PackSectionEntry> Sections { get; }

    /// <summary>The manifest.</summary>
    public PackManifest Manifest { get; }

    /// <summary>Opens and checks a pack.</summary>
    /// <param name="path">The pack file.</param>
    /// <returns>The open pack; dispose it to unmap the file.</returns>
    /// <exception cref="PackFormatException">The pack cannot be read or breaks a rule of the format.</exception>
    public static PackReader Open(string path)
    {
        MappedMemory memory = Map(path);
        try
        {
            return Read(memory);
        }
        catch
        {
            ((IDisposable)memory).Dispose();
            throw;
        }
    }

    /// <summary>The bytes of a section.</summary>
    /// <param name="type">The section's type.</param>
    /// <param name="section">The section's bytes over the mapped file; empty when the pack has no such section.</param>
    /// <returns>Whether the pack has the section.</returns>
    public bool TryGetSection(PackSectionType type, out ReadOnlyMemory<byte> section)
    {
        if (_sectionsByType.TryGetValue(type, out PackSectionEntry entry))
        {
            section = _memory.Memory.Slice(entry.Offset, entry.Length);
            return true;
        }

        section = ReadOnlyMemory<byte>.Empty;
        return false;
    }

    /// <summary>Unmaps the file: the sections handed out are no longer valid.</summary>
    public void Dispose() => ((IDisposable)_memory).Dispose();

    private static MappedMemory Map(string path)
    {
        FileStream? stream = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length < PackLayout.MinimumHeaderSize || stream.Length > int.MaxValue)
            {
                throw new PackFormatException(PackRejection.UnsupportedSize);
            }

            MappedMemory memory = MappedMemory.Map(stream, (int)stream.Length);
            stream = null;
            return memory;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PackFormatException(PackRejection.Unreadable, exception);
        }
        finally
        {
            stream?.Dispose();
        }
    }

    private static PackReader Read(MappedMemory memory)
    {
        ReadOnlySpan<byte> file = memory.GetSpan();
        if (!file.StartsWith(PackLayout.Magic))
        {
            throw new PackFormatException(PackRejection.BadMagic);
        }

        PackFormatVersion formatVersion = PackFormatVersion.FromValue(BinaryPrimitives.ReadUInt16LittleEndian(file[4..]));
        if (formatVersion.Major != PackFormatVersion.Current.Major)
        {
            throw new PackFormatException(PackRejection.UnsupportedFormatVersion);
        }

        int position = 6;
        string packVersion = HeaderString(file, ref position);
        string language = HeaderString(file, ref position);
        if (!PackLayout.SemVer().IsMatch(packVersion) || !PackLayout.Bcp47().IsMatch(language)
            || file.Length < position + PackLayout.Sha256Size)
        {
            throw new PackFormatException(PackRejection.BadHeader);
        }

        int bodyStart = position + PackLayout.Sha256Size;
        Span<byte> actual = stackalloc byte[PackLayout.Sha256Size];
        SHA256.HashData(file[bodyStart..], actual);
        if (!actual.SequenceEqual(file[position..bodyStart]))
        {
            throw new PackFormatException(PackRejection.ChecksumMismatch);
        }

        return new PackReader(
            memory,
            formatVersion,
            packVersion,
            language,
            memory.Memory.Slice(position, PackLayout.Sha256Size),
            SectionTable(file, bodyStart));
    }

    /// <summary>A header string: u8 length, then ASCII.</summary>
    private static string HeaderString(ReadOnlySpan<byte> file, ref int position)
    {
        if (position >= file.Length || position + 1 + file[position] > file.Length)
        {
            throw new PackFormatException(PackRejection.BadHeader);
        }

        ReadOnlySpan<byte> bytes = file.Slice(position + 1, file[position]);
        position += 1 + bytes.Length;
        return Ascii.IsValid(bytes) ? Encoding.ASCII.GetString(bytes) : throw new PackFormatException(PackRejection.BadHeader);
    }

    private static PackSectionEntry[] SectionTable(ReadOnlySpan<byte> file, int bodyStart)
    {
        if (file.Length < bodyStart + 2)
        {
            throw new PackFormatException(PackRejection.BadSectionTable);
        }

        int count = BinaryPrimitives.ReadUInt16LittleEndian(file[bodyStart..]);
        long tableEnd = bodyStart + (long)PackLayout.TableSize(count);
        if (tableEnd > file.Length)
        {
            throw new PackFormatException(PackRejection.BadSectionTable);
        }

        PackSectionEntry[] entries = new PackSectionEntry[count];
        HashSet<PackSectionType> types = [];
        for (int i = 0; i < count; i++)
        {
            (PackSectionType type, uint offset, uint length) = PackLayout.ReadEntry(file[(bodyStart + PackLayout.TableSize(i))..]);
            if (offset < tableEnd || (long)offset + length > file.Length || offset % PackLayout.SectionAlignment != 0 || !types.Add(type))
            {
                throw new PackFormatException(PackRejection.BadSectionTable);
            }

            entries[i] = new PackSectionEntry(type, (int)offset, (int)length);
        }

        PackSectionEntry[] byOffset = [.. entries.OrderBy(entry => entry.Offset)];
        for (int i = 1; i < byOffset.Length; i++)
        {
            if (byOffset[i].Offset < byOffset[i - 1].Offset + byOffset[i - 1].Length)
            {
                throw new PackFormatException(PackRejection.BadSectionTable);
            }
        }

        return entries;
    }
}
