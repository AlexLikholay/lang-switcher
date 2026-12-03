using LangSwitcher.Core;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 024; ticket 090 reads the thresholds in the composition root): the thresholds the tracer host
/// decides with, the committed data/thresholds/thresholds.json, which the build copies next to the app.
/// </summary>
internal static class TracerThresholds
{
    /// <summary>The thresholds file next to the app.</summary>
    internal static string FilePath { get; } = Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json");

    /// <summary>Reads the thresholds file.</summary>
    /// <returns>The thresholds.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    /// <exception cref="InvalidDataException">The file holds no valid thresholds.</exception>
    internal static Thresholds Load() => Thresholds.Parse(File.ReadAllText(FilePath));
}
