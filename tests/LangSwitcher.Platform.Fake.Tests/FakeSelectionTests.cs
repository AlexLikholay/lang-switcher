using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The fake selection reader and clipboard bridge (ticket 020): both read the surface's selection, with a delay on fake
/// time; the clipboard keeps its own content.
/// </summary>
public sealed class FakeSelectionTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(50);

    private readonly FakeTimeProvider _time = new();

    [Fact]
    public async Task TheSelectionReader_ReadsTheSelection()
    {
        var reader = new FakeSelectionReader(Selected("hello ghbdtn", 6, 6), _time);

        Assert.Equal("ghbdtn", await reader.GetSelectionAsync(_timeout));
    }

    [Fact]
    public async Task TheSelectionReader_ReadsNothing_WithoutASelectionOrAccess()
    {
        Assert.Null(await new FakeSelectionReader(new FakeTextSurface("hello"), _time).GetSelectionAsync(_timeout));
        Assert.Null(await new FakeSelectionReader(Selected("hello", 0, 5), _time) { CanReadSelection = false }.GetSelectionAsync(_timeout));
    }

    [Fact]
    public async Task TheSelectionReader_AnswersAfterItsDelay_OrNothingWhenTheTimeoutEndsFirst()
    {
        var reader = new FakeSelectionReader(Selected("hello", 0, 5), _time) { Delay = TimeSpan.FromMilliseconds(20) };

        Task<string?> answer = reader.GetSelectionAsync(_timeout);
        _time.Advance(TimeSpan.FromMilliseconds(19));
        Assert.False(answer.IsCompleted);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hello", await answer);

        reader.Delay = TimeSpan.FromMilliseconds(60);
        Task<string?> late = reader.GetSelectionAsync(_timeout);
        _time.Advance(_timeout);
        Assert.True(late.IsCompleted);
        Assert.Null(await late);
    }

    [Fact]
    public async Task TheClipboardBridge_CopiesTheSelection_AndLeavesTheClipboardAsItWas()
    {
        var bridge = new FakeClipboardBridge(Selected("hello ghbdtn", 6, 6), _time) { Content = "kept" };

        Assert.Equal("ghbdtn", await bridge.CopySelectionAsync(_timeout));
        Assert.Equal("kept", bridge.Content);
    }

    [Fact]
    public async Task TheClipboardBridge_CopiesNothing_WithoutASelectionOrAClipboard()
    {
        Assert.Null(await new FakeClipboardBridge(new FakeTextSurface("hello"), _time).CopySelectionAsync(_timeout));
        Assert.Null(await new FakeClipboardBridge(Selected("hello", 0, 5), _time) { IsAvailable = false }.CopySelectionAsync(_timeout));
    }

    [Fact]
    public async Task TheClipboardBridge_CopiesAfterItsDelay_OrNothingWhenTheTimeoutEndsFirst()
    {
        var bridge = new FakeClipboardBridge(Selected("hello", 0, 5), _time) { Delay = TimeSpan.FromMilliseconds(20) };

        Task<string?> copy = bridge.CopySelectionAsync(_timeout);
        _time.Advance(TimeSpan.FromMilliseconds(19));
        Assert.False(copy.IsCompleted);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hello", await copy);

        bridge.Delay = TimeSpan.FromMilliseconds(60);
        Task<string?> late = bridge.CopySelectionAsync(_timeout);
        _time.Advance(_timeout);
        Assert.True(late.IsCompleted);
        Assert.Null(await late);
    }

    [Fact]
    public async Task TheyRejectNullsAndNegativeTimes()
    {
        var surface = new FakeTextSurface();
        var reader = new FakeSelectionReader(surface, _time);
        var bridge = new FakeClipboardBridge(surface, _time);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => reader.GetSelectionAsync(TimeSpan.FromMilliseconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => reader.Delay = TimeSpan.FromMilliseconds(-1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => bridge.CopySelectionAsync(TimeSpan.FromMilliseconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => bridge.Delay = TimeSpan.FromMilliseconds(-1));
        Assert.Throws<ArgumentNullException>(() => new FakeSelectionReader(null!, _time));
        Assert.Throws<ArgumentNullException>(() => new FakeSelectionReader(surface, null!));
        Assert.Throws<ArgumentNullException>(() => new FakeClipboardBridge(null!, _time));
        Assert.Throws<ArgumentNullException>(() => new FakeClipboardBridge(surface, null!));
    }

    private static FakeTextSurface Selected(string text, int start, int length)
    {
        var surface = new FakeTextSurface(text);
        surface.Select(start, length);
        return surface;
    }
}
