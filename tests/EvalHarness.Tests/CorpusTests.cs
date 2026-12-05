namespace EvalHarness.Tests;

public sealed class CorpusTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("eval-corpus-").FullName;

    [Theory]
    [InlineData("a", CorpusSplit.Gate)] // SHA-256 ca97…
    [InlineData("b", CorpusSplit.Calibration)] // SHA-256 3e23…
    [InlineData("hello world", CorpusSplit.Gate)] // SHA-256 b94d…
    public void SplitOf_IsTheFirstByteOfTheSha256OfTheText(string text, CorpusSplit split) =>
        Assert.Equal(split, Corpus.SplitOf(text));

    [Fact]
    public void Split_IsDeterministic_TheSameLineInTheSameSplit_WhateverItsFileOrNeighbours()
    {
        string[] lines = [.. Enumerable.Range(0, 64).Select(i => $"Документ номер {i}.")];
        Write("uk/a.txt", string.Join('\n', lines));
        Write("en/z.txt", string.Join('\n', lines.Reverse()) + "\nextra line\n");

        Dictionary<string, CorpusSplit> uk = Assignment("uk");
        Dictionary<string, CorpusSplit> again = Assignment("uk");
        Dictionary<string, CorpusSplit> en = Assignment("en");

        Assert.Equal(64, uk.Count);
        Assert.Equal(uk, again);
        Assert.All(lines, line => Assert.Equal(uk[line], en[line]));
        Assert.All(lines, line => Assert.Equal(Corpus.SplitOf(line), uk[line]));
        Assert.Contains(CorpusSplit.Calibration, uk.Values);
        Assert.Contains(CorpusSplit.Gate, uk.Values);
    }

    [Fact]
    public void Tokens_AreTheRunsWithoutWhiteSpace()
    {
        Assert.Equal(["привет,", "мир", "ok"], Corpus.Tokens("  привет,  мир\tok "));
        Assert.Empty(Corpus.Tokens(" \t "));
    }

    [Fact]
    public void Read_GivesTheNonEmptyLinesOfOneSplit_ByLanguageFileAndLine()
    {
        Write("ru/z.txt", "a\nb\n");
        Write("en/b.txt", "b\r\n\r\na\n b \n");
        Write("en/a.txt", "a\n");
        Write("en/notes.md", "b\n");

        Assert.Equal(
            [new CorpusDocument("en", "b"), new CorpusDocument("en", " b "), new CorpusDocument("ru", "b")],
            Corpus.Read(_directory, CorpusSplit.Calibration));
        Assert.Equal(
            [new CorpusDocument("en", "a"), new CorpusDocument("en", "a"), new CorpusDocument("ru", "a")],
            Corpus.Read(_directory, CorpusSplit.Gate));
    }

    [Fact]
    public void Read_FailsForADirectoryThatDoesNotExist() =>
        Assert.Throws<DirectoryNotFoundException>(() => Corpus.Read(Path.Combine(_directory, "missing"), CorpusSplit.Gate));

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private Dictionary<string, CorpusSplit> Assignment(string language) =>
        new[] { CorpusSplit.Calibration, CorpusSplit.Gate }
            .SelectMany(split => Corpus.Read(_directory, split).Where(document => document.Language == language).Select(document => (document.Text, split)))
            .ToDictionary(pair => pair.Text, pair => pair.split, StringComparer.Ordinal);

    private void Write(string path, string text)
    {
        string file = Path.Combine(_directory, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
