namespace LangPackBuilder;

/// <summary>
/// A frequency adapter (CONTEXT: source adapter): reads the corpus counts of one downloaded source for the frequency join.
/// The pipeline canonicalises the apostrophes and adds up the counts of a form across lines and sources.
/// </summary>
public interface IFrequencyAdapter
{
    /// <summary>The source's forms with their counts, in any order.</summary>
    /// <param name="paths">The source's verified files in the source cache, in the order of its files.</param>
    /// <exception cref="BuildException">The files are not in the adapter's format, or not as many as it reads.</exception>
    IEnumerable<(string Form, long Count)> ReadCounts(IReadOnlyList<string> paths);
}
