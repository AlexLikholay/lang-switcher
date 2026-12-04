using System.IO.Compression;
using System.Text;
using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The <c>opencorpora</c> word-form adapter (ticket 045): the OpenCorpora dictionary's XML (plain or in a <c>.zip</c>),
/// every <c>f</c> form of every lemma; the forms of proper names capitalised and of abbreviations in capitals, as the
/// lookup forms expect (CONTEXT), since OpenCorpora writes every form in lower case.
/// </summary>
public sealed class OpenCorporaAdapterTests : IDisposable
{
    private const string Dictionary = """
        <?xml version="1.0" encoding="utf-8" standalone="yes"?>
        <dictionary version="0.92" revision="417127">
        <grammemes><grammeme parent=""><name>POST</name></grammeme></grammemes>
        <restrictions></restrictions>
        <lemmata>
        <lemma id="1" rev="1"><l t="ёж"><g v="NOUN"/><g v="anim"/><g v="masc"/></l><f t="ёж"><g v="sing"/><g v="nomn"/></f><f t="ежа"><g v="sing"/><g v="gent"/></f></lemma>
        <lemma id="2" rev="2"><l t="москва"><g v="NOUN"/><g v="Sgtm"/><g v="Geox"/></l><f t="москва"><g v="nomn"/></f><f t="москвы"><g v="gent"/></f></lemma>
        <lemma id="3" rev="3"><l t="иван"><g v="NOUN"/><g v="Name"/></l><f t="иван"/></lemma>
        <lemma id="4" rev="4"><l t="пушкин"><g v="NOUN"/><g v="Surn"/></l><f t="пушкин"/></lemma>
        <lemma id="5" rev="5"><l t="ильич"><g v="NOUN"/><g v="Patr"/></l><f t="ильич"/></lemma>
        <lemma id="6" rev="6"><l t="газпром"><g v="NOUN"/><g v="Orgn"/></l><f t="газпром"/></lemma>
        <lemma id="7" rev="7"><l t="жигули"><g v="NOUN"/><g v="Trad"/></l><f t="жигули"/></lemma>
        <lemma id="8" rev="8"><l t="мвд"><g v="NOUN"/><g v="Abbr"/></l><f t="мвд"/></lemma>
        <lemma id="9" rev="9"><l t="кое-что"><g v="NPRO"/></l><f t="кое-что"><g v="Name"/></f></lemma>
        </lemmata>
        <link_types></link_types>
        <links></links>
        </dictionary>
        """;

    private static readonly string[] _forms =
        ["Газпром", "Жигули", "Иван", "Ильич", "МВД", "Москва", "Москвы", "Пушкин", "ежа", "кое-что", "ёж"];

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void TheXml_GivesEveryFormOfEveryLemma_ProperNamesCapitalised_AbbreviationsInCapitals()
    {
        string path = Write("dict.opcorpora.xml", Dictionary);

        Assert.Equal(_forms, new OpenCorporaAdapter().ReadForms([path]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheXmlInAZip_GivesTheSameForms()
    {
        string path = _directory.Combine("dict.opcorpora.xml.zip");
        using (ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create))
        using (StreamWriter writer = new(archive.CreateEntry("dict.opcorpora.xml").Open(), new UTF8Encoding(false)))
        {
            writer.Write(Dictionary);
        }

        Assert.Equal(_forms, new OpenCorporaAdapter().ReadForms([path]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AZipWithoutAnXmlFile_Fails()
    {
        string path = _directory.Combine("dict.zip");
        using (ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            archive.CreateEntry("README.txt");
        }

        BuildException exception = Assert.Throws<BuildException>(() => new OpenCorporaAdapter().ReadForms([path]).ToList());

        Assert.Equal($"{path}: expected one .xml file in the archive, found 0.", Assert.Single(exception.Problems));
    }

    [Theory]
    [InlineData("<dictionary><lemmata><lemma><l t=\"ёж\"></lemma></lemmata></dictionary>")]
    [InlineData("<dictionary><lemmata><lemma><f t=\"ёж\"/></lemma></lemmata></dictionary>")]
    [InlineData("<corpus/>")]
    public void AFileThatIsNoOpenCorporaDictionary_Fails(string xml)
    {
        string path = Write("dict.opcorpora.xml", xml);

        BuildException exception = Assert.Throws<BuildException>(() => new OpenCorporaAdapter().ReadForms([path]).ToList());

        Assert.StartsWith($"{path}: not an OpenCorpora dictionary", Assert.Single(exception.Problems), StringComparison.Ordinal);
    }

    private string Write(string name, string text)
    {
        string path = _directory.Combine(name);
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }
}
