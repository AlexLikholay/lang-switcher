namespace LangPackBuilder;

/// <summary>
/// A word-form adapter (CONTEXT: source adapter): reads the word forms of one downloaded source for the expand stage, in
/// the source's own spelling; the pipeline canonicalises the apostrophes and merges the forms of every source.
/// </summary>
public interface IWordFormAdapter
{
    /// <summary>The source's word forms, in any order, repeats allowed.</summary>
    /// <param name="paths">The source's verified files in the source cache, in the order of its files.</param>
    /// <exception cref="BuildException">The files are not in the adapter's format, or not as many as it reads.</exception>
    IEnumerable<string> ReadForms(IReadOnlyList<string> paths);
}
