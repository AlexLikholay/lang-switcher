using System.Text;
using LangPackBuilder;

namespace EvalHarness.Tests;

/// <summary>
/// A real-typo corpus (ticket 088): its manifests (the corpus manifests' format and licence policy, real-typo adapters
/// only), its files <c>&lt;dir&gt;/&lt;language&gt;/*.tsv</c> of lines <c>typed&#9;text</c>, and its split, a corpus document's
/// of the corrected text.
/// </summary>
public sealed class RealTypoCorpusTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("eval-real-typo-corpus-").FullName;

    [Fact]
    public void Assemble_WritesEachPairAsALine_AndDropsAPairMetBefore_InThisSourceOrAnEarlierOne()
    {
        IReadOnlyList<(string Source, IReadOnlyList<string> Lines)> parts = RealTypoCorpus.Assemble(
        [
            ("First", [("abotu it", "about it"), ("Febuary", "February"), ("abotu it", "about it")]),
            ("Second", [("Febuary", "February"), ("abandonned", "abandoned")]),
        ]);

        Assert.Equal(["First", "Second"], parts.Select(part => part.Source));
        Assert.Equal(["abotu it\tabout it", "Febuary\tFebruary"], parts[0].Lines);
        Assert.Equal(["abandonned\tabandoned"], parts[1].Lines);
    }

    [Fact]
    public void Read_ReadsTheDocumentsOfASplit_ByLanguageFileAndLine_SplitByTheCorrectedText()
    {
        string[] lines = [.. Enumerable.Range(0, 40).Select(i => $"abotu {i}\tabout {i}")];
        Write(Path.Combine("en", "b.tsv"), string.Join('\n', lines[20..]) + "\n");
        Write(Path.Combine("en", "a.tsv"), string.Join('\n', lines[..20]) + "\n\n");
        Write(Path.Combine("en", "ignored.txt"), "abotu\tabout\n");
        Write(Path.Combine("uk", "a.tsv"), "привт світе\tпривіт світе\n");

        foreach (CorpusSplit split in Enum.GetValues<CorpusSplit>())
        {
            IReadOnlyList<RealTypoDocument> documents = RealTypoCorpus.Read(_directory, split);

            Assert.Equal(
                [
                    .. lines.Select(line => line.Split('\t')).Where(pair => Corpus.SplitOf(pair[1]) == split).Select(pair => new RealTypoDocument("en", pair[0], pair[1])),
                    .. Corpus.SplitOf("привіт світе") == split ? [new RealTypoDocument("uk", "привт світе", "привіт світе")] : Array.Empty<RealTypoDocument>(),
                ],
                documents);
        }
    }

    [Theory]
    [InlineData("abotu about")] // no tab
    [InlineData("abotu it\tabout")] // other token counts
    public void Read_FailsOnALineThatIsNoPairOfAlignedTexts(string line)
    {
        Write(Path.Combine("en", "a.tsv"), line + "\n");

        FormatException exception = Assert.Throws<FormatException>(() => RealTypoCorpus.Read(_directory, CorpusSplit.Calibration).Concat(RealTypoCorpus.Read(_directory, CorpusSplit.Gate)).ToList());
        Assert.Contains("a.tsv", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ua-gec")]
    [InlineData("spellcheck-benchmark")]
    [InlineData("misspellings")]
    public void AManifestOfRealTypoAdapters_PassesAndIsOneOfRealTypos(string adapter)
    {
        CorpusManifest manifest = CorpusManifest.Parse(Manifest(adapter), "uk.json");

        Assert.True(manifest.IsRealTypos);
        Assert.False(CorpusManifest.Parse(Manifest("lines"), "uk.json").IsRealTypos);
    }

    [Fact]
    public void AManifest_ThatMixesCorpusAndRealTypoAdapters_OrSamplesRealTypos_Fails()
    {
        string mixed = Manifest("ua-gec").Replace("\"sources\": [", "\"sources\": [" + Source("Other", "lines", string.Empty) + ",", StringComparison.Ordinal);
        BuildException mixing = Assert.Throws<BuildException>(() => CorpusManifest.Parse(mixed, "uk.json"));
        Assert.Contains("uk.json: it mixes corpus adapters and real-typo adapters.", mixing.Problems);

        BuildException sampling = Assert.Throws<BuildException>(() => CorpusManifest.Parse(Manifest("ua-gec", ", \"maxWords\": 10"), "uk.json"));
        Assert.Contains("uk.json: source 'Source': a real-typo source takes no 'maxWords'.", sampling.Problems);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static string Manifest(string adapter, string extra = "") =>
        $$"""{ "language": "uk", "sources": [{{Source("Source", adapter, extra)}}] }""";

    private static string Source(string name, string adapter, string extra) =>
        $$"""
        { "name": "{{name}}", "adapter": "{{adapter}}", "version": "1", "url": "https://example.org/{{name}}", "sha256": "{{new string('a', 64)}}",
          "license": "CC-BY-4.0", "attribution": "Someone.", "nonCommercial": false, "noDerivatives": false{{extra}} }
        """;

    private void Write(string name, string text)
    {
        string path = Path.Combine(_directory, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
