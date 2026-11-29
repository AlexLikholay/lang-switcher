using System.Collections.Frozen;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 removes it): the processes in which the tracer host arms the input gate, by the
/// image file name of the foreground window's process. In them the focused document is taken to be no password field;
/// everywhere else the engine is unarmed.
/// </summary>
internal sealed class TracerAllowlist
{
    private readonly FrozenSet<string> _processNames;

    /// <summary>Creates an allowlist of process names, e.g. <c>notepad.exe</c>; compared ignoring case.</summary>
    /// <param name="processNames">The image file names.</param>
    internal TracerAllowlist(params IEnumerable<string> processNames) =>
        _processNames = processNames.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The tracer's allowlist: Notepad only.</summary>
    internal static TracerAllowlist Notepad { get; } = new("notepad.exe");

    /// <summary>Whether the gate may be armed while this process has the foreground.</summary>
    /// <param name="processName">The image file name of the foreground window's process; <see langword="null"/> when unknown.</param>
    internal bool Allows(string? processName) => processName is not null && _processNames.Contains(processName);
}
