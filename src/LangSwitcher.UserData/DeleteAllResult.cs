namespace LangSwitcher.UserData;

/// <summary>What "delete all my data" did (ticket 062): content-free, no path or name.</summary>
/// <param name="EntriesLeft">The files and folders of the app's that could not be deleted (e.g. held open by another process).</param>
public readonly record struct DeleteAllResult(int EntriesLeft)
{
    /// <summary>Whether every file the app wrote to the data directory was deleted.</summary>
    public bool IsComplete => EntriesLeft == 0;
}
