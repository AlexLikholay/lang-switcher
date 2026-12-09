namespace LangSwitcher.UserData;

/// <summary>
/// Deletes the files a store wrote to the data directory, for "delete all my data" (ticket 062): those of exact names and
/// those whose names start with a prefix of its own (the files set aside). Nothing else is touched.
/// </summary>
internal static class UserDataFiles
{
    /// <summary>Deletes the files of a store in a directory.</summary>
    /// <param name="directory">The data directory.</param>
    /// <param name="names">The exact names of the store's files.</param>
    /// <param name="prefixes">The prefixes of the names of the files it sets aside.</param>
    /// <returns>The number of the store's files that could not be deleted.</returns>
    internal static int Delete(string directory, IEnumerable<string> names, IReadOnlyList<string> prefixes)
    {
        if (!Directory.Exists(directory))
        {
            return 0;
        }

        int left = 0;
        foreach (string name in names)
        {
            left += TryDelete(Path.Combine(directory, name)) ? 0 : 1;
        }

        foreach (string path in Directory.EnumerateFiles(directory))
        {
            string name = Path.GetFileName(path);
            if (prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            {
                left += TryDelete(path) ? 0 : 1;
            }
        }

        return left;
    }

    /// <summary>Deletes a file; one that does not exist is deleted already.</summary>
    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
