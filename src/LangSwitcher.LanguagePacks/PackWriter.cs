using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// Writes <c>.lspack</c> files (<see cref="PackLayout"/>) for the builder. Deterministic: the same input gives the same
/// bytes, whatever the order of the sections given.
/// </summary>
public static class PackWriter
{
    /// <summary>Writes a pack in the current format version.</summary>
    /// <param name="output">Where the pack is written, from its current position.</param>
    /// <param name="packVersion">The version of the pack's data, a SemVer 2.0 version.</param>
    /// <param name="manifest">The manifest; its language is the pack's.</param>
    /// <param name="sections">The other sections by type, as opaque bytes; not the manifest.</param>
    /// <exception cref="ArgumentException">An argument breaks a rule a reader would reject the pack for.</exception>
    public static void Write(
        Stream output,
        string packVersion,
        PackManifest manifest,
        IReadOnlyDictionary<PackSectionType, ReadOnlyMemory<byte>> sections)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(sections);
        if (sections.ContainsKey(PackSectionType.Manifest))
        {
            throw new ArgumentException("The manifest section is written from the manifest.", nameof(sections));
        }

        byte[] manifestJson = PackManifestJson.Serialize(manifest);
        try
        {
            _ = PackManifestJson.Parse(manifestJson, manifest.Language);
        }
        catch (PackFormatException exception)
        {
            throw new ArgumentException($"The manifest would be rejected: {exception.Reason}.", nameof(manifest), exception);
        }

        Dictionary<PackSectionType, ReadOnlyMemory<byte>> all = new(sections) { [PackSectionType.Manifest] = manifestJson };
        WriteRaw(output, packVersion, manifest.Language, all);
    }

    /// <summary>Writes a pack with every section as given, the manifest included, unchecked: for tests of the reader.</summary>
    internal static void WriteRaw(
        Stream output,
        string packVersion,
        string language,
        IReadOnlyDictionary<PackSectionType, ReadOnlyMemory<byte>> sections)
    {
        if (!PackLayout.SemVer().IsMatch(packVersion) || packVersion.Length > byte.MaxValue)
        {
            throw new ArgumentException("The pack version must be a SemVer 2.0 version.", nameof(packVersion));
        }

        if (!PackLayout.Bcp47().IsMatch(language) || language.Length > byte.MaxValue)
        {
            throw new ArgumentException("The language must be a BCP-47 tag.", nameof(language));
        }

        KeyValuePair<PackSectionType, ReadOnlyMemory<byte>>[] ordered = [.. sections.OrderBy(section => section.Key)];
        int headerSize = PackLayout.HeaderSize(packVersion, language);
        int offset = headerSize + PackLayout.TableSize(ordered.Length);
        PackSectionEntry[] entries = new PackSectionEntry[ordered.Length];
        for (int i = 0; i < ordered.Length; i++)
        {
            offset = PackLayout.Align(offset);
            entries[i] = new PackSectionEntry(ordered[i].Key, offset, ordered[i].Value.Length);
            offset = checked(offset + ordered[i].Value.Length);
        }

        byte[] file = new byte[offset];
        Span<byte> header = file.AsSpan(0, headerSize);
        PackLayout.Magic.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], PackFormatVersion.Current.Value);
        int position = 6;
        foreach (string text in (ReadOnlySpan<string>)[packVersion, language])
        {
            header[position++] = (byte)text.Length;
            position += Encoding.ASCII.GetBytes(text, header[position..]);
        }

        Span<byte> body = file.AsSpan(headerSize);
        BinaryPrimitives.WriteUInt16LittleEndian(body, (ushort)entries.Length);
        for (int i = 0; i < entries.Length; i++)
        {
            PackLayout.WriteEntry(body[(PackLayout.TableSize(i))..], entries[i]);
            ordered[i].Value.Span.CopyTo(file.AsSpan(entries[i].Offset));
        }

        SHA256.HashData(body, header[position..]);
        output.Write(file);
    }
}
