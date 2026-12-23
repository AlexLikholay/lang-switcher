using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The text verifier of Windows (ticket 071, ADR-0008): confirms that the text before the caret ends with the as-typed
/// token before a correction replaces it. It reads the element the focus context provider's current snapshot was
/// classified from, found anew for each read, on the provider's UIA thread (one client, one thread), within its own
/// deadline (ADR-0032):
/// <list type="bullet">
/// <item><see cref="VerifyResult.Ok"/> when the text before the caret ends with the expected text.</item>
/// <item><see cref="VerifyResult.Mismatch"/> when it does not, also when the token's last keys never came within the
/// deadline, or a selection is not empty.</item>
/// <item><see cref="VerifyResult.Unavailable"/> when the current snapshot cannot be read, the UIA thread is busy, a call
/// fails or gives no range, or no read ended by the deadline.</item>
/// </list>
/// It never throws for a platform failure.
/// </summary>
/// <param name="provider">The focus context provider whose current snapshot is read.</param>
public sealed class WindowsTextVerifier(WindowsFocusContextProvider provider) : ITextVerifier
{
    private readonly WindowsFocusContextProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _provider.VerifyTextBeforeCaretAsync(expected, timeout);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="expected"/> is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<VerifyResult> WordBeforeCaretIsAsync(string expected, TimeSpan timeout)
    {
        ArgumentException.ThrowIfNullOrEmpty(expected);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _provider.VerifyTextBeforeCaretAsync(expected, timeout, CaretTextRule.StandsAlone);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="expected"/> is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<VerifyResult> TextBeforeCaretIsAsync(string expected, TimeSpan timeout)
    {
        ArgumentException.ThrowIfNullOrEmpty(expected);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return _provider.VerifyTextBeforeCaretAsync(expected, timeout, CaretTextRule.IsAllTheText);
    }
}
