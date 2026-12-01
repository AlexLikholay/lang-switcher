using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="ISelectionReader"/> (ticket 020): reads the selection of the text surface;
/// <see langword="null"/> when nothing is selected, without selection access, or when its answer would come after the
/// timeout.
/// </summary>
/// <param name="surface">The surface it reads.</param>
/// <param name="time">The fake clock of its delay and of the timeouts.</param>
/// <remarks>Not thread-safe: the fake platform runs on one thread at a time (ticket 020).</remarks>
public sealed class FakeSelectionReader(FakeTextSurface surface, FakeTimeProvider time) : ISelectionReader
{
    private readonly FakeTextSurface _surface = surface ?? throw new ArgumentNullException(nameof(surface));
    private readonly FakeTimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private TimeSpan _delay;

    /// <summary>Whether the selection can be read; <see langword="false"/> answers <see langword="null"/>.</summary>
    public bool CanReadSelection { get; set; } = true;

    /// <summary>How long the reader takes to answer, on fake time; zero (the default) answers at once.</summary>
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
    public Task<string?> GetSelectionAsync(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _delay > timeout
            ? FakeOperations.After<string?>(_time, timeout, () => null)
            : FakeOperations.After(_time, _delay, Read);
    }

    private string? Read() => CanReadSelection && _surface.SelectionLength > 0 ? _surface.SelectedText : null;
}
