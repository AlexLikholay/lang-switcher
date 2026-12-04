namespace LangPackBuilder;

/// <summary>
/// A build or check that cannot go on (ticket 043): a source manifest that breaks the licence policy or its own format, a
/// download that fails or does not match its checksum, or source data the pack's sections reject. Every problem is a
/// sentence that names the file and the source it is about.
/// </summary>
public sealed class BuildException : Exception
{
    public BuildException(IReadOnlyList<string> problems)
        : base(string.Join(Environment.NewLine, problems))
    {
        ArgumentOutOfRangeException.ThrowIfZero(problems.Count);
        Problems = problems;
    }

    public BuildException(string problem, Exception? innerException = null)
        : base(problem, innerException) => Problems = [problem];

    /// <summary>The problems, one sentence each.</summary>
    public IReadOnlyList<string> Problems { get; }
}
