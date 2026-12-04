using LangSwitcher.App.Tracer;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>The tracer host's text verifier (ticket 026, tracer-only): it has no text access.</summary>
public sealed class TracerVerifierTests
{
    [Fact]
    public async Task EveryRequest_IsUnavailable() =>
        Assert.Equal(VerifyResult.Unavailable, await TracerVerifier.Instance.TextBeforeCaretEndsWithAsync("ghbdtn", TimeSpan.FromMilliseconds(30)));
}
