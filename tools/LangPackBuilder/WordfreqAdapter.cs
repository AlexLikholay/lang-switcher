using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using LangSwitcher.Core;

namespace LangPackBuilder;

/// <summary>
/// The <c>wordfreq</c> frequency adapter (ticket 056, ADR-0037): one data file of the wordfreq word lists
/// (<c>large_&lt;language&gt;.msgpack.gz</c>), gzip of a MessagePack array whose first item is the header
/// <c>{"format": "cB", "version": 1}</c> and whose item <c>1 + i</c> is the array of the words in bin <c>i</c>, of frequency
/// <c>10^(−i/100)</c> (i centibels below 1). wordfreq gives frequencies, not counts: a word's count is its frequency per
/// 10⁹ tokens, rounded (<c>10^Zipf</c>), so the rarest bin of a large list (Zipf 1) counts 10 and a lexicon form without
/// a count keeps a character-model weight of 1 below every listed word. Only the MessagePack types such a file holds are
/// read (arrays, maps, strings, small non-negative integers); any other fails the build. As <c>wordfreq-apostrophes</c>
/// (ticket 118, ADR-0068) it gives only the words with an apostrophe inside, beside a list that splits them there.
/// </summary>
/// <param name="apostrophesOnly">Whether only the words with an apostrophe inside are given; every word by default.</param>
public sealed class WordfreqAdapter(bool apostrophesOnly = false) : IFrequencyAdapter
{
    /// <summary>The corpus size the counts are relative to: 10⁹ tokens, as Zipf values are.</summary>
    private const double Tokens = 1e9;

    public IEnumerable<(string Form, long Count)> ReadCounts(IReadOnlyList<string> paths)
    {
        string path = SourceFiles.Single(paths);
        byte[] data;
        try
        {
            using FileStream file = File.OpenRead(path);
            using GZipStream gzip = new(file, CompressionMode.Decompress);
            using MemoryStream body = new();
            gzip.CopyTo(body);
            data = body.ToArray();
        }
        catch (InvalidDataException exception)
        {
            throw new BuildException($"{path}: expected a gzip file.", exception);
        }

        List<(string Form, long Count)> counts = Read(path, data);
        return apostrophesOnly ? counts.Where(entry => HasApostropheInside(entry.Form)) : counts;
    }

    private static bool HasApostropheInside(string form) =>
        form.Length > 2 && LexiconForms.Canonicalize(form)[1..^1].Contains('\'', StringComparison.Ordinal);

    private static List<(string Form, long Count)> Read(string path, byte[] data)
    {
        Reader reader = new(path, data);
        int items = reader.ArrayLength();
        if (items < 1 || !IsHeader(reader))
        {
            throw new BuildException($"{path}: expected wordfreq data of format cB, version 1.");
        }

        List<(string Form, long Count)> counts = [];
        for (int bin = 0; bin < items - 1; bin++)
        {
            long count = (long)Math.Round(Tokens * Math.Pow(10, -bin / 100.0), MidpointRounding.AwayFromZero);
            int words = reader.ArrayLength();
            for (int word = 0; word < words; word++)
            {
                counts.Add((reader.String(), count));
            }
        }

        reader.End();
        return counts;
    }

    private static bool IsHeader(Reader reader)
    {
        string? format = null;
        int? version = null;
        int members = reader.MapLength();
        for (int member = 0; member < members; member++)
        {
            switch (reader.String())
            {
                case "format":
                    format = reader.String();
                    break;
                case "version":
                    version = reader.SmallInteger();
                    break;
                default:
                    return false;
            }
        }

        return format == "cB" && version == 1;
    }

    /// <summary>A forward reader of the MessagePack values a wordfreq file holds.</summary>
    private sealed class Reader(string path, byte[] data)
    {
        private int _position;

        public int ArrayLength() => Next() switch
        {
            >= 0x90 and <= 0x9f and var marker => marker & 0x0f,
            0xdc => (int)Unsigned(2),
            0xdd => (int)Unsigned(4),
            var marker => throw Unexpected(marker, "an array"),
        };

        public int MapLength() => Next() switch
        {
            >= 0x80 and <= 0x8f and var marker => marker & 0x0f,
            0xde => (int)Unsigned(2),
            var marker => throw Unexpected(marker, "a map"),
        };

        public string String()
        {
            int length = Next() switch
            {
                >= 0xa0 and <= 0xbf and var marker => marker & 0x1f,
                0xd9 => (int)Unsigned(1),
                0xda => (int)Unsigned(2),
                0xdb => (int)Unsigned(4),
                var marker => throw Unexpected(marker, "a string"),
            };
            ReadOnlySpan<byte> bytes = Take(length);
            try
            {
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
            }
            catch (DecoderFallbackException exception)
            {
                throw new BuildException($"{path}: a string at byte {_position - length} is not UTF-8.", exception);
            }
        }

        public int SmallInteger() => Next() switch
        {
            <= 0x7f and var marker => marker,
            var marker => throw Unexpected(marker, "a small non-negative integer"),
        };

        public void End()
        {
            if (_position != data.Length)
            {
                throw new BuildException($"{path}: unexpected data after the word lists at byte {_position}.");
            }
        }

        private int Next() => Take(1)[0];

        private uint Unsigned(int size)
        {
            ReadOnlySpan<byte> bytes = Take(size);
            return size switch
            {
                1 => bytes[0],
                2 => BinaryPrimitives.ReadUInt16BigEndian(bytes),
                _ => BinaryPrimitives.ReadUInt32BigEndian(bytes),
            } is var value && value <= int.MaxValue
                ? value
                : throw new BuildException($"{path}: a length at byte {_position - size} is too large.");
        }

        private ReadOnlySpan<byte> Take(int length)
        {
            if (length > data.Length - _position)
            {
                throw new BuildException($"{path}: the data ends at byte {data.Length}, inside a value.");
            }

            ReadOnlySpan<byte> bytes = data.AsSpan(_position, length);
            _position += length;
            return bytes;
        }

        private BuildException Unexpected(int marker, string expected) =>
            new($"{path}: expected {expected} at byte {_position - 1}, found MessagePack type 0x{marker:x2}.");
    }
}
