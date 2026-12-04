using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// The tracer host's text verifier (tracer-only, ticket 026; the UIA verifier is ticket 071): it has no text access, so it
/// answers <see cref="VerifyResult.Unavailable"/> at once. The tracer's focus never lets the text be read, so the engine
/// does not ask it; the unverified threshold set decides there.
/// </summary>
internal sealed class TracerVerifier : ITextVerifier
{
    private TracerVerifier()
    {
    }

    /// <summary>The verifier.</summary>
    internal static TracerVerifier Instance { get; } = new();

    /// <inheritdoc/>
    public Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout) => Task.FromResult(VerifyResult.Unavailable);
}
