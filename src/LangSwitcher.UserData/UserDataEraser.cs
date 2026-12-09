namespace LangSwitcher.UserData;

/// <summary>
/// "Delete all my data" (ADR-0011, ADR-0013; ticket 062): deletes every file the app wrote to the data directory and
/// returns the stores to their empty state and defaults, while they go on serving the engine.
/// </summary>
public static class UserDataEraser
{
    /// <summary>The folder of the diagnostics log in the data directory (ticket 090).</summary>
    public const string LogsDirectoryName = "logs";

    /// <summary>
    /// Deletes the user database (with its journal and the databases set aside), <c>settings.json</c> (with its temporary
    /// file and the files set aside) and the <c>logs</c> folder; other files in the data directory are left as they are.
    /// The user store is emptied after what was queued for it is written, and the settings return to their defaults
    /// (<see cref="SettingsStore.Changed"/> is raised). Both persist what is added or saved afterwards.
    /// </summary>
    /// <param name="dataDirectory">The data directory the stores were opened on.</param>
    /// <param name="userStore">The user store.</param>
    /// <param name="settingsStore">The settings store.</param>
    /// <returns>What could not be deleted, content-free. Never throws for a file.</returns>
    public static DeleteAllResult DeleteAll(string dataDirectory, SqliteUserStore userStore, SettingsStore settingsStore)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataDirectory);
        ArgumentNullException.ThrowIfNull(userStore);
        ArgumentNullException.ThrowIfNull(settingsStore);

        int left = userStore.DeleteAll() + settingsStore.DeleteAll() + DeleteLogs(Path.Combine(dataDirectory, LogsDirectoryName));
        return new DeleteAllResult(left);
    }

    private static int DeleteLogs(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }

            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return 1;
        }
    }
}
