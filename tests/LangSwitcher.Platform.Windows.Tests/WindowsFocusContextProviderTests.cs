using System.Collections.Concurrent;
using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The focus context provider against test windows (ticket 070): the password status of Edit controls with and without
/// <c>ES_PASSWORD</c> and of a window without UIA support, a window whose UIA provider hangs, and the identities of two
/// windows. The windows take the foreground: run in an unlocked session and keep hands off the keyboard and mouse
/// (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsFocusContextProviderTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>The provider's deadline for a focus UIA does not classify (ADR-0032).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(50);

    /// <summary>How long after the deadline the snapshot may come: the timer and a thread's wake-up.</summary>
    private static readonly TimeSpan _lateAfterTheDeadline = TimeSpan.FromMilliseconds(15);

    /// <summary>How long the hanging window's thread blocks.</summary>
    private static readonly TimeSpan _hang = TimeSpan.FromSeconds(5);

    /// <summary>F24: no application reacts to it.</summary>
    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);

    /// <summary>The image file name of the test process, which owns every test window.</summary>
    private static readonly string _testProcess = Path.GetFileName(Environment.ProcessPath!);

    [Fact]
    public void AnEditWithPasswordStyle_IsAPasswordField()
    {
        using TestWindow window = TestWindow.Open(TestEdit.Password);
        using var test = new ProviderUnderTest(output);

        FocusSnapshot snapshot = test.WaitFor(snapshot => IsOf(snapshot, window.EditHandle) && snapshot.PasswordStatus == PasswordStatus.Password);

        Assert.Equal(_testProcess, snapshot.ProcessName, ignoreCase: true);
        Assert.False(snapshot.IsElevated);
        Assert.Equal(snapshot, test.Provider.Current);
    }

    [Fact]
    public void APlainEdit_IsNotPassword_AndItsTextAndSelectionCanBeRead()
    {
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        using var test = new ProviderUnderTest(output);

        FocusSnapshot snapshot = test.WaitFor(snapshot => IsOf(snapshot, window.EditHandle) && snapshot.CanReadText);

        Assert.Equal(PasswordStatus.NotPassword, snapshot.PasswordStatus);
        Assert.True(snapshot.CanReadSelection);
        Assert.Equal(_testProcess, snapshot.ProcessName, ignoreCase: true);
        Assert.False(snapshot.IsElevated);
        Assert.Equal(0, test.Diagnostics.CountOf(FocusDiagnostic.UiaUnavailable));
        Assert.Equal(0, test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed));
    }

    [Fact]
    public void AWindowWithoutUiaSupport_IsUnknown_WithoutCapabilities()
    {
        using TestWindow window = TestWindow.Open();
        using var test = new ProviderUnderTest(output);

        // The element UIA names for the window (its client area): classified, not the snapshot from Win32 alone.
        FocusSnapshot snapshot = test.WaitFor(snapshot => IsOf(snapshot, window.Handle) && snapshot.Id != WindowIdOf(window.Handle));

        Assert.Equal(PasswordStatus.Unknown, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
        Assert.Equal(_testProcess, snapshot.ProcessName, ignoreCase: true);
    }

    [Fact]
    public void AFocusChangeBetweenTwoWindows_GivesTwoSnapshotsWithDifferentIds()
    {
        using TestWindow first = TestWindow.Open(TestEdit.SingleLine);
        using var test = new ProviderUnderTest(output);
        FocusSnapshot inFirst = test.WaitFor(snapshot => IsOf(snapshot, first.EditHandle) && snapshot.CanReadText);

        using TestWindow second = TestWindow.Open(TestEdit.SingleLine);
        FocusSnapshot inSecond = test.WaitFor(snapshot => IsOf(snapshot, second.EditHandle) && snapshot.CanReadText);

        Assert.NotEqual(default, inFirst.Id);
        Assert.NotEqual(default, inSecond.Id);
        Assert.NotEqual(inFirst.Id, inSecond.Id);
        first.EnsureForeground();
        Assert.Equal(inFirst, test.WaitFor(snapshot => IsOf(snapshot, first.EditHandle) && snapshot.CanReadText));
    }

    /// <summary>
    /// A window whose UIA provider hangs for 5 s (its thread blocks once it has the focus): the default snapshot is
    /// published at once, and the one from Win32 alone (<c>Unknown</c>, no capabilities) at the provider's 50 ms deadline
    /// (ADR-0032). While it still hangs nothing waits on it: <see cref="IFocusContextProvider.Current"/> answers at once,
    /// the UIA read ends by UIA's own timeout, and the keyboard hook reports a key at once. How soon is asserted on a
    /// machine of its own and reported on the CI runner (RISKS R22).
    /// </summary>
    [Fact]
    public async Task AHangingUiaProvider_GetsAnUnknownSnapshotAtTheDeadline_AndBlocksNothing()
    {
        using TestWindow hanging = TestWindow.Open();
        using TestWindow other = TestWindow.Open(TestEdit.SingleLine);
        using var test = new ProviderUnderTest(output);
        _ = test.WaitFor(snapshot => IsOf(snapshot, other.EditHandle) && snapshot.CanReadText);
        using WindowsKeyboardSource keyboard = new(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true));
        await using var keys = new InputEventReader(keyboard);

        long changedAt = Stopwatch.GetTimestamp();
        hanging.TakeForegroundAndHang(_hang);

        // While the test window takes the foreground its thread shares its input with the previous foreground thread, so
        // the foreground event may see that window's focus; the focus event that follows is a change of its own.
        (FocusSnapshot unclassified, long unclassifiedAt) = test.NextTimed();
        (FocusSnapshot fromWin32, long fromWin32At, long lastUnclassifiedAt) = test.WaitForTimed(snapshot => IsOf(snapshot, hanging.Handle));
        TimeSpan untilUnclassified = Stopwatch.GetElapsedTime(changedAt, unclassifiedAt);
        TimeSpan untilDeadline = Stopwatch.GetElapsedTime(lastUnclassifiedAt == 0 ? unclassifiedAt : lastUnclassifiedAt, fromWin32At);
        output.WriteLine($"Default snapshot {untilUnclassified.TotalMilliseconds:F2} ms after the focus change; the one from Win32 alone {untilDeadline.TotalMilliseconds:F2} ms after the last default one.");
        Assert.Equal(default, unclassified);
        Assert.Equal(WindowIdOf(hanging.Handle), fromWin32.Id);
        Assert.Equal(PasswordStatus.Unknown, fromWin32.PasswordStatus);
        Assert.False(fromWin32.CanReadText);
        Assert.False(fromWin32.CanReadSelection);
        Assert.Equal(_testProcess, fromWin32.ProcessName, ignoreCase: true);
        // The provider's deadline and UIA's own 50 ms timeout end at about the same time: whichever comes first publishes
        // this snapshot, and the other finds it published (on the CI runner the failed read came first once; decision of
        // 2026-12-10).
        int deadlines = test.Diagnostics.CountOf(FocusDiagnostic.DeadlinePassed);
        int failedReads = test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed);
        output.WriteLine($"Published by the deadline: {deadlines == 1}; UIA's failed reads by then: {failedReads}.");
        Assert.True(deadlines == 1 || failedReads >= 1, "Neither the deadline nor UIA's timeout published the snapshot.");
        AssertOnTime(untilUnclassified, _deadline);
        AssertOnTime(untilDeadline, _deadline + _lateAfterTheDeadline);

        long readAt = Stopwatch.GetTimestamp();
        Assert.Equal(fromWin32, test.Provider.Current);
        TimeSpan currentTook = Stopwatch.GetElapsedTime(readAt);
        // A failed read is read again for up to 500 ms (each failure counted), so the window may have failed more than once.
        if (!SpinWait.SpinUntil(() => test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed) >= 1, TimeSpan.FromSeconds(1)))
        {
            // Ticket 009: when did the read end, if it did, against the hang's end; and what the UIA thread read meanwhile.
            bool atWork = test.Provider.IsUiaThreadAtWork;
            bool ended = SpinWait.SpinUntil(() => test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed) >= 1 || !test.Provider.IsUiaThreadAtWork, _hang + TimeSpan.FromSeconds(1));
            Assert.Fail(
                $"UIA's read did not end by its timeout while the window hung. UIA thread at work then: {atWork}; read ended "
                + $"{(ended ? $"{Stopwatch.GetElapsedTime(changedAt).TotalMilliseconds:F0} ms after the focus change (the hang lasts {_hang.TotalMilliseconds} ms)" : "not even after the hang")}; "
                + $"failed reads {test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed)}; UIA reads (from the focus change at {test.SinceStartMs(changedAt):F1} ms): [{test.Reads}]; {MachineActivity.Recent(TimeSpan.FromSeconds(10))}.");
        }

        TimeSpan untilReadFailed = Stopwatch.GetElapsedTime(changedAt);
        long sentAt = Stopwatch.GetTimestamp();
        TestInput.Send(hanging, TestKey.Tap(_f24));
        _ = await keys.ReadUntilAsync(IsF24Release, _timeout);
        TimeSpan keyTook = Stopwatch.GetElapsedTime(sentAt);
        TimeSpan checkedWithin = Stopwatch.GetElapsedTime(changedAt);
        output.WriteLine(
            $"While it hung: Current answered in {currentTook.TotalMilliseconds:F3} ms, the UIA read had failed {untilReadFailed.TotalMilliseconds:F1} ms "
            + $"after the change, the hook reported a key in {keyTook.TotalMilliseconds:F2} ms; all within {checkedWithin.TotalMilliseconds:F0} ms of the change.");
        Assert.True(checkedWithin < _hang, "The checks ran after the hang had ended.");
        Assert.Equal(fromWin32, test.Provider.Current);
        AssertOnTime(currentTook, TimeSpan.FromMilliseconds(5));
        AssertOnTime(keyTook, TimeSpan.FromMilliseconds(100));
    }

    /// <summary>Whether the snapshot is of the window: its own, or of an element in it.</summary>
    private static bool IsOf(FocusSnapshot snapshot, nint window)
    {
        string id = WindowIdOf(window).Value;
        return snapshot.Id.Value == id || snapshot.Id.Value.StartsWith(id + "/", StringComparison.Ordinal);
    }

    private static bool IsF24Release(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: { Direction: KeyDirection.Up } keystroke } && keystroke.Code == _f24;

    private static FocusContextId WindowIdOf(nint window) =>
        FocusClassification.FromWindow(new Win32Focus(window, window, FocusWindowKind.Other, HasPasswordStyle: false, "x.exe", IsElevated: false)).Id;

    private static bool OnTheCiRunner => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    private void AssertOnTime(TimeSpan took, TimeSpan latest)
    {
        if (OnTheCiRunner)
        {
            output.WriteLine($"At most {latest.TotalMilliseconds} ms: {(took <= latest ? "met" : "missed")}; reported, not asserted, on the CI runner (RISKS R22).");
        }
        else
        {
            Assert.True(took <= latest, $"Took {took.TotalMilliseconds:F1} ms, more than {latest.TotalMilliseconds} ms.");
        }
    }

    /// <summary>The product's provider with what it publishes recorded.</summary>
    private sealed class ProviderUnderTest : IDisposable
    {
        private readonly BlockingCollection<(FocusSnapshot Snapshot, long At)> _published = [];

        private readonly ITestOutputHelper _output;

        /// <summary>The product's UIA reads, timed, with no call of the test's own among them (ticket 009).</summary>
        private readonly ConcurrentQueue<string> _reads = new();
        private readonly long _start = Stopwatch.GetTimestamp();

        internal ProviderUnderTest(ITestOutputHelper output)
        {
            _output = output;
            Provider = new WindowsFocusContextProvider(
                Diagnostics, new Win32FocusReader(), () => new TimedUiaReader(_reads, _start, probes: false), FocusTimings.Default, hookWinEvents: true);
            Provider.Changed += (_, snapshot) => _published.Add((snapshot, Stopwatch.GetTimestamp()));

            // The first classification may be published before the handler was added: start from the current snapshot,
            // as the engine does (ticket 021). A snapshot published meanwhile comes twice, which no test minds.
            if (Provider.Current is var current && current != default)
            {
                _published.Add((current, Stopwatch.GetTimestamp()));
            }
        }

        internal RecordingDiagnosticsSink Diagnostics { get; } = new();

        internal WindowsFocusContextProvider Provider { get; }

        /// <summary>The UIA reads so far, content-free, times from the provider's creation.</summary>
        internal string Reads => string.Join("; ", _reads);

        /// <summary>A <see cref="Stopwatch"/> timestamp in milliseconds from the provider's creation.</summary>
        internal double SinceStartMs(long at) => Stopwatch.GetElapsedTime(_start, at).TotalMilliseconds;

        internal (FocusSnapshot Snapshot, long At) NextTimed()
        {
            (FocusSnapshot Snapshot, long At) next = _published.TryTake(out (FocusSnapshot, long) taken, _timeout)
                ? taken
                : throw new TimeoutException("No snapshot was published.");
            _output.WriteLine($"Published: {next.Snapshot}");
            return next;
        }

        /// <summary>The next snapshot published that matches; the ones before it are passed over.</summary>
        internal FocusSnapshot WaitFor(Func<FocusSnapshot, bool> matches) => WaitForTimed(matches).Snapshot;

        /// <summary>The next snapshot published that matches, when it came, and when the last default snapshot before it came.</summary>
        internal (FocusSnapshot Snapshot, long At, long LastUnclassifiedAt) WaitForTimed(Func<FocusSnapshot, bool> matches)
        {
            long lastUnclassifiedAt = 0;
            long until = Stopwatch.GetTimestamp() + (long)(_timeout.TotalSeconds * Stopwatch.Frequency);
            while (Stopwatch.GetTimestamp() < until)
            {
                if (_published.TryTake(out (FocusSnapshot Snapshot, long At) next, TimeSpan.FromMilliseconds(100)))
                {
                    _output.WriteLine($"Published: {next.Snapshot}");
                    if (matches(next.Snapshot))
                    {
                        return (next.Snapshot, next.At, lastUnclassifiedAt);
                    }

                    if (next.Snapshot == default)
                    {
                        lastUnclassifiedAt = next.At;
                    }
                }
            }

            throw new TimeoutException(
                $"No matching snapshot was published; the current one is {Provider.Current}. Failed reads "
                + $"{Diagnostics.CountOf(FocusDiagnostic.ReadFailed)}, deadlines passed {Diagnostics.CountOf(FocusDiagnostic.DeadlinePassed)}, "
                + $"UIA unavailable {Diagnostics.CountOf(FocusDiagnostic.UiaUnavailable)}.");
        }

        public void Dispose()
        {
            Provider.Dispose();
            _published.Dispose();
        }
    }
}
