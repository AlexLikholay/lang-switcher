using System.Collections.Concurrent;
using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The selection reader against test windows through real UI Automation (ticket 072): the selection of an Edit control
/// (read through UIA's Win32 proxy) and of a RichEdit control (its own provider), exactly, line breaks included; none when
/// nothing is selected, also after the application changed the selection. The windows take the foreground: run in an
/// unlocked session and keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsSelectionReaderTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>The engine's selection budget (ticket 029).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(30);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheSelection_IsReadExactly_AndNoneOnceNothingIsSelected(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.RichEdit : TestEdit.SingleLine);
        window.SetEditText("привет руддщ цщкдв!");
        using var test = new ReaderUnderTest(window);

        window.SelectEditText(7, 11);
        string? selected = await test.Reader.GetSelectionAsync(_deadline);
        window.SelectEditText(3, 0);
        string? none = await test.Reader.GetSelectionAsync(_deadline);
        window.SelectEditText(0, 6);
        string? another = await test.Reader.GetSelectionAsync(_deadline);

        Assert.Equal("руддщ цщкдв", selected);
        Assert.Null(none);
        Assert.Equal("привет", another);
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.NothingSelected));
    }

    [Fact]
    public async Task ASelectionOverLines_KeepsItsLineBreaks()
    {
        using TestWindow window = TestWindow.Open(TestEdit.MultiLine);
        window.SetEditText("ghbdtn\r\nvbh");
        using var test = new ReaderUnderTest(window);

        window.SelectEditText(0, 11);

        Assert.Equal("ghbdtn\r\nvbh", await test.Reader.GetSelectionAsync(_deadline));
    }

    [Fact]
    public async Task AWindowWithoutUiaSupport_HasNoSelection()
    {
        using TestWindow window = TestWindow.Open();
        var diagnostics = new RecordingDiagnosticsSink();
        using var provider = new WindowsFocusContextProvider(diagnostics);
        Assert.True(
            SpinWait.SpinUntil(() => provider.Current.Id.Value.StartsWith(WindowIdOf(window.Handle).Value + "/", StringComparison.Ordinal), _timeout),
            $"The window's element was not classified; the current snapshot is {provider.Current}.");

        Assert.Null(await new WindowsSelectionReader(provider).GetSelectionAsync(_deadline));
        Assert.Equal(1, diagnostics.CountOf(SelectionDiagnostic.NotReadable));
    }

    private static Abstractions.FocusContextId WindowIdOf(nint window) =>
        FocusClassification.FromWindow(new Win32Focus(window, window, FocusWindowKind.Other, HasPasswordStyle: false, "x.exe", IsElevated: false)).Id;

    /// <summary>The product's provider and reader, once the window's Edit control is classified with a readable selection.</summary>
    private sealed class ReaderUnderTest : IDisposable
    {
        internal ReaderUnderTest(TestWindow window)
        {
            UiaReadWarmUp.Selection(window);
            var reads = new ConcurrentQueue<string>();
            long start = Stopwatch.GetTimestamp();
            Provider = new WindowsFocusContextProvider(
                Diagnostics, new Win32FocusReader(), () => new TimedUiaReader(reads, start), FocusTimings.Default, hookWinEvents: true);
            Reader = new WindowsSelectionReader(Provider);
            try
            {
                FocusClassificationWait.UntilReadable(Provider, Diagnostics, window, snapshot => snapshot.CanReadSelection, "with a readable selection", reads);
            }
            catch
            {
                Provider.Dispose();
                throw;
            }
        }

        internal RecordingDiagnosticsSink Diagnostics { get; } = new();

        internal WindowsFocusContextProvider Provider { get; }

        internal WindowsSelectionReader Reader { get; }

        public void Dispose() => Provider.Dispose();
    }
}
