namespace LangPackBuilder;

/// <summary>
/// A word-form adapter (CONTEXT: source adapter): reads the word forms of one downloaded source for the expand stage, in
/// the source's own spelling; the pipeline canonicalises the apostrophes and merges the forms of every source.
/// </summary>
public interface IWordFormAdapter
{
    /// <summary>The source's word forms, in any order, repeats allowed.</summary>
    /// <param name="path">The verified file in the source cache.</param>
    /// <exception cref="BuildException">The file is not in the adapter's format.</exception>
    IEnumerable<string> ReadForms(string path);
}
