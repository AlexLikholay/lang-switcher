using System.IO.Compression;
using System.Text;
using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The <c>wordfreq</c> frequency adapter (ticket 056, ADR-0037): a wordfreq data file (gzip of MessagePack, format
/// <c>cB</c> version 1), whose bin <c>i</c> holds the words of frequency <c>10^(−i/100)</c>, read as counts per 10⁹
/// tokens.
/// </summary>
public sealed class WordfreqAdapterTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void TheWordsOfBinI_CountTenToTheNineMinusIOver100()
    {
        object?[] bins = new object?[251];
        for (int i = 0; i < bins.Length; i++)
        {
            bins[i] = Array.Empty<object>();
        }

        bins[0] = new object[] { "і" };
        bins[100] = new object[] { "дякую", "п'ять" };
        bins[250] = new object[] { "гонці" };
        string path = WriteData(Header(), bins);

        Assert.Equal(
            [("і", 1_000_000_000L), ("дякую", 100_000_000L), ("п'ять", 100_000_000L), ("гонці", 3_162_278L)],
            new WordfreqAdapter().ReadCounts([path]));
    }

    [Fact]
    public void TheRarestBinOfALargeList_CountsTen()
    {
        object?[] bins = new object?[800];
        for (int i = 0; i < bins.Length; i++)
        {
            bins[i] = Array.Empty<object>();
        }

        bins[799] = new object[] { "сестрі" };

        Assert.Equal([("сестрі", 10L)], new WordfreqAdapter().ReadCounts([WriteData(Header(), bins)]));
    }

    [Fact]
    public void TheAdaptersOwnWidths_AreRead()
    {
        // array 16 and 32, map 16, str 8, 16 and 32: the encodings a MessagePack writer may choose for the same values.
        byte[] body = [
            0xdd, 0, 0, 0, 3,
            0xde, 0, 2, 0xd9, 6, .. "format"u8, 0xda, 0, 2, .. "cB"u8, 0xa7, .. "version"u8, 0x01,
            0xdc, 0, 0,
            0xdc, 0, 1, 0xdb, 0, 0, 0, 10, .. "дякую"u8];

        Assert.Equal([("дякую", 977_237_221L)], new WordfreqAdapter().ReadCounts([WriteGzip(body)]));
    }

    [Theory]
    [InlineData("pB", 1)]
    [InlineData("cB", 2)]
    public void AnotherFormat_FailsTheBuildAndNamesIt(string format, int version)
    {
        string path = WriteData(new Dictionary<string, object> { ["format"] = format, ["version"] = version }, [new object[] { "і" }]);

        BuildException exception = Assert.Throws<BuildException>(() => new WordfreqAdapter().ReadCounts([path]).ToList());

        Assert.Equal($"{path}: expected wordfreq data of format cB, version 1.", Assert.Single(exception.Problems));
    }

    [Theory]
    [InlineData(new byte[] { 0x91, 0x80 })]
    [InlineData(new byte[] { 0x92, 0x82, 0xa6, 0x66, 0x6f, 0x72, 0x6d, 0x61, 0x74, 0xa2, 0x63, 0x42, 0xa7, 0x76, 0x65, 0x72, 0x73, 0x69, 0x6f, 0x6e, 0x01, 0x91, 0x05 })]
    [InlineData(new byte[] { 0x92, 0x82, 0xa6, 0x66, 0x6f, 0x72, 0x6d, 0x61, 0x74, 0xa2, 0x63, 0x42, 0xa7, 0x76, 0x65, 0x72, 0x73, 0x69, 0x6f, 0x6e, 0x01, 0x91 })]
    [InlineData(new byte[] { 0x91, 0x82, 0xa6, 0x66, 0x6f, 0x72, 0x6d, 0x61, 0x74, 0xa2, 0x63, 0x42, 0xa7, 0x76, 0x65, 0x72, 0x73, 0x69, 0x6f, 0x6e, 0x01, 0xc0 })]
    [InlineData(new byte[] { 0xa1, 0x61 })]
    public void MalformedData_FailsTheBuildAndNamesTheFile(byte[] body)
    {
        string path = WriteGzip(body);

        BuildException exception = Assert.Throws<BuildException>(() => new WordfreqAdapter().ReadCounts([path]).ToList());

        Assert.StartsWith($"{path}: ", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public void AFileThatIsNoGzip_FailsTheBuildAndNamesIt()
    {
        string path = _directory.Combine("plain.msgpack.gz");
        File.WriteAllText(path, "дякую 3\n");

        BuildException exception = Assert.Throws<BuildException>(() => new WordfreqAdapter().ReadCounts([path]).ToList());

        Assert.StartsWith($"{path}: ", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public void ASourceOfTwoFiles_FailsTheBuild()
    {
        string first = WriteData(Header(), []);
        string second = WriteData(Header(), []);

        BuildException exception = Assert.Throws<BuildException>(() => new WordfreqAdapter().ReadCounts([first, second]).ToList());

        Assert.Equal($"{first}, {second}: expected one file, got 2.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void TheAdapter_IsRegisteredAsWordfreq() =>
        Assert.IsType<WordfreqAdapter>(SourceAdapters.Default.Frequencies["wordfreq"]);

    [Fact]
    public void TheApostrophesAdapter_GivesOnlyTheWordsWithAnApostropheInside_WithTheSameCounts()
    {
        // Ticket 118 (ADR-0068): the en list's own words (don, the, well-known) keep the OpenSubtitles counts.
        string path = WriteData(Header(), [new object[] { "a", "the", "it's" }, new object[] { "don", "don’t", "well-known", "'s", "boys'" }, new object[] { "o'clock" }]);

        Assert.Equal(
            [("it's", 1_000_000_000L), ("don’t", 977_237_221L), ("o'clock", 954_992_586L)],
            new WordfreqAdapter(apostrophesOnly: true).ReadCounts([path]));
    }

    [Fact]
    public void TheApostrophesAdapter_IsRegisteredAsWordfreqApostrophes()
    {
        string path = WriteData(Header(), [new object[] { "don", "don't" }]);

        Assert.Equal([("don't", 1_000_000_000L)], SourceAdapters.Default.Frequencies["wordfreq-apostrophes"].ReadCounts([path]));
    }

    private static Dictionary<string, object> Header() => new() { ["format"] = "cB", ["version"] = 1 };

    private string WriteData(Dictionary<string, object> header, object?[] bins)
    {
        List<byte> body = [];
        Encode(body, (object?[])[header, .. bins]);
        return WriteGzip([.. body]);
    }

    private string WriteGzip(byte[] body)
    {
        string path = _directory.Combine($"{Guid.NewGuid():N}.msgpack.gz");
        using FileStream file = File.Create(path);
        using GZipStream gzip = new(file, CompressionLevel.Optimal);
        gzip.Write(body);
        return path;
    }

    /// <summary>The smallest MessagePack encodings of the values a wordfreq file holds, as Python's msgpack writes them.</summary>
    private static void Encode(List<byte> output, object? value)
    {
        switch (value)
        {
            case string text:
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                if (bytes.Length < 32)
                {
                    output.Add((byte)(0xa0 | bytes.Length));
                }
                else
                {
                    output.AddRange([0xd9, (byte)bytes.Length]);
                }

                output.AddRange(bytes);
                break;
            case int number:
                output.Add((byte)number);
                break;
            case Dictionary<string, object> map:
                output.Add((byte)(0x80 | map.Count));
                foreach ((string key, object item) in map)
                {
                    Encode(output, key);
                    Encode(output, item);
                }

                break;
            case object?[] array:
                if (array.Length < 16)
                {
                    output.Add((byte)(0x90 | array.Length));
                }
                else
                {
                    output.AddRange([0xdc, (byte)(array.Length >> 8), (byte)array.Length]);
                }

                foreach (object? item in array)
                {
                    Encode(output, item);
                }

                break;
            default:
                throw new ArgumentException("No encoding in this test.", nameof(value));
        }
    }
}
