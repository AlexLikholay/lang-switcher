using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>The fake verifier (ticket 020): Ok, Mismatch and Unavailable from the surface, and a delay on fake time.</summary>
public sealed class FakeTextVerifierTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(30);

    private readonly FakeTimeProvider _time = new();

    [Fact]
    public async Task Ok_WhenTheTextBeforeTheCaretEndsWithTheExpectedText()
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface("hello ghbdtn"), _time);

        Assert.Equal(VerifyResult.Ok, await verifier.TextBeforeCaretEndsWithAsync("ghbdtn", _timeout));
    }

    [Theory]
    [InlineData("ghbdtn", VerifyResult.Ok)]
    [InlineData("hello ghbdtn", VerifyResult.Ok)]
    [InlineData("hello\nghbdtn", VerifyResult.Ok)]
    [InlineData("xghbdtn", VerifyResult.Mismatch)]
    [InlineData("(ghbdtn", VerifyResult.Mismatch)]
    [InlineData("hello ghbdtm", VerifyResult.Mismatch)]
    public async Task AWordStandsAlone_AfterWhiteSpaceOrAtTheStart(string text, VerifyResult expected)
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface(text), _time);

        Assert.Equal(expected, await verifier.WordBeforeCaretIsAsync("ghbdtn", _timeout));
    }

    [Theory]
    [InlineData("ghbdtn", TextPlace.TextStart)]
    [InlineData("\nghbdtn", TextPlace.LineStart)]
    [InlineData("hello\r\nghbdtn", TextPlace.LineStart)]
    [InlineData(" ghbdtn", TextPlace.Elsewhere)]
    [InlineData("hello ghbdtn", TextPlace.Elsewhere)]
    [InlineData("ghbdtm", TextPlace.Elsewhere)]
    public async Task ThePlaceOfAWord_IsWhatIsRightBeforeIt(string text, TextPlace expected)
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface(text), _time);

        Assert.Equal(expected, await verifier.PlaceBeforeCaretAsync("ghbdtn", _timeout));
    }

    [Fact]
    public async Task ThePlaceOfAWord_IsUnknown_WithoutTextAccess()
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface("ghbdtn"), _time) { CanReadText = false };

        Assert.Equal(TextPlace.Unknown, await verifier.PlaceBeforeCaretAsync("ghbdtn", _timeout));
    }

    [Fact]
    public async Task WhetherAWordStandsAlone_IsUnavailable_WithoutTextAccess()
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface("ghbdtn"), _time) { CanReadText = false };

        Assert.Equal(VerifyResult.Unavailable, await verifier.WordBeforeCaretIsAsync("ghbdtn", _timeout));
    }

    /// <summary>ADR-0071: all three questions take the first letter in the other case and any apostrophe.</summary>
    [Theory]
    [InlineData("It\u2019s", "it's")]
    [InlineData("(\u041f\u0440\u0438", "(\u043f\u0440\u0438")]
    public async Task ATextTheApplicationCapitalised_OrWhoseApostropheItChanged_IsTheExpectedText(string text, string expected)
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface(text), _time);

        Assert.Equal(VerifyResult.Ok, await verifier.TextBeforeCaretEndsWithAsync(expected, _timeout));
        Assert.Equal(VerifyResult.Ok, await verifier.WordBeforeCaretIsAsync(expected, _timeout));
        Assert.Equal(TextPlace.TextStart, await verifier.PlaceBeforeCaretAsync(expected, _timeout));
    }

    [Fact]
    public async Task Mismatch_WhenTheApplicationCorrectedTheText()
    {
        var surface = new FakeTextSurface();
        surface.AutoCorrect = before => before == "ghbdtn" ? "ghbdtN" : before;
        surface.Apply(new ReplacementPlan(0, "ghbdtn", BoundaryKind.None, targetLayout: null, string.Empty));
        var verifier = new FakeTextVerifier(surface, _time);

        Assert.Equal(VerifyResult.Mismatch, await verifier.TextBeforeCaretEndsWithAsync("ghbdtn", _timeout));
    }

    [Fact]
    public async Task Mismatch_WhenTheExpectedTextIsAfterTheCaret()
    {
        var surface = new FakeTextSurface("ghbdtn");
        surface.Select(0, 0);
        var verifier = new FakeTextVerifier(surface, _time);

        Assert.Equal(VerifyResult.Mismatch, await verifier.TextBeforeCaretEndsWithAsync("ghbdtn", _timeout));
    }

    [Fact]
    public async Task Unavailable_WithoutTextAccess()
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface("ghbdtn"), _time) { CanReadText = false };

        Assert.Equal(VerifyResult.Unavailable, await verifier.TextBeforeCaretEndsWithAsync("ghbdtn", _timeout));
    }

    [Fact]
    public async Task ADelay_AnswersWhenItEnds_FromTheSurfaceAsItIsThen()
    {
        var surface = new FakeTextSurface("ghbdt");
        var verifier = new FakeTextVerifier(surface, _time) { Delay = TimeSpan.FromMilliseconds(10) };

        Task<VerifyResult> answer = verifier.TextBeforeCaretEndsWithAsync("ghbdtn", _timeout);
        surface.Apply(new ReplacementPlan(0, "n", BoundaryKind.None, targetLayout: null, string.Empty));
        _time.Advance(TimeSpan.FromMilliseconds(9));
        Assert.False(answer.IsCompleted);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(answer.IsCompleted);
        Assert.Equal(VerifyResult.Ok, await answer);
    }

    [Fact]
    public async Task ADelayBeyondTheTimeout_IsUnavailableWhenTheTimeoutEnds()
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface("ghbdtn"), _time) { Delay = TimeSpan.FromMilliseconds(40) };

        Task<VerifyResult> answer = verifier.TextBeforeCaretEndsWithAsync("ghbdtn", _timeout);
        _time.Advance(TimeSpan.FromMilliseconds(29));
        Assert.False(answer.IsCompleted);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(answer.IsCompleted);
        Assert.Equal(VerifyResult.Unavailable, await answer);
    }

    [Fact]
    public async Task ItRejectsNullsAndNegativeTimes()
    {
        var verifier = new FakeTextVerifier(new FakeTextSurface(), _time);

        await Assert.ThrowsAsync<ArgumentNullException>(() => verifier.TextBeforeCaretEndsWithAsync(null!, _timeout));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => verifier.TextBeforeCaretEndsWithAsync("a", TimeSpan.FromMilliseconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => verifier.Delay = TimeSpan.FromMilliseconds(-1));
        Assert.Throws<ArgumentNullException>(() => new FakeTextVerifier(null!, _time));
        Assert.Throws<ArgumentNullException>(() => new FakeTextVerifier(new FakeTextSurface(), null!));
    }
}
