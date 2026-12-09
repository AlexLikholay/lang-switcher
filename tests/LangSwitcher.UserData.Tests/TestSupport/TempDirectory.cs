namespace LangSwitcher.UserData.Tests.TestSupport;

/// <summary>A data directory of its own for one test, deleted with everything in it when the test ends.</summary>
internal sealed class TempDirectory : IDisposable
{
    internal TempDirectory() => Directory.CreateDirectory(Path);

    /// <summary>The directory.</summary>
    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "langswitcher-userdata-" + Guid.NewGuid().ToString("N"));

    /// <summary>The path of the store's database in the directory.</summary>
    internal string DatabasePath => System.IO.Path.Combine(Path, SqliteUserStore.FileName);

    /// <summary>The path of the settings file in the directory.</summary>
    internal string SettingsPath => System.IO.Path.Combine(Path, SettingsStore.FileName);

    /// <summary>The files in the directory, by name.</summary>
    internal string[] FileNames => [.. Directory.GetFiles(Path).Select(System.IO.Path.GetFileName).Order(StringComparer.Ordinal)!];

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
