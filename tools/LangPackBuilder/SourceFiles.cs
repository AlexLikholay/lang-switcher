namespace LangPackBuilder;

/// <summary>The checks of an adapter on the files of a source it is given.</summary>
internal static class SourceFiles
{
    /// <summary>The one file of a source whose adapter reads one file.</summary>
    /// <exception cref="BuildException">The source has more than one file.</exception>
    public static string Single(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return paths.Count == 1
            ? paths[0]
            : throw new BuildException($"{string.Join(", ", paths)}: expected one file, got {paths.Count}.");
    }
}
