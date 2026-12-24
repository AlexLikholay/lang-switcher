using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="ITextVerifier"/> (ticket 020): reads the text surface. <see cref="VerifyResult.Ok"/> when the text
/// before the caret ends with the expected text, <see cref="VerifyResult.Mismatch"/> when it does not (e.g. after the
/// surface's autocorrect), <see cref="VerifyResult.Unavailable"/> without text access or when its answer would come after
/// the timeout.
/// </summary>
/// <param name="surface">The surface it reads.</param>
/// <param name="time">The fake clock of its delay and of the timeouts.</param>
/// <remarks>Not thread-safe: the fake platform runs on one thread at a time (ticket 020).</remarks>
public sealed class FakeTextVerifier(FakeTextSurface surface, FakeTimeProvider time) : ITextVerifier
{
    private readonly FakeTextSurface _surface = surface ?? throw new ArgumentNullException(nameof(surface));
    private readonly FakeTimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private TimeSpan _delay;

    /// <summary>Whether the text before the caret can be read; <see langword="false"/> answers <see cref="VerifyResult.Unavailable"/>.</summary>
    public bool CanReadText { get; set; } = true;

    /// <summary>
    /// How long the verifier takes to answer, on fake time; it reads the surface when it answers. Longer than the
    /// timeout: <see cref="VerifyResult.Unavailable"/> when the timeout ends. Zero (the default) answers at once.
    /// </summary>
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
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return Answer(before => before.EndsWith(expected, StringComparison.Ordinal), timeout);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="expected"/> is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<VerifyResult> WordBeforeCaretIsAsync(string expected, TimeSpan timeout)
    {
        ArgumentException.ThrowIfNullOrEmpty(expected);
        return Answer(
            before => before.EndsWith(expected, StringComparison.Ordinal)
                && (before.Length == expected.Length || char.IsWhiteSpace(before[^(expected.Length + 1)])),
            timeout);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="expected"/> is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<TextPlace> PlaceBeforeCaretAsync(string expected, TimeSpan timeout)
    {
        ArgumentException.ThrowIfNullOrEmpty(expected);
        return Answer(
            before => !before.EndsWith(expected, StringComparison.Ordinal) ? TextPlace.Elsewhere
                : before.Length == expected.Length ? TextPlace.TextStart
                : ITextVerifier.IsLineBreak(before[^(expected.Length + 1)]) ? TextPlace.LineStart
                : TextPlace.Elsewhere,
            timeout);
    }

    private Task<VerifyResult> Answer(Func<string, bool> matches, TimeSpan timeout) =>
        Answer(before => matches(before) ? VerifyResult.Ok : VerifyResult.Mismatch, timeout);

    /// <summary>The answer read off the surface after the delay; the default, for "cannot tell", past the timeout or without text access.</summary>
    private Task<TAnswer> Answer<TAnswer>(Func<string, TAnswer> read, TimeSpan timeout)
        where TAnswer : struct, Enum
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _delay > timeout
            ? FakeOperations.After(_time, timeout, () => default(TAnswer))
            : FakeOperations.After(_time, _delay, () => CanReadText ? read(_surface.TextBeforeCaret) : default);
    }
}
