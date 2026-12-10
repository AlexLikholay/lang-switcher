using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The selection reader of Windows (ticket 072, ADR-0014): reads the selection of the element the focus context
/// provider's current snapshot was classified from, through its text pattern, on the provider's UIA thread (one client,
/// one thread), within the caller's deadline (ADR-0032). The element is found anew for each read (a kept Win32 Edit
/// element answers stale text, ticket 071), and the selection is read twice: only two reads that agree are the
/// selection (spike 016). It gives <see langword="null"/> when nothing is selected, the selection is more than one range
/// or longer than <see cref="MaxLength"/>, the snapshot cannot read its selection (consoles among them), the UIA thread is
/// busy, a call fails, or no two reads ended by the deadline. It never throws for a platform failure.
/// </summary>
/// <param name="provider">The focus context provider whose current snapshot is read.</param>
public sealed class WindowsSelectionReader(WindowsFocusContextProvider provider) : ISelectionReader
{
    /// <summary>
    /// The longest selection read, in UTF-16 units; a longer one is no selection to convert. The engine converts
    /// selections of at most 256 units (ticket 029); the reader reads a few more so that it never cuts one the engine
    /// would take.
    /// </summary>
    public const int MaxLength = 1024;

    private readonly WindowsFocusContextProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<string?> GetSelectionAsync(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _provider.ReadSelectionAsync(timeout);
    }
}
