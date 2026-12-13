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
        string? selected = await test.ReadTimed();
        window.SelectEditText(3, 0);
        string? none = await test.ReadTimed();
        window.SelectEditText(0, 6);
        string? another = await test.ReadTimed();

        test.AssertEqual("руддщ цщкдв", selected);
        test.AssertEqual(null, none);
        test.AssertEqual("привет", another);
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.NothingSelected));
    }

    [Fact]
    public async Task ASelectionOverLines_KeepsItsLineBreaks()
    {
        using TestWindow window = TestWindow.Open(TestEdit.MultiLine);
        window.SetEditText("ghbdtn\r\nvbh");
        using var test = new ReaderUnderTest(window);

        window.SelectEditText(0, 11);

        test.AssertEqual("ghbdtn\r\nvbh", await test.ReadTimed());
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

    /// <summary>
    /// The product's provider and reader, once the window's Edit control is classified with a readable selection. A
    /// failure says what the provider did (ticket 009): each read's time and whether the UIA thread was at work when it
    /// was asked, the selection and focus diagnostics, the UIA reads, the window thread's answers and the process's pauses.
    /// Content-free: the test's own strings are not shown.
    /// </summary>
    private sealed class ReaderUnderTest : IDisposable
    {
        private readonly long _start = Stopwatch.GetTimestamp();
        private readonly ConcurrentQueue<string> _reads = new();
        private readonly ConcurrentQueue<string> _asked = new();
        private readonly WindowThreadPing _ping;
        private readonly ProcessPauses _pauses = new();

        internal ReaderUnderTest(TestWindow window)
        {
            _ping = new WindowThreadPing(window.Handle, _start);
            UiaReadWarmUp.Selection(window);
            Provider = new WindowsFocusContextProvider(
                Diagnostics, new Win32FocusReader(), () => new TimedUiaReader(_reads, _start), FocusTimings.Default, hookWinEvents: true);
            Reader = new WindowsSelectionReader(Provider);
            try
            {
                FocusClassificationWait.UntilReadable(
                    Provider, Diagnostics, window, snapshot => snapshot.CanReadSelection, "with a readable selection", _reads, () => $"{_ping}; process pauses {_pauses}");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal RecordingDiagnosticsSink Diagnostics { get; } = new();

        internal WindowsFocusContextProvider Provider { get; }

        internal WindowsSelectionReader Reader { get; }

        /// <summary>Reads the selection within the engine's budget and notes when, how long it took and whether the UIA thread was at work.</summary>
        internal async Task<string?> ReadTimed()
        {
            double askedAtMs = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            bool atWork = Provider.IsUiaThreadAtWork;
            long started = Stopwatch.GetTimestamp();
            string? selection = await Reader.GetSelectionAsync(_deadline);
            _asked.Enqueue($"asked at {askedAtMs:F1} ms (UIA thread at work: {atWork}), {(selection is null ? "none" : $"{selection.Length} characters")} after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} ms");
            return selection;
        }

        /// <summary>Asserts a read's result; a failure says what the provider did meanwhile.</summary>
        internal void AssertEqual(string? expected, string? actual)
        {
            if (string.Equals(expected, actual, StringComparison.Ordinal))
            {
                return;
            }

            static string Counts<TEvent>(RecordingDiagnosticsSink sink)
                where TEvent : struct, Enum =>
                string.Join(", ", Enum.GetValues<TEvent>().Where(e => sink.CountOf(e) > 0).Select(e => $"{e} {sink.CountOf(e)}"));
            bool readEnded = SpinWait.SpinUntil(() => !Provider.IsUiaThreadAtWork, TimeSpan.FromSeconds(2));
            Assert.Fail(
                $"Expected {(expected is null ? "none" : $"{expected.Length} characters")}, got {(actual is null ? "none" : $"{actual.Length} characters")}"
                + $"{(expected is not null && actual is not null ? " that differ" : string.Empty)}. UIA thread free within 2 s: {readEnded}. "
                + $"Times from the provider's start. Reads asked: [{string.Join("; ", _asked)}]. Selection diagnostics: [{Counts<SelectionDiagnostic>(Diagnostics)}]. "
                + $"Focus diagnostics: [{Counts<FocusDiagnostic>(Diagnostics)}]. UIA reads: [{string.Join("; ", _reads)}]. Meanwhile {_ping}; process pauses {_pauses}; {MachineActivity.Recent(TimeSpan.FromSeconds(10))}.");
        }

        public void Dispose()
        {
            Provider.Dispose();
            _ping.Dispose();
            _pauses.Dispose();
        }
    }
}
