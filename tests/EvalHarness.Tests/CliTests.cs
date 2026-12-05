using System.Text.Json;
using EvalHarness.Tests.Support;
using LangSwitcher.LanguagePacks;

namespace EvalHarness.Tests;

/// <summary>The command line end to end, on small packs built from the fixture's words with the real pack format.</summary>
public sealed class CliTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("eval-cli-").FullName;

    public CliTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "packs"));
        foreach (IGrouping<string, (string Language, string Word, byte Class)> language in Fixture.Words.GroupBy(word => word.Language))
        {
            WritePack(language.Key, language);
        }

        foreach (CorpusDocument document in Fixture.Documents)
        {
            string file = Path.Combine(_directory, "corpus", document.Language, "a.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.AppendAllText(file, document.Text + "\n");
        }
    }

    [Fact]
    public void Run_WritesTheReports_IdenticallyTwice()
    {
        (int first, string firstOutput, _) = Run("out1");
        (int second, _, _) = Run("out2");

        Assert.Equal((0, 0), (first, second));
        Assert.Contains("documents of the gate split", firstOutput, StringComparison.Ordinal);
        foreach (string file in new[] { "report.json", "report.md" })
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(_directory, "out1", file)), File.ReadAllBytes(Path.Combine(_directory, "out2", file)));
        }

        using JsonDocument report = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, "out1", "report.json")));
        Assert.Equal(3, report.RootElement.GetProperty("inputs").GetProperty("packs").EnumerateObject().Count());
        Assert.Equal(
            Corpus.Read(Path.Combine(_directory, "corpus"), CorpusSplit.Gate).Count,
            report.RootElement.GetProperty("clean").EnumerateArray().Sum(clean => clean.GetProperty("documents").GetInt32()));
        Assert.Equal(4, report.RootElement.GetProperty("regression").GetProperty("cases").GetInt32());
        Assert.Equal(JsonValueKind.Null, report.RootElement.GetProperty("golden").ValueKind);
        Assert.True(File.Exists(Path.Combine(_directory, "out1", "timing.json")));
        Assert.True(File.Exists(Path.Combine(_directory, "out1", "timing.md")));
    }

    [Theory]
    [InlineData]
    [InlineData("check")]
    [InlineData("run", "--corpus")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "all", "--out", "o")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate")]
    [InlineData("run", "--corpus", "c", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate", "--out", "o")]
    [InlineData("run", "--corpus", "c", "--packs", "p", "--thresholds", "t", "--split", "gate", "--out", "o", "--colour", "red")]
    public void AUsageError_Exits2(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, Cli.Run(args, output, error));
        Assert.Contains(Cli.Usage, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ARejectedPack_Exits1()
    {
        File.WriteAllText(Path.Combine(_directory, "packs", "de.lspack"), "not a pack");

        (int code, _, string error) = Run("out");

        Assert.Equal(1, code);
        Assert.Contains("de (", error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_directory, "out")));
    }

    [Fact]
    public void AMissingCorpus_Exits1()
    {
        Directory.Delete(Path.Combine(_directory, "corpus"), recursive: true);

        Assert.Equal(1, Run("out").Code);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private (int Code, string Output, string Error) Run(string outDirectory)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = Cli.Run(
            [
                "run",
                "--corpus", Path.Combine(_directory, "corpus"),
                "--packs", Path.Combine(_directory, "packs"),
                "--thresholds", Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"),
                "--split", "gate",
                "--out", Path.Combine(_directory, outDirectory),
                "--regression", Path.Combine(AppContext.BaseDirectory, "Fixtures", "regression"),
            ],
            output,
            error);
        return (code, output.ToString(), error.ToString());
    }

    private void WritePack(string language, IEnumerable<(string Language, string Word, byte Class)> words)
    {
        (string script, string alphabet, string inWord) = language switch
        {
            "en" => ("Latin", "abcdefghijklmnopqrstuvwxyz", "'-"),
            "ru" => ("Cyrillic", "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "-"),
            _ => ("Cyrillic", "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя", "'ʼ-"),
        };
        var manifest = new PackManifest(language, script, alphabet + alphabet.ToUpperInvariant(), inWord, 1, [new PackSource("Fixture", "1", "Apache-2.0", "Lang Switcher tests")], ["Apache-2.0"]);
        var sections = new Dictionary<PackSectionType, ReadOnlyMemory<byte>>
        {
            [PackSectionType.Lexicon] = LexiconBuilder.Build(words.Select(word => (word.Word, word.Class)).OrderBy(word => word.Word, StringComparer.Ordinal)),
            [PackSectionType.CharModel] = CharModelBuilder.Build(words.Select(word => (word.Word, 1.0))),
        };
        using FileStream stream = File.Create(Path.Combine(_directory, "packs", language + ".lspack"));
        PackWriter.Write(stream, "1.0.0", manifest, sections);
    }
}
