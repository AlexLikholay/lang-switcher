using System.Globalization;
using System.IO.Compression;
using System.Xml;

namespace LangPackBuilder;

/// <summary>
/// The <c>opencorpora</c> word-form adapter (ticket 045): the OpenCorpora dictionary's XML (<c>dict.opcorpora.xml</c>,
/// plain or as the one <c>.xml</c> file of a <c>.zip</c>), read as a stream: the <c>t</c> of every <c>f</c> (form) of every
/// <c>lemma</c>. OpenCorpora writes every form in lower case; the lexicon keeps proper names capitalised and abbreviations
/// in capitals (ticket 041, as the Hunspell dictionaries write them), so the forms of a lemma whose <c>l</c> has the
/// grammeme <c>Name</c>, <c>Surn</c>, <c>Patr</c>, <c>Geox</c>, <c>Orgn</c> or <c>Trad</c> are capitalised, and of one with
/// <c>Abbr</c> upper-cased. Grammemes of a single form do not change its case.
/// </summary>
public sealed class OpenCorporaAdapter : IWordFormAdapter
{
    private static readonly HashSet<string> _properNames = new(StringComparer.Ordinal) { "Name", "Surn", "Patr", "Geox", "Orgn", "Trad" };

    private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

    private enum Case
    {
        AsWritten,
        Capitalised,
        Capitals,
    }

    public IEnumerable<string> ReadForms(IReadOnlyList<string> paths)
    {
        string path = SourceFiles.Single(paths);
        return path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? ReadArchive(path) : Read(path, () => File.OpenRead(path));
    }

    private static IEnumerable<string> ReadArchive(string path)
    {
        using ZipArchive archive = ZipFile.OpenRead(path);
        ZipArchiveEntry[] xml = [.. archive.Entries.Where(e => e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))];
        if (xml.Length != 1)
        {
            throw new BuildException($"{path}: expected one .xml file in the archive, found {xml.Length}.");
        }

        foreach (string form in Read(path, xml[0].Open))
        {
            yield return form;
        }
    }

    private static IEnumerable<string> Read(string path, Func<Stream> open)
    {
        using Stream stream = open();
        using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = true });
        IEnumerator<string> forms = Forms(reader, path).GetEnumerator();
        while (true)
        {
            try
            {
                if (!forms.MoveNext())
                {
                    yield break;
                }
            }
            catch (XmlException exception)
            {
                throw new BuildException($"{path}: not an OpenCorpora dictionary: {exception.Message}", exception);
            }

            yield return forms.Current;
        }
    }

    private static IEnumerable<string> Forms(XmlReader reader, string path)
    {
        reader.MoveToContent();
        if (reader.Name != "dictionary")
        {
            throw new BuildException($"{path}: not an OpenCorpora dictionary: its root is <{reader.Name}>, not <dictionary>.");
        }

        Case? lemmaCase = null;
        bool inLemma = false;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Name == "lemma")
            {
                inLemma = false;
                lemmaCase = null;
                continue;
            }

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            switch (reader.Name)
            {
                case "lemma":
                    inLemma = !reader.IsEmptyElement;
                    lemmaCase = null;
                    break;
                case "l" when inLemma:
                    lemmaCase = CaseOf(reader);
                    break;
                case "f" when inLemma:
                    string form = reader.GetAttribute("t")
                        ?? throw new BuildException($"{path}: not an OpenCorpora dictionary: a form without 't'.");
                    yield return lemmaCase switch
                    {
                        null => throw new BuildException($"{path}: not an OpenCorpora dictionary: a form before its lemma's <l>."),
                        Case.Capitalised => form.Length == 0 ? form : char.ToUpper(form[0], _russian) + form[1..],
                        Case.Capitals => form.ToUpper(_russian),
                        _ => form,
                    };
                    break;
            }
        }
    }

    /// <summary>The case of a lemma's forms, from the grammemes of its <c>l</c>; leaves the reader on the <c>l</c>'s end.</summary>
    private static Case CaseOf(XmlReader reader)
    {
        Case result = Case.AsWritten;
        if (reader.IsEmptyElement)
        {
            return result;
        }

        int depth = reader.Depth;
        while (reader.Read() && !(reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth))
        {
            if (reader.NodeType == XmlNodeType.Element && reader.Name == "g")
            {
                string? grammeme = reader.GetAttribute("v");
                if (grammeme == "Abbr")
                {
                    result = Case.Capitals;
                }
                else if (grammeme is not null && _properNames.Contains(grammeme) && result == Case.AsWritten)
                {
                    result = Case.Capitalised;
                }
            }
        }

        return result;
    }
}
