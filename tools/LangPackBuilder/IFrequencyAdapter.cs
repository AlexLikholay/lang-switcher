namespace LangPackBuilder;

/// <summary>
/// A frequency adapter (CONTEXT: source adapter): reads the corpus counts of one downloaded source for the frequency join.
/// The pipeline canonicalises the apostrophes and adds up the counts of a form across lines and sources.
/// </summary>
public interface IFrequencyAdapter
{
    /// <summary>The source's forms with their counts, in any order.</summary>
    /// <param name="path">The verified file in the source cache.</param>
    /// <exception cref="BuildException">The file is not in the adapter's format.</exception>
    IEnumerable<(string Form, long Count)> ReadCounts(string path);
}
