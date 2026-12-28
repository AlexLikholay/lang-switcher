namespace LangSwitcher.Tests.Shared;

/// <summary>A directory of the test's own under the temp folder, deleted when disposed (what can be deleted).</summary>
internal sealed class TemporaryDirectory : IDisposable
{
    internal TemporaryDirectory() => Directory.CreateDirectory(Path);

    /// <summary>The directory.</summary>
    internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "LangSwitcher.Tests", Guid.NewGuid().ToString("N"));

    /// <summary>A path inside it.</summary>
    internal string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    /// <summary>Writes the settings file of a data directory with only the enabled languages given (ticket 061).</summary>
    internal void WriteSettings(string dataDirectory, params string[] enabledLanguages) => WriteSettings(dataDirectory, enabledLanguages, undosBeforeException: null, exceptionAfterDeletion: false);

    /// <summary>The same, with the rule of undos (ADR-0043) on where a number of undos is given, the deletion rule where asked, a typo mode of its own where one is given, and the hint popup (ADR-0077) where asked.</summary>
    internal void WriteSettings(string dataDirectory, string[] enabledLanguages, int? undosBeforeException, bool exceptionAfterDeletion, string? typoCorrection = null, bool hintPopup = false)
    {
        string rules = $", \"exceptionRules\": {{ \"afterUndos\": {(undosBeforeException is null ? "false" : "true")}, \"undos\": {undosBeforeException ?? 3}, "
            + $"\"afterDeletion\": {(exceptionAfterDeletion ? "true" : "false")} }}"
            + (typoCorrection is null ? string.Empty : $", \"typoCorrection\": \"{typoCorrection}\"")
            + (hintPopup ? ", \"hintPopup\": true" : string.Empty);
        _ = Directory.CreateDirectory(dataDirectory);
        File.WriteAllText(
            System.IO.Path.Combine(dataDirectory, "settings.json"),
            $"{{ \"format\": 1, \"enabledLanguages\": [{string.Join(", ", enabledLanguages.Select(language => $"\"{language}\""))}]{rules} }}");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file still held (a mapped pack until the finalizer, a log another process writes): left to the temp folder.
        }
    }
}
