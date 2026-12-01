using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="IClipboardBridge"/> (ticket 020): copies the text surface's selection and leaves the clipboard's
/// own <see cref="Content"/> as it was, as the platform restores it; <see langword="null"/> when nothing is selected, the
/// clipboard is unavailable, or the copy would land after the timeout.
/// </summary>
/// <param name="surface">The surface whose selection is copied.</param>
/// <param name="time">The fake clock of its delay and of the timeouts.</param>
/// <remarks>Not thread-safe: the fake platform runs on one thread at a time (ticket 020).</remarks>
public sealed class FakeClipboardBridge(FakeTextSurface surface, FakeTimeProvider time) : IClipboardBridge
{
    private readonly FakeTextSurface _surface = surface ?? throw new ArgumentNullException(nameof(surface));
    private readonly FakeTimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private TimeSpan _delay;

    /// <summary>What the clipboard held before a copy; every copy leaves it so.</summary>
    public string? Content { get; set; }

    /// <summary>Whether the clipboard can be used; <see langword="false"/> answers <see langword="null"/>.</summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>How long the copy takes to land, on fake time; zero (the default) lands at once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan Delay
    {
        get => _delay;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _delay = value;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<string?> CopySelectionAsync(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _delay > timeout
            ? FakeOperations.After<string?>(_time, timeout, () => null)
            : FakeOperations.After(_time, _delay, Copy);
    }

    private string? Copy() => IsAvailable && _surface.SelectionLength > 0 ? _surface.SelectedText : null;
}
