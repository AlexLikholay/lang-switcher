using System.Text;
using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>The generic source adapters of ticket 043 (CONTEXT: source adapter) and their registry; Hunspell (044) is tested on its own.</summary>
public sealed class SourceAdapterTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void TheWordListAdapter_ReadsOneFormPerLineAndSkipsBlankLines()
    {
        string path = Write("привіт\r\n\nдякую\n  \nп’ять");

        Assert.Equal(["привіт", "дякую", "п’ять"], new WordListAdapter().ReadForms([path]));
    }

    [Fact]
    public void TheFrequencyListAdapter_ReadsAFormAndItsCountPerLine()
    {
        string path = Write("дякую 1000\nп'ять\t40\n\nщось 7\n");

        Assert.Equal([("дякую", 1000L), ("п'ять", 40L), ("щось", 7L)], new FrequencyListAdapter().ReadCounts([path]));
    }

    [Theory]
    [InlineData("дякую\n")]
    [InlineData("дякую много\n")]
    [InlineData("дякую -3\n")]
    [InlineData("дякую 1 2\n")]
    public void TheFrequencyListAdapter_FailsOnAMalformedLineAndNamesIt(string text)
    {
        string path = Write("привіт 3\n" + text);

        BuildException exception = Assert.Throws<BuildException>(() => new FrequencyListAdapter().ReadCounts([path]).ToList());

        Assert.Equal($"{path}, line 2: expected a form and a non-negative count.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void AnAdapterOfOneFile_FailsOnASourceOfTwo()
    {
        string first = Write("привіт\n");
        string second = Write("дякую 3\n");

        BuildException words = Assert.Throws<BuildException>(() => new WordListAdapter().ReadForms([first, second]).ToList());
        BuildException counts = Assert.Throws<BuildException>(() => new FrequencyListAdapter().ReadCounts([first, second]).ToList());

        Assert.Equal($"{first}, {second}: expected one file, got 2.", Assert.Single(words.Problems));
        Assert.Equal($"{first}, {second}: expected one file, got 2.", Assert.Single(counts.Problems));
    }

    [Fact]
    public void TheBuildersAdapters_AreRegisteredUnderTheirNames()
    {
        Assert.IsType<WordListAdapter>(SourceAdapters.Default.WordForms["word-list"]);
        Assert.IsType<FrequencyListAdapter>(SourceAdapters.Default.Frequencies["frequency-list"]);
        Assert.IsType<HunspellAdapter>(SourceAdapters.Default.WordForms["hunspell"]);
        Assert.IsType<OpenCorporaAdapter>(SourceAdapters.Default.WordForms["opencorpora"]);
    }

    [Fact]
    public void ASourceWithAnUnknownAdapter_IsAProblem()
    {
        var json = Fixture.Manifest();
        json.FirstSource()["adapter"] = "scowl";
        SourceManifest manifest = SourceManifest.Parse(json.Text(), "uk.json");

        Assert.Equal(["uk.json: source 'Fixture words': no adapter is named 'scowl'."], SourceAdapters.Default.Problems(manifest, "uk.json"));
    }

    private string Write(string text)
    {
        string path = _directory.Combine($"{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }
}
