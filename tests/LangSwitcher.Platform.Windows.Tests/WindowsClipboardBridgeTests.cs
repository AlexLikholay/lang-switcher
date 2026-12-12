using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The clipboard bridge against test windows and the real clipboard (ticket 072): Ctrl+Insert copies an Edit's or a RichEdit's
/// selection, and the clipboard holding text, HTML and a bitmap is the same byte for byte afterwards; a clipboard another
/// process keeps open copies nothing, with no exception. The user's clipboard is saved before each test and written back
/// after it. The windows take the foreground and the bridge types: run in an unlocked session and keep hands off the
/// keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsClipboardBridgeTests(ITestOutputHelper output)
{
    /// <summary>The engine's clipboard budget (ticket 029).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(100);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheSelection_IsCopied_AndTheClipboardWithTextHtmlAndABitmap_IsRestoredByteForByte(bool richEdit)
    {
        using IDisposable users = TestClipboard.KeepTheUsersClipboard();
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.RichEdit : TestEdit.SingleLine);
        window.SetEditText("привет ghbdtn vbh");
        window.SelectEditText(7, 10);
        await CopyOnceUnmeasured();
        TestClipboard.Set(TestClipboard.TextHtmlAndBitmap);
        uint[] formatsBefore = TestClipboard.Formats();
        // Only formats in global memory are read as bytes: CF_BITMAP's handle is a GDI object, which GlobalLock would corrupt.
        uint[] inGlobalMemory = [.. formatsBefore.Where(format => ClipboardFormats.KindOf(format, formatsBefore, TestClipboard.Name(format)) == ClipboardFormatKind.Bytes)];
        Dictionary<uint, byte[]?> bytesBefore = inGlobalMemory.ToDictionary(format => format, TestClipboard.Read);
        var diagnostics = new RecordingDiagnosticsSink();
        using var bridge = new WindowsClipboardBridge(diagnostics);
        using var watch = new ClipboardWatch(window);
        using var pauses = new ProcessPauses();

        string? copied = await bridge.CopySelectionAsync(_deadline);

        TimeSpan[] copies = diagnostics.DurationsOf(ClipboardMetric.Copy);
        if (copies.Length != 1)
        {
            // Ticket 008: what the bridge counted, a late copy's watch included, and what the clipboard did meanwhile.
            bool watchEnded = SpinWait.SpinUntil(() => !bridge.IsAtWork, TimeSpan.FromSeconds(5));
            string counted = string.Join(", ", Enum.GetValues<ClipboardDiagnostic>().Where(e => diagnostics.CountOf(e) > 0).Select(e => $"{e} {diagnostics.CountOf(e)}"));
            Assert.Fail($"{copies.Length} copies within the deadline, {(copied is null ? "no selection" : "a selection")}; the bridge counted [{counted}] (its work ended within 5 s: {watchEnded}). {watch.Describe()} The process {pauses}.");
        }

        TimeSpan copy = copies[0];
        output.WriteLine($"The copy reached the clipboard {copy.TotalMilliseconds:F2} ms after Ctrl+Insert.");
        Assert.Equal("ghbdtn vbh", copied);
        // The formats Windows synthesized before are written back as they read: the same formats, maybe in another order.
        Assert.Equal(formatsBefore.Order(), TestClipboard.Formats().Order());
        foreach ((uint format, byte[] bytes) in TestClipboard.TextHtmlAndBitmap)
        {
            Assert.Equal(bytes, TestClipboard.Read(format));
        }

        foreach (uint format in inGlobalMemory)
        {
            Assert.Equal(bytesBefore[format], TestClipboard.Read(format));
        }

        Assert.Equal("привет ghbdtn vbh", window.EditText);
    }

    /// <summary>
    /// Copies the window's selection once, unmeasured, before the copy a test measures (ticket 008): the RichEdit's own
    /// copy (OLE) reached the clipboard 110–314 ms after Ctrl+Insert in 1–3 runs of 100, with the test process not paused
    /// (no collection, no gap over 27 ms between a watcher's wake-ups), 1–3 ms otherwise; the measured copy is the second
    /// of the window. The first copy of an application after the product starts is noted for tickets 075 and 100.
    /// </summary>
    private static async Task CopyOnceUnmeasured()
    {
        using var bridge = new WindowsClipboardBridge(new RecordingDiagnosticsSink());
        _ = await bridge.CopySelectionAsync(TimeSpan.FromSeconds(1));
        Assert.True(SpinWait.SpinUntil(() => !bridge.IsAtWork, TimeSpan.FromSeconds(5)), "The unmeasured copy did not end.");
    }

    [Fact]
    public async Task NothingSelected_CopiesNothing_AndLeavesTheClipboardAsItWas()
    {
        using IDisposable users = TestClipboard.KeepTheUsersClipboard();
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        window.SetEditText("привет");
        TestClipboard.Set(TestClipboard.TextHtmlAndBitmap);
        uint sequence = TestClipboard.SequenceNumber();
        var diagnostics = new RecordingDiagnosticsSink();
        using var bridge = new WindowsClipboardBridge(diagnostics);

        Assert.Null(await bridge.CopySelectionAsync(_deadline));
        Assert.True(SpinWait.SpinUntil(() => !bridge.IsAtWork, TimeSpan.FromSeconds(5)), "The late watch did not end.");

        Assert.Equal(1, diagnostics.CountOf(ClipboardDiagnostic.NothingCopied));
        Assert.Equal(sequence, TestClipboard.SequenceNumber());
    }

    [Fact]
    public async Task AClipboardAnotherProcessKeepsOpen_CopiesNothing_WithoutAnException()
    {
        using IDisposable users = TestClipboard.KeepTheUsersClipboard();
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        window.SetEditText("привет ghbdtn");
        window.SelectEditText(7, 6);
        TestClipboard.Set(TestClipboard.TextHtmlAndBitmap);
        uint sequence = TestClipboard.SequenceNumber();
        var diagnostics = new RecordingDiagnosticsSink();
        using var bridge = new WindowsClipboardBridge(diagnostics);

        string? copied;
        TimeSpan took;
        using (new ClipboardLockingProcess(TimeSpan.FromSeconds(2)))
        {
            long start = Stopwatch.GetTimestamp();
            copied = await bridge.CopySelectionAsync(_deadline);
            took = Stopwatch.GetElapsedTime(start);
        }

        output.WriteLine($"No copy after {took.TotalMilliseconds:F1} ms.");
        Assert.Null(copied);
        Assert.Equal(1, diagnostics.CountOf(ClipboardDiagnostic.Locked));
        Assert.Equal(sequence, TestClipboard.SequenceNumber());
        Assert.Equal(TestClipboard.TextHtmlAndBitmap[0].Bytes, TestClipboard.Read(ClipboardFormats.UnicodeText));
    }
}
