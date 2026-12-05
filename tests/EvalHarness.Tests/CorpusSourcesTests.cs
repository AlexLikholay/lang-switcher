using System.IO.Compression;
using System.Text;
using LangPackBuilder;

namespace EvalHarness.Tests;

/// <summary>The corpus manifests, adapters and assembly (ticket 051).</summary>
public sealed class CorpusSourcesTests : IDisposable
{
    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private readonly string _directory = Directory.CreateTempSubdirectory("eval-sources-").FullName;

    [Fact]
    public void Parse_ReadsTheLanguage_AndEachSourceWithItsFilesAndWordLimit()
    {
        CorpusManifest manifest = CorpusManifest.Parse(
            Manifest(Source("Wikipedia (uk)", "wikitext", "CC-BY-SA-4.0", files: 2), Source("Tatoeba (uk)", "lines", "LicenseRef-CC-BY-2.0-FR", maxWords: 1000)),
            "uk.json");

        Assert.Equal("uk", manifest.Language);
        Assert.Equal(["Wikipedia (uk)", "Tatoeba (uk)"], manifest.Sources.Select(source => source.Entry.Name));
        Assert.Equal([2, 1], manifest.Sources.Select(source => source.Entry.Files.Count));
        Assert.Equal([null, 1000], manifest.Sources.Select(source => source.MaxWords));
        Assert.Equal("https://example.org/1", manifest.Sources[0].Entry.Files[0].Url.AbsoluteUri);
    }

    [Theory]
    [InlineData("CC-BY-NC-SA-4.0", false, false, "non-commercial (NC)")]
    [InlineData("CC-BY-SA-4.0", true, false, "non-commercial (NC)")]
    [InlineData("CC-BY-ND-4.0", false, false, "no-derivatives (ND)")]
    [InlineData("CC-BY-SA-4.0", false, true, "no-derivatives (ND)")]
    [InlineData("Wikipedia", false, false, "unknown SPDX licence id")]
    public void Parse_RefusesASourceTheLicencePolicyRefuses(string license, bool nonCommercial, bool noDerivatives, string problem)
    {
        BuildException exception = Assert.Throws<BuildException>(() => CorpusManifest.Parse(
            Manifest(Source("UD Ukrainian-IU", "conllu", license, nonCommercial: nonCommercial, noDerivatives: noDerivatives)),
            "uk.json"));

        Assert.Contains(exception.Problems, line => line.StartsWith("uk.json: source 'UD Ukrainian-IU': ", StringComparison.Ordinal) && line.Contains(problem, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("{\"language\":\"uk\",\"sources\":[]}", "lists no sources")]
    [InlineData("{\"sources\":[]}", "'language' is missing")]
    [InlineData("{\"language\":\"uk\",\"sources\":[],\"colour\":1}", "not a valid corpus manifest")]
    public void Parse_RefusesAMalformedManifest(string json, string problem)
    {
        BuildException exception = Assert.Throws<BuildException>(() => CorpusManifest.Parse(json, "uk.json"));

        Assert.Contains(exception.Problems, line => line.Contains(problem, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Tatoeba (uk)", "pdf", 0, "https://example.org/1", "unknown adapter 'pdf'")]
    [InlineData("Tatoeba (uk)", "lines", 0, "https://example.org/1", "'maxWords' must be at least 1")]
    [InlineData("Tatoeba (uk)", "lines", null, "http://example.org/1", "URL is not an absolute HTTPS URL")]
    [InlineData("", "lines", null, "https://example.org/1", "it has no name")]
    public void Parse_RefusesASourceWithAProblem(string name, string adapter, int? maxWords, string url, string problem)
    {
        string source = Source(name, adapter, "LicenseRef-CC-BY-2.0-FR", maxWords: maxWords).Replace("https://example.org/1", url, StringComparison.Ordinal);

        BuildException exception = Assert.Throws<BuildException>(() => CorpusManifest.Parse(Manifest(source), "uk.json"));

        Assert.Contains(exception.Problems, line => line.Contains(problem, StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_RefusesTwoSourcesOfOneName()
    {
        string source = Source("Tatoeba (uk)", "lines", "LicenseRef-CC-BY-2.0-FR");

        BuildException exception = Assert.Throws<BuildException>(() => CorpusManifest.Parse(Manifest(source, source), "uk.json"));

        Assert.Contains("uk.json: two sources are named 'Tatoeba (uk)'.", exception.Problems);
    }

    [Fact]
    public void Conllu_JoinsTheSentencesOfAParagraph_IntoOneDocument()
    {
        const string conllu = """
            # newdoc id = d1
            # newpar id = p1
            # sent_id = 1
            # text = First sentence.
            1	First	first	ADJ	_	_	0	root	_	_

            # sent_id = 2
            # text = Second one.
            1	Second	second	ADJ	_	_	0	root	_	_

            # newpar id = p2
            # text = Another paragraph.
            1	Another	another	DET	_	_	0	root	_	_

            # newdoc id = d2
            # text = A new document.
            1	A	a	DET	_	_	0	root	_	_

            """;

        Assert.Equal(["First sentence. Second one.", "Another paragraph.", "A new document."], CorpusAdapters.Conllu(new StringReader(conllu)));
    }

    [Fact]
    public void Conllu_MakesEachSentenceADocument_WhenTheFileMarksNoParagraphs() =>
        Assert.Equal(
            ["One.", "Two."],
            CorpusAdapters.Conllu(new StringReader("# sent_id = 1\n# text = One.\n1\tOne\n\n# sent_id = 2\n# text = Two.\n1\tTwo\n\n")));

    [Fact]
    public void Read_GivesTheLinesOfAPlainOrGzippedFile_AndTheParagraphsOfWikitext()
    {
        string plain = Write("a.txt", "Line one.\r\n\r\nLine two.\n");
        string gzipped = Path.Combine(_directory, "b.txt.gz");
        using (FileStream file = File.Create(gzipped))
        using (var zip = new GZipStream(file, CompressionLevel.Optimal))
        {
            zip.Write(Encoding.UTF8.GetBytes("Line three.\n"));
        }

        string wiki = Write("index.php", "'''Kyiv''' is the capital and the largest city of [[Ukraine]].");

        Assert.Equal(["Line one.", "Line two.", "Line three."], CorpusAdapters.Read("lines", [plain, gzipped]));
        Assert.Equal(["Kyiv is the capital and the largest city of Ukraine."], CorpusAdapters.Read("wikitext", [wiki]));
    }

    [Fact]
    public void Assemble_Normalises_DropsEmptyAndRepeatedDocuments_AcrossSources_EarlierSourcesFirst()
    {
        IReadOnlyList<CorpusPart> parts = CorpusBuilder.Assemble(
        [
            ("Wikipedia (ru)", ["«Ёлка» — дерево.", "  ", "Ёлка стоит.", "\"Ёлка\" - дерево."], null),
            ("Tatoeba (ru)", ["Ёлка стоит.", "Я дома."], null),
        ]);

        Assert.Equal(
            [new CorpusPart("Wikipedia (ru)", ["\"Ёлка\" - дерево.", "Ёлка стоит."]), new CorpusPart("Tatoeba (ru)", ["Я дома."])],
            parts,
            new PartComparer());
    }

    [Fact]
    public void Assemble_SamplesASourceToItsWordLimit_ByAHashOfTheText_InTheSourcesOrder()
    {
        string[] documents = [.. Enumerable.Range(0, 200).Select(i => $"Sentence number {i} here.")];

        IReadOnlyList<string> sample = CorpusBuilder.Assemble([("Tatoeba (en)", documents, 100)])[0].Documents;
        IReadOnlyList<string> again = CorpusBuilder.Assemble([("Tatoeba (en)", documents.Reverse(), 100)])[0].Documents;

        // Four words each: documents are taken while fewer than 100 words are, so 25 of them.
        Assert.Equal(25, sample.Count);
        Assert.Equal(sample.Order(StringComparer.Ordinal), again.Order(StringComparer.Ordinal));
        Assert.Equal(sample, documents.Where(sample.Contains));
        Assert.NotEqual(documents.Take(25), sample);
        Assert.Contains(sample, document => Corpus.SplitOf(document) == CorpusSplit.Calibration);
        Assert.Contains(sample, document => Corpus.SplitOf(document) == CorpusSplit.Gate);
    }

    [Theory]
    [InlineData("Wikipedia (uk)", "wikipedia-uk.txt")]
    [InlineData("UD Russian-GSD", "ud-russian-gsd.txt")]
    [InlineData("Tatoeba (en), OPUS v2023-04-12", "tatoeba-en-opus-v2023-04-12.txt")]
    public void FileName_IsTheSourceNameInLowerCase_WithDashes(string source, string file) =>
        Assert.Equal(file, CorpusBuilder.FileName(source));

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static string Manifest(params string[] sources) => $"{{\"language\":\"uk\",\"sources\":[{string.Join(',', sources)}]}}";

    private static string Source(
        string name,
        string adapter,
        string license,
        int files = 1,
        int? maxWords = null,
        bool nonCommercial = false,
        bool noDerivatives = false)
    {
        string location = files == 1
            ? $"\"url\":\"https://example.org/1\",\"sha256\":\"{Sha}\""
            : $"\"files\":[{string.Join(',', Enumerable.Range(1, files).Select(i => $"{{\"url\":\"https://example.org/{i}\",\"sha256\":\"{Sha}\"}}"))}]";
        string limit = maxWords is null ? string.Empty : $",\"maxWords\":{maxWords}";
        return $"{{\"name\":\"{name}\",\"adapter\":\"{adapter}\",\"version\":\"1\",{location},\"license\":\"{license}\",\"attribution\":\"By someone.\","
            + $"\"nonCommercial\":{(nonCommercial ? "true" : "false")},\"noDerivatives\":{(noDerivatives ? "true" : "false")}{limit}}}";
    }

    private string Write(string name, string text)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllText(path, text);
        return path;
    }

    private sealed class PartComparer : IEqualityComparer<CorpusPart>
    {
        public bool Equals(CorpusPart? x, CorpusPart? y) => x?.Source == y?.Source && x!.Documents.SequenceEqual(y!.Documents);

        public int GetHashCode(CorpusPart obj) => obj.Source.GetHashCode(StringComparison.Ordinal);
    }
}
