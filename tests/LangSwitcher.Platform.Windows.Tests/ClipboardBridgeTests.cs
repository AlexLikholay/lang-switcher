using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The clipboard bridge on a clipboard in memory (ticket 072): it saves every format, sends the copy command, waits for
/// the clipboard to change within the caller's deadline, reads the text and writes back what it saved; where it could not
/// restore the clipboard it copies nothing; a copy that comes late is watched for 500 ms more and undone; it never
/// throws, and the clipboard's content never reaches the diagnostics. Run with nothing else (timing bounds; ticket 008: in
/// the project's parallel phase, beside tests that kept every CPU busy, the bridge did not see a copy made 28–55 ms after
/// the copy command by its 100 ms deadline, 1–7 runs in 100).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class ClipboardBridgeTests : IDisposable
{
    private const string Selection = "ghbdtn vbh";

    /// <summary>The engine's clipboard budget (ticket 029).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(100);

    private static readonly TimeSpan _wait = TimeSpan.FromSeconds(5);

    private readonly FakeClipboard _clipboard = new();
    private readonly FakeCopyCommand _copy = new();
    private readonly RecordingDiagnosticsSink _diagnostics = new();
    private readonly ProcessPauses _pauses = new();
    private readonly WindowsClipboardBridge _bridge;

    public ClipboardBridgeTests()
    {
        _clipboard.Change(FakeClipboard.TextHtmlAndBitmap);
        _bridge = new WindowsClipboardBridge(_diagnostics, () => _clipboard, _copy.Command, ClipboardTimings.Default);
    }

    [Fact]
    public async Task TheSelection_IsCopied_AndEveryFormatOfTheClipboardIsWrittenBackExactly()
    {
        (uint, byte[])[] before = _clipboard.Content;
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(10), _clipboard, Selection);

        string? copied = await _bridge.CopySelectionAsync(_deadline);

        AssertCopied(copied);
        Assert.Equal(1, _copy.Sends);
        AssertContent(before);
        Assert.Equal(1, _clipboard.Writes);
        Assert.Single(_diagnostics.DurationsOf(ClipboardMetric.Copy));
        Assert.Empty(_clipboard.Misuses);
    }

    [Fact]
    public async Task AnEmptyClipboard_IsEmptyAgainAfterwards()
    {
        _clipboard.Change();
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        AssertCopied(await _bridge.CopySelectionAsync(_deadline));
        Assert.Empty(_clipboard.Content);
    }

    [Theory]
    [InlineData(true, false, ClipboardDiagnostic.Console)]
    [InlineData(false, true, ClipboardDiagnostic.ModifierDown)]
    public async Task InAConsole_OrWithAModifierDown_NothingIsSent(bool console, bool modifier, ClipboardDiagnostic reason)
    {
        (uint, byte[])[] before = _clipboard.Content;
        _copy.ConsoleFocused = console;
        _copy.ModifierDown = modifier;
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(0, _copy.Sends);
        Assert.Equal(1, _diagnostics.CountOf(reason));
        AssertContent(before);
        Assert.Equal(0, _clipboard.Writes);
    }

    [Fact]
    public async Task AClipboardLockedPastTheDeadline_CopiesNothing_AtTheDeadline()
    {
        (uint, byte[])[] before = _clipboard.Content;
        _clipboard.LockFor(TimeSpan.FromSeconds(1));
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        long start = Stopwatch.GetTimestamp();
        string? copied = await _bridge.CopySelectionAsync(_deadline);
        TimeSpan took = Stopwatch.GetElapsedTime(start);

        Assert.Null(copied);
        Assert.Equal(0, _copy.Sends);
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.Locked));
        Assert.InRange(took, _deadline - TimeSpan.FromMilliseconds(2), TimeSpan.FromSeconds(1));
        AssertContent(before);
    }

    [Fact]
    public async Task AClipboardLockedForAMoment_IsOpenedOnceItIsFree()
    {
        _clipboard.LockFor(TimeSpan.FromMilliseconds(20));
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        AssertCopied(await _bridge.CopySelectionAsync(_deadline));
    }

    [Theory]
    [InlineData(FakeClipboard.PrivateHandle)]
    [InlineData(ClipboardFormats.OwnerDisplay)]
    [InlineData(ClipboardFormats.Bitmap)]
    public async Task AFormatThatCannotBeRestored_CopiesNothing(uint format)
    {
        _clipboard.Change([.. FakeClipboard.TextHtmlAndBitmap.Where(entry => entry.Item1 != ClipboardFormats.Dib), (format, [1, 2, 3])]);
        (uint, byte[])[] before = _clipboard.Content;
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(0, _copy.Sends);
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.NotRestorable));
        AssertContent(before);
    }

    [Fact]
    public async Task OlesBookkeeping_IsSkipped_AndTheRestWrittenBack()
    {
        // What an OLE copy holds besides its content (measured in ticket 072's manual round): DataObject and Ole Private
        // Data, pointers into the owner's process, and EnterpriseDataProtectionId, a marker without data.
        _clipboard.Names[0xC009] = "DataObject";
        _clipboard.Names[0xC013] = "Ole Private Data";
        _clipboard.Names[0xC070] = "EnterpriseDataProtectionId";
        _clipboard.Change([(0xC009u, new byte[8]), .. FakeClipboard.TextHtmlAndBitmap, (0xC070u, []), (0xC013u, new byte[264])]);
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        AssertCopied(await _bridge.CopySelectionAsync(_deadline));
        AssertContent(FakeClipboard.TextHtmlAndBitmap);
    }

    [Fact]
    public async Task AnotherFormatWithoutData_CopiesNothing()
    {
        _clipboard.Names[0xC0AA] = "Embed Source";
        _clipboard.Change([.. FakeClipboard.TextHtmlAndBitmap, (0xC0AAu, [])]);
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.NotRestorable));
        Assert.Equal(0, _copy.Sends);
    }

    [Fact]
    public async Task ASynthesizedFormat_IsNotWrittenBack()
    {
        _clipboard.Change([.. FakeClipboard.TextHtmlAndBitmap, (ClipboardFormats.Bitmap, [9, 9])]);
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        AssertCopied(await _bridge.CopySelectionAsync(_deadline));
        AssertContent(FakeClipboard.TextHtmlAndBitmap);
    }

    [Fact]
    public async Task AnOwnerThatDoesNotAnswer_CopiesNothing()
    {
        _clipboard.OwnerHung = true;
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(0, _copy.Sends);
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.OwnerHung));
    }

    [Fact]
    public async Task ACopyCommandWindowsDidNotInsert_CopiesNothing()
    {
        _copy.Inserted = false;

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.CopyNotSent));
        Assert.Equal(0, _clipboard.Writes);
    }

    [Fact]
    public async Task NothingCopiedByTheDeadline_IsNoSelection_AndTheClipboardIsNotWritten()
    {
        (uint, byte[])[] before = _clipboard.Content;

        long start = Stopwatch.GetTimestamp();
        string? copied = await _bridge.CopySelectionAsync(_deadline);
        TimeSpan took = Stopwatch.GetElapsedTime(start);

        Assert.Null(copied);
        Assert.Equal(1, _copy.Sends);
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.NothingCopied));
        Assert.InRange(took, _deadline - TimeSpan.FromMilliseconds(2), TimeSpan.FromSeconds(1));
        AssertContent(before);
        Assert.Equal(0, _clipboard.Writes);
    }

    [Fact]
    public async Task ACopyThatComesAfterTheDeadline_WithinTheLateWatch_IsUndone()
    {
        (uint, byte[])[] before = _clipboard.Content;
        _copy.CopiesAfter(_deadline + TimeSpan.FromMilliseconds(200), _clipboard, Selection);

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.True(SpinWait.SpinUntil(() => _diagnostics.CountOf(ClipboardDiagnostic.LateCopyRestored) == 1, _wait), "The late copy was not undone.");

        AssertContent(before);
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.NothingCopied));
    }

    [Fact]
    public async Task WhileALateCopyIsWatchedFor_AnotherCopyIsRefusedAtOnce_AndOnceTheWatchEnds_ItRuns()
    {
        Assert.Null(await _bridge.CopySelectionAsync(_deadline));

        long start = Stopwatch.GetTimestamp();
        string? whileWatching = await _bridge.CopySelectionAsync(_deadline);
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        Assert.True(SpinWait.SpinUntil(() => !_bridge.IsAtWork, _wait), "The late watch did not end.");
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        Assert.Null(whileWatching);
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.Busy));
        Assert.True(took < TimeSpan.FromMilliseconds(20), $"Refused after {took.TotalMilliseconds:F1} ms.");
        AssertCopied(await _bridge.CopySelectionAsync(_deadline));
    }

    [Fact]
    public async Task ACopyWithoutText_IsNoSelection_AndTheClipboardIsWrittenBack()
    {
        (uint, byte[])[] before = _clipboard.Content;
        _copy.Delay = TimeSpan.FromMilliseconds(5);
        _copy.OnCopy = () => _clipboard.Change((ClipboardFormats.Dib, [1, 2, 3, 4]));

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(1, _diagnostics.CountOf(ClipboardDiagnostic.NoText));
        AssertContent(before);
    }

    [Fact]
    public async Task AClipboardLockedRightAfterTheCopy_IsRestoredOnceItIsFree()
    {
        (uint, byte[])[] before = _clipboard.Content;
        _copy.Delay = TimeSpan.FromMilliseconds(5);
        _copy.OnCopy = () =>
        {
            // Locked first: the bridge must not open the clipboard between the change and the lock.
            _clipboard.LockFor(TimeSpan.FromMilliseconds(150));
            _clipboard.Change((FakeClipboard.Text, FakeClipboard.TextBytes(Selection)));
        };

        string? copied = await _bridge.CopySelectionAsync(_deadline);

        Assert.True(copied is null or Selection, "The copy gave other text.");
        AssertContent(before);
        Assert.Equal(0, _diagnostics.CountOf(ClipboardDiagnostic.RestoreFailed));
    }

    [Fact]
    public async Task AClipboardThatStaysLockedAfterTheCopy_IsCountedAsNotRestored()
    {
        _copy.Delay = TimeSpan.FromMilliseconds(5);
        _copy.OnCopy = () =>
        {
            // Locked first: the bridge must not open the clipboard between the change and the lock.
            _clipboard.LockFor(TimeSpan.FromSeconds(3));
            _clipboard.Change((FakeClipboard.Text, FakeClipboard.TextBytes(Selection)));
        };

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.True(SpinWait.SpinUntil(() => _diagnostics.CountOf(ClipboardDiagnostic.RestoreFailed) == 1, _wait), "The failed restore was not counted.");
    }

    [Fact]
    public async Task AFaultyClipboard_IsNoSelection_NeverAnException_AndTheNextCopyStillRuns()
    {
        _clipboard.Faulty = true;
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(0, _copy.Sends);

        _clipboard.Faulty = false;
        AssertCopied(await _bridge.CopySelectionAsync(_deadline));
    }

    [Fact]
    public async Task TheClipboardsContent_NeverReachesTheDiagnostics()
    {
        // Every way through the bridge, with the selection and the user's text as sentinels: the sink takes enums and
        // durations only (ADR-0011), so what it holds must be the bridge's own events and metric.
        _copy.CopiesAfter(TimeSpan.FromMilliseconds(5), _clipboard, Selection);
        _ = await _bridge.CopySelectionAsync(_deadline);
        _copy.OnCopy = () => _clipboard.Change((ClipboardFormats.Dib, [1]));
        _ = await _bridge.CopySelectionAsync(_deadline);
        _copy.ModifierDown = true;
        _ = await _bridge.CopySelectionAsync(_deadline);

        Assert.All(_diagnostics.CountedEvents, counted => Assert.IsType<ClipboardDiagnostic>(counted));
        Assert.All(_diagnostics.RecordedMetrics, metric => Assert.IsType<ClipboardMetric>(metric));
        Assert.DoesNotContain("ghbdtn", new ClipboardSnapshot([new SavedFormat(FakeClipboard.Text, FakeClipboard.TextBytes(Selection), 0)]).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("ghbdtn", new SavedFormat(FakeClipboard.Text, FakeClipboard.TextBytes(Selection), 0).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoTime_IsNoSelection_WithoutACopy_AndANegativeTimeThrows()
    {
        Assert.Null(await _bridge.CopySelectionAsync(TimeSpan.Zero));
        Assert.Equal(0, _copy.Sends);
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _bridge.CopySelectionAsync(TimeSpan.FromMilliseconds(-1)));
    }

    [Fact]
    public async Task AfterTheBridgeIsDisposed_NothingIsCopied()
    {
        _bridge.Dispose();

        Assert.Null(await _bridge.CopySelectionAsync(_deadline));
        Assert.Equal(0, _copy.Sends);
    }

    public void Dispose()
    {
        _bridge.Dispose();
        _copy.Dispose();
        _pauses.Dispose();
    }

    /// <summary>
    /// Asserts that <paramref name="copied"/> is the selection; a failure says, content-free, what the bridge counted, when
    /// the application's copy ran after the copy command, how busy the thread pool was and what paused the process (ticket 008).
    /// </summary>
    private void AssertCopied(string? copied)
    {
        if (copied == Selection)
        {
            return;
        }

        long sentAt = _copy.SentAt;
        long copiedAt = _copy.CopiedAt;
        string copy = sentAt == 0 ? "no copy command was sent"
            : copiedAt == 0 ? $"the application had not copied {Stopwatch.GetElapsedTime(sentAt).TotalMilliseconds:F1} ms after the copy command (asked after {_copy.Delay.TotalMilliseconds} ms)"
            : $"the application copied {Stopwatch.GetElapsedTime(sentAt, copiedAt).TotalMilliseconds:F1} ms after the copy command (asked after {_copy.Delay.TotalMilliseconds} ms)";
        string counted = string.Join(", ", Enum.GetValues<ClipboardDiagnostic>().Where(e => _diagnostics.CountOf(e) > 0).Select(e => $"{e} {_diagnostics.CountOf(e)}"));
        Assert.Fail(
            $"Expected the selection, got {(copied is null ? "none" : "other text")}: {copy}; the bridge counted [{counted}]; "
            + $"thread pool: {ThreadPool.ThreadCount} threads, {ThreadPool.PendingWorkItemCount} work items pending; the process {_pauses}.");
    }

    private void AssertContent((uint, byte[])[] expected)
    {
        (uint Format, byte[] Bytes)[] actual = _clipboard.Content;
        Assert.Equal(expected.Select(entry => entry.Item1), actual.Select(entry => entry.Format));
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Item2, actual[i].Bytes);
        }
    }
}
