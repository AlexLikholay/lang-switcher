using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A stub <see cref="ITextVerifier"/> for replayed streams (ticket 026): it answers <see cref="Result"/> at once and records
/// every request. A test that cannot see the text uses it instead of the fake platform's verifier.
/// </summary>
internal sealed class StubTextVerifier : ITextVerifier
{
    /// <summary>The answer to every request; <see cref="VerifyResult.Ok"/> unless the test says otherwise.</summary>
    internal VerifyResult Result { get; init; } = VerifyResult.Ok;

    /// <summary>Every request: the expected text and the timeout.</summary>
    internal ConcurrentQueue<(string Expected, TimeSpan Timeout)> Requests { get; } = new();

    public Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout)
    {
        Requests.Enqueue((expected, timeout));
        return Task.FromResult(Result);
    }

    public Task<VerifyResult> WordBeforeCaretIsAsync(string expected, TimeSpan timeout) => TextBeforeCaretEndsWithAsync(expected, timeout);

    /// <summary>The start of the text where the answer is <see cref="VerifyResult.Ok"/>.</summary>
    public async Task<TextPlace> PlaceBeforeCaretAsync(string expected, TimeSpan timeout) => await TextBeforeCaretEndsWithAsync(expected, timeout) switch
    {
        VerifyResult.Ok => TextPlace.TextStart,
        VerifyResult.Mismatch => TextPlace.Elsewhere,
        _ => TextPlace.Unknown,
    };
}
