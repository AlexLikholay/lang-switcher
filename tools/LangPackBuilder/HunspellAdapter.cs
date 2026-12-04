using System.IO.Compression;

namespace LangPackBuilder;

/// <summary>
/// The <c>hunspell</c> word-form adapter (ticket 044): a downloaded archive (<c>.zip</c>, or a LibreOffice <c>.oxt</c>)
/// holding one Hunspell dictionary, a <c>.aff</c> file and the <c>.dic</c> of the same name, expanded into every word form
/// Hunspell accepts outside compounds (<see cref="HunspellAffixFile"/>). Other files in the archive (readme, hyphenation,
/// thesaurus) are ignored; two dictionaries are ambiguous and fail, so a source never mixes languages unnoticed.
/// </summary>
public sealed class HunspellAdapter : IWordFormAdapter
{
    public IEnumerable<string> ReadForms(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using ZipArchive archive = Open(path);
        ZipArchiveEntry[] affixFiles = [.. archive.Entries.Where(e => e.FullName.EndsWith(".aff", StringComparison.OrdinalIgnoreCase))];
        if (affixFiles.Length != 1)
        {
            throw new BuildException($"{path}: expected one Hunspell dictionary (a .aff file and its .dic), found {affixFiles.Length}.");
        }

        ZipArchiveEntry affix = affixFiles[0];
        string dictionaryName = affix.FullName[..^".aff".Length] + ".dic";
        ZipArchiveEntry dictionary = archive.GetEntry(dictionaryName)
            ?? throw new BuildException($"{path}: {affix.FullName} has no {dictionaryName} beside it.");
        byte[] bytes;
        using (Stream stream = affix.Open())
        using (MemoryStream copy = new())
        {
            stream.CopyTo(copy);
            bytes = copy.ToArray();
        }

        HunspellAffixFile affixes = HunspellAffixFile.Parse(bytes, $"{path}!{affix.FullName}");
        foreach (string form in affixes.Expand(dictionary.Open, $"{path}!{dictionary.FullName}"))
        {
            yield return form;
        }
    }

    private static ZipArchive Open(string path)
    {
        try
        {
            return ZipFile.OpenRead(path);
        }
        catch (InvalidDataException)
        {
            throw new BuildException($"{path}: not a zip archive.");
        }
    }
}
