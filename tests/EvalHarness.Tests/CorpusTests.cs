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

    private void Write(string path, string text)
    {
        string file = Path.Combine(_directory, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
