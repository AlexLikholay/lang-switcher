using System.IO.Compression;
using System.Text;
using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The <c>hunspell</c> word-form adapter (ticket 044): one downloaded archive (a <c>.zip</c> or <c>.oxt</c>) with one
/// Hunspell dictionary, a <c>.aff</c> and the <c>.dic</c> of the same name, expanded into its word forms.
/// </summary>
public sealed class HunspellAdapterTests : IDisposable
{
    private const string Aff = "SET UTF-8\nSFX A Y 1\nSFX A ити лю бити\n";
    private const string Dic = "2\nлюбити/A\nпривіт\n";

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void AnArchiveWithOneDictionary_GivesItsForms()
    {
        string path = Zip(("dictionaries/uk_UA.aff", Aff), ("dictionaries/uk_UA.dic", Dic), ("README_uk_UA.txt", "readme"), ("hyph_uk_UA.dic", "hyphenation"));

        Assert.Equal(["любити", "люблю", "привіт"], new HunspellAdapter().ReadForms(path).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnArchiveWithoutADictionary_Fails()
    {
        string path = Zip(("README.txt", "readme"));

        BuildException exception = Assert.Throws<BuildException>(() => new HunspellAdapter().ReadForms(path).ToList());

        Assert.Equal($"{path}: expected one Hunspell dictionary (a .aff file and its .dic), found 0.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void AnArchiveWithTwoDictionaries_Fails()
    {
        string path = Zip(("ru_RU.aff", Aff), ("ru_RU.dic", Dic), ("en_US.aff", Aff), ("en_US.dic", Dic));

        BuildException exception = Assert.Throws<BuildException>(() => new HunspellAdapter().ReadForms(path).ToList());

        Assert.Equal($"{path}: expected one Hunspell dictionary (a .aff file and its .dic), found 2.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void AnAffixFileWithoutItsDictionary_Fails()
    {
        string path = Zip(("uk_UA.aff", Aff), ("uk.dic", Dic));

        BuildException exception = Assert.Throws<BuildException>(() => new HunspellAdapter().ReadForms(path).ToList());

        Assert.Equal($"{path}: uk_UA.aff has no uk_UA.dic beside it.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void AFileThatIsNoArchive_Fails()
    {
        string path = _directory.Combine("uk_UA.dic");
        File.WriteAllText(path, Dic);

        BuildException exception = Assert.Throws<BuildException>(() => new HunspellAdapter().ReadForms(path).ToList());

        Assert.Equal($"{path}: not a zip archive.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void AProblemInTheDictionary_NamesTheArchiveAndTheFileInIt()
    {
        string path = Zip(("uk_UA.aff", "SET UTF-8\nCOMPOUNDFLAG X\n"), ("uk_UA.dic", Dic));

        BuildException exception = Assert.Throws<BuildException>(() => new HunspellAdapter().ReadForms(path).ToList());

        Assert.Equal($"{path}!uk_UA.aff, line 2: the directive COMPOUNDFLAG is not supported; it may change the word forms.", Assert.Single(exception.Problems));
    }

    private string Zip(params (string Name, string Text)[] entries)
    {
        string path = _directory.Combine($"{Guid.NewGuid():N}.zip");
        using ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach ((string name, string text) in entries)
        {
            using StreamWriter writer = new(archive.CreateEntry(name).Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(text);
        }

        return path;
    }
}
