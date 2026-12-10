using System.Collections.Concurrent;
using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// When the focus context provider publishes what (ticket 070), with fake Win32 and UIA readers and no WinEvent hook: the
/// default snapshot at once on a focus change, the classified one when UIA answers, the one from Win32 alone at the
/// provider's 50 ms deadline (ADR-0032); a late answer for a focus that moved on dropped; an element without the
/// keyboard focus read again (spike 016). Run with nothing else (timing bounds).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class FocusSchedulingTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private static readonly FocusTimings _timings = FocusTimings.Default;

    /// <summary>How long after the deadline the snapshot from Win32 alone may come: the timer and a thread's wake-up.</summary>
    private static readonly TimeSpan _lateAfterTheDeadline = TimeSpan.FromMilliseconds(15);

    private static readonly Win32Focus _a = new(0x100, 0x101, FocusWindowKind.Other, HasPasswordStyle: false, "a.exe", IsElevated: false);
    private static readonly Win32Focus _b = new(0x200, 0x201, FocusWindowKind.Other, HasPasswordStyle: false, "b.exe", IsElevated: false);

    private static readonly FocusedElement _fieldA = Field(1);
    private static readonly FocusedElement _fieldB = Field(2);

    [Fact]
    public void AtStart_TheFocusIsClassified()
    {
        using var test = new Harness(_a);
        test.Reader.Answer(_fieldA);

        test.Start();

        Assert.True(test.WaitUntilCurrentIs(FocusClassification.FromElement(_a, _fieldA)));
        Assert.Equal(1, test.Reader.Reads);
    }

    [Fact]
    public void AFocusChange_PublishesTheDefaultSnapshotAtOnce_ThenTheClassifiedOne()
    {
        using var test = Harness.Started(_a, _fieldA);
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
        test.AssertNothingMore();
    }

    [Fact]
    public void AReaderThatHangs_TheSnapshotFromWin32AloneIsPublishedAtTheDeadline()
    {
        using var test = Harness.Started(_a, _fieldA);
        using Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);

        test.MoveTo(_b);

        (FocusSnapshot first, long firstAt) = test.NextTimed();
        (FocusSnapshot second, long secondAt) = test.NextTimed();
        TimeSpan between = Stopwatch.GetElapsedTime(firstAt, secondAt);
        output.WriteLine($"The snapshot from Win32 alone came {between.TotalMilliseconds:F2} ms after the default one.");
        Assert.Equal(default, first);
        Assert.Equal(FocusClassification.FromWindow(_b), second);
        Assert.Equal(PasswordStatus.Unknown, second.PasswordStatus);
        Assert.False(second.CanReadText);
        Assert.False(second.CanReadSelection);
        Assert.Equal(1, test.Diagnostics.CountOf(FocusDiagnostic.DeadlinePassed));
        Assert.True(between >= _timings.Deadline - TimeSpan.FromMilliseconds(1), $"Published after {between.TotalMilliseconds:F1} ms, before the deadline.");
        AssertOnTime(between, _timings.Deadline + _lateAfterTheDeadline);
    }

    [Fact]
    public void TheDeadline_IsCountedBeforeItsSnapshotReachesTheHandlers()
    {
        // A handler that reads the counters when it gets the snapshot sees the deadline counted (main's CI run 48532132958
        // read them a moment too early).
        using var test = Harness.Started(_a, _fieldA);
        using Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);
        int countedWhenSeen = -1;
        using var seen = new ManualResetEventSlim();
        test.Provider.Changed += (_, snapshot) =>
        {
            if (snapshot == FocusClassification.FromWindow(_b))
            {
                countedWhenSeen = test.Diagnostics.CountOf(FocusDiagnostic.DeadlinePassed);
                seen.Set();
            }
        };

        test.MoveTo(_b);

        Assert.True(seen.Wait(_timeout, TestContext.Current.CancellationToken), "The deadline's snapshot was not published.");
        Assert.Equal(1, countedWhenSeen);
    }

    [Fact]
    public void ALateAnswer_ForTheSameFocus_IsPublishedWhenItComes()
    {
        using var test = Harness.Started(_a, _fieldA);
        using Hang hang = test.Reader.Hang(TimeSpan.FromMilliseconds(150), _fieldB);

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromWindow(_b), test.Next());
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
    }

    [Fact]
    public void ALateAnswer_AfterTheFocusMovedOn_IsDropped_AndTheNewFocusIsClassifiedOnceTheReaderIsFree()
    {
        using var test = Harness.Started(_a, _fieldA);
        Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);
        test.Reader.Answer(_fieldA);
        test.MoveTo(_b);
        Assert.Equal(default, test.Next());
        hang.WaitUntilEntered();
        Assert.Equal(FocusClassification.FromWindow(_b), test.Next());

        test.MoveTo(_a);
        (FocusSnapshot whileStuck, long publishedAt) = test.NextTimed();
        long movedAt = test.LastMoveAt;
        hang.Dispose();

        TimeSpan took = Stopwatch.GetElapsedTime(movedAt, publishedAt);
        output.WriteLine($"While the reader was stuck, the focus change was published after {took.TotalMilliseconds:F2} ms.");
        Assert.Equal(default, whileStuck);
        AssertOnTime(took, TimeSpan.FromMilliseconds(20));
        List<FocusSnapshot> rest = test.Until(FocusClassification.FromElement(_a, _fieldA));
        Assert.DoesNotContain(FocusClassification.FromElement(_b, _fieldB), rest);
        Assert.Equal(1, test.Reader.ReleasedCountOf(_fieldB));
    }

    [Fact]
    public void AFocusChangeWithoutAWinEvent_IsFoundByPolling_AndCounted()
    {
        // Windows raises no foreground event when the foreground moves between threads that share their input state.
        using var test = Harness.Started(_a, _fieldA);
        test.Reader.Answer(_fieldB);

        long movedAt = Stopwatch.GetTimestamp();
        test.Win32.Focus = _b;

        (FocusSnapshot unclassified, long foundAt) = test.NextTimed();
        TimeSpan took = Stopwatch.GetElapsedTime(movedAt, foundAt);
        output.WriteLine($"Found {took.TotalMilliseconds:F1} ms after the change.");
        Assert.Equal(default, unclassified);
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
        Assert.Equal(1, test.Diagnostics.CountOf(FocusDiagnostic.ChangeFoundByPolling));
        AssertOnTime(took, _timings.PollInterval + _lateAfterTheDeadline);
    }

    [Fact]
    public void Polling_WithoutAChange_PublishesNothing()
    {
        using var test = Harness.Started(_a, _fieldA);

        Thread.Sleep(_timings.PollInterval * 3);

        test.AssertNothingMore();
        Assert.Equal(1, test.Reader.Reads);
        Assert.Equal(0, test.Diagnostics.CountOf(FocusDiagnostic.ChangeFoundByPolling));
    }

    [Fact]
    public void TheSameFocusAgain_PublishesNothing()
    {
        using var test = Harness.Started(_a, _fieldA);

        test.MoveTo(_a);

        test.AssertNothingMore();
        Assert.Equal(1, test.Reader.Reads);
    }

    [Fact]
    public void AnElementWithoutTheKeyboardFocus_IsReadAgain_UntilTheFieldHasIt()
    {
        using var test = Harness.Started(_a, _fieldA);
        FocusedElement pane = Field(3) with { ControlType = Uia.PaneControlType, HasKeyboardFocus = false, HasTextPattern = false };
        test.Reader.Answer(pane);
        test.Reader.Answer(pane);
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        List<FocusSnapshot> published = test.Until(FocusClassification.FromElement(_b, _fieldB));
        Assert.DoesNotContain(published, snapshot => snapshot.Id == FocusClassification.FromElement(_b, pane).Id);
        Assert.Equal(4, test.Reader.Reads);
    }

    [Fact]
    public void AnElementThatNeverGetsTheKeyboardFocus_IsUnknown_OnceTheRetriesEnd()
    {
        var timings = _timings with { RetryFor = TimeSpan.FromMilliseconds(120) };
        using var test = Harness.Started(_a, _fieldA, timings);
        FocusedElement pane = Field(3) with { ControlType = Uia.PaneControlType, HasKeyboardFocus = false, HasTextPattern = false };
        test.Reader.AnswerAlways(pane);

        test.MoveTo(_b);

        List<FocusSnapshot> published = test.Until(FocusClassification.FromElement(_b, pane));
        Assert.Equal(PasswordStatus.Unknown, published[^1].PasswordStatus);
        // The start's read, then reads 25 ms apart for 120 ms; a pause follows the 15.6 ms system tick, so 4 to 9 in all.
        Assert.InRange(test.Reader.Reads, 3, 12);
    }

    [Fact]
    public void AFailedRead_IsReadAgain_AndCounted()
    {
        // UIA's first query to an application costs 14–72 ms (spike 016), against its 50 ms timeouts: on a busy machine it
        // fails, and the focus would stay unclassified until the next focus change (CI run 48526633828).
        using var test = Harness.Started(_a, _fieldA);
        test.Reader.Fail();
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        _ = test.Until(FocusClassification.FromElement(_b, _fieldB));
        Assert.Equal(3, test.Reader.Reads);
        Assert.Equal(1, test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed));
    }

    [Fact]
    public void AReaderThatAlwaysFails_GivesTheSnapshotFromWin32Alone_OnceTheRetriesEnd()
    {
        var timings = _timings with { RetryFor = TimeSpan.FromMilliseconds(120) };
        using var test = Harness.Started(_a, _fieldA, timings);
        test.Reader.FailAlways();

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromWindow(_b), test.Next());
        test.AssertNothingMore();
        Assert.InRange(test.Reader.Reads, 3, 12);
        Assert.Equal(test.Reader.Reads - 1, test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed));
    }

    [Fact]
    public void WithoutUia_EveryFocusGetsTheSnapshotFromWin32Alone_AndItIsCounted()
    {
        var win32 = new FakeWin32Reader(_a);
        var diagnostics = new RecordingDiagnosticsSink();
        using var recorder = new SnapshotRecorder();
        using var provider = new WindowsFocusContextProvider(
            diagnostics, win32, () => throw new InvalidOperationException("No UIA."), _timings, hookWinEvents: false);
        provider.Changed += recorder.Record;

        Assert.Equal(FocusClassification.FromWindow(_a), recorder.Next());
        Assert.Equal(1, diagnostics.CountOf(FocusDiagnostic.UiaUnavailable));
    }

    [Fact]
    public void WithoutAForegroundWindow_TheFocusIsNotClassified()
    {
        using var test = Harness.Started(_a, _fieldA);

        test.MoveTo(Win32Focus.None);

        Assert.Equal(default, test.Next());
        test.AssertNothingMore();
        Assert.Equal(1, test.Reader.Reads);
    }

    [Fact]
    public void AHandlerThatThrows_IsCounted_AndTheOthersStillGetTheSnapshot()
    {
        using var test = Harness.Started(_a, _fieldA);
        test.Provider.Changed += (_, _) => throw new InvalidOperationException("A faulty handler.");
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
        // The faulty handler runs after the recorder's, so its fault is counted after the recorder has the snapshot.
        Assert.True(SpinWait.SpinUntil(() => test.Diagnostics.CountOf(FocusDiagnostic.HandlerFault) == 2, _timeout));
    }

    [Fact]
    public void TheTextPattern_OfThePublishedElement_IsKept_UntilAnotherReplacesIt()
    {
        using var test = Harness.Started(_a, _fieldA);
        nint first = test.Reader.TextPatternOf(_fieldA);
        Assert.Equal(first, test.Provider.CurrentTextPattern);
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);
        _ = test.Until(FocusClassification.FromElement(_b, _fieldB));

        Assert.True(SpinWait.SpinUntil(() => test.Provider.CurrentTextPattern == test.Reader.TextPatternOf(_fieldB), _timeout));
        Assert.Equal(1, test.Reader.ReleasedCountOf(_fieldA));
        Assert.Equal(0, test.Reader.ReleasedCountOf(_fieldB));
    }

    [Fact]
    public void Dispose_ReturnsSoon_WhileAReadIsStuck_AndNothingIsPublishedAfterwards()
    {
        var test = Harness.Started(_a, _fieldA);
        Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);
        test.MoveTo(_b);
        hang.WaitUntilEntered();

        long start = Stopwatch.GetTimestamp();
        test.Provider.Dispose();
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        int published = test.Recorder.Count;
        hang.Dispose();
        Thread.Sleep(100);

        output.WriteLine($"Dispose returned after {took.TotalMilliseconds:F2} ms.");
        Assert.True(took < TimeSpan.FromSeconds(2), $"Dispose took {took.TotalMilliseconds:F0} ms.");
        Assert.Equal(published, test.Recorder.Count);
        test.Dispose();
    }

    private static FocusedElement Field(int id) => new(
        [42, id], Uia.EditControlType, HasKeyboardFocus: true, IsPassword: false, HasTextPattern: true, TextSelection: 1,
        ValueIsReadOnly: false, LegacyState: 0, ClassName: string.Empty);

    private static bool OnTheCiRunner => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    /// <summary>Asserts a time bound on a machine of its own and reports it on the CI runner (RISKS R22).</summary>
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

    /// <summary>A provider on fake readers, with what it publishes recorded.</summary>
    private sealed class Harness : IDisposable
    {
        private readonly FocusTimings _harnessTimings;

        internal Harness(Win32Focus focus, FocusTimings? timings = null)
        {
            Win32 = new FakeWin32Reader(focus);
            _harnessTimings = timings ?? _timings;
        }

        internal FakeWin32Reader Win32 { get; }

        internal ScriptedElementReader Reader { get; } = new();

        internal RecordingDiagnosticsSink Diagnostics { get; } = new();

        internal SnapshotRecorder Recorder { get; } = new();

        internal WindowsFocusContextProvider Provider { get; private set; } = null!;

        /// <summary>When the last <see cref="MoveTo"/> reported the change.</summary>
        internal long LastMoveAt { get; private set; }

        /// <summary>A provider started on <paramref name="focus"/>, whose first classification (<paramref name="element"/>) was published.</summary>
        internal static Harness Started(Win32Focus focus, FocusedElement element, FocusTimings? timings = null)
        {
            var harness = new Harness(focus, timings);
            harness.Reader.Answer(element);
            harness.Start();
            Assert.True(harness.WaitUntilCurrentIs(FocusClassification.FromElement(focus, element)), "The start's classification was not published.");
            harness.Recorder.Clear();
            return harness;
        }

        internal void Start()
        {
            Provider = new WindowsFocusContextProvider(Diagnostics, Win32, () => Reader, _harnessTimings, hookWinEvents: false);
            Provider.Changed += Recorder.Record;
        }

        /// <summary>
        /// Waits until <paramref name="snapshot"/> is current: the start's classification may be published before the
        /// handler was added, so the engine reads <c>Current</c> after it subscribes (ticket 021), and so does the harness.
        /// </summary>
        internal bool WaitUntilCurrentIs(FocusSnapshot snapshot) => SpinWait.SpinUntil(() => Provider.Current == snapshot, _timeout);

        internal void MoveTo(Win32Focus focus)
        {
            Win32.Focus = focus;
            LastMoveAt = Stopwatch.GetTimestamp();
            Provider.NotifyFocusChanged();
        }

        internal FocusSnapshot Next() => Recorder.Next();

        internal (FocusSnapshot Snapshot, long At) NextTimed() => Recorder.NextTimed();

        /// <summary>The snapshots published up to and including <paramref name="last"/>.</summary>
        internal List<FocusSnapshot> Until(FocusSnapshot last)
        {
            List<FocusSnapshot> published = [];
            do
            {
                published.Add(Next());
            }
            while (published[^1] != last);

            return published;
        }

        internal void AssertNothingMore() => Recorder.AssertNothingMore();

        public void Dispose()
        {
            Provider?.Dispose();
            Reader.ReleaseHangs();
            Recorder.Dispose();
        }
    }

    /// <summary>Records each published snapshot with when it came.</summary>
    private sealed class SnapshotRecorder : IDisposable
    {
        private readonly BlockingCollection<(FocusSnapshot Snapshot, long At)> _published = [];
        private int _count;

        internal int Count => Volatile.Read(ref _count);

        internal void Record(object? sender, FocusSnapshot snapshot)
        {
            _ = Interlocked.Increment(ref _count);
            _published.Add((snapshot, Stopwatch.GetTimestamp()));
        }

        internal FocusSnapshot Next() => NextTimed().Snapshot;

        internal (FocusSnapshot Snapshot, long At) NextTimed() =>
            _published.TryTake(out (FocusSnapshot, long) next, _timeout) ? next : throw new TimeoutException("No snapshot was published.");

        /// <summary>Forgets what was recorded so far.</summary>
        internal void Clear()
        {
            while (_published.TryTake(out _))
            {
            }
        }

        internal void AssertNothingMore()
        {
            if (_published.TryTake(out (FocusSnapshot Snapshot, long) next, TimeSpan.FromMilliseconds(200)))
            {
                Assert.Fail($"Unexpected snapshot: {next.Snapshot}");
            }
        }

        public void Dispose() => _published.Dispose();
    }

    private sealed class FakeWin32Reader(Win32Focus focus) : IWin32FocusReader
    {
        private Win32Focus _focus = focus;

        internal Win32Focus Focus
        {
            get
            {
                lock (this)
                {
                    return _focus;
                }
            }

            set
            {
                lock (this)
                {
                    _focus = value;
                }
            }
        }

        public Win32Focus Read() => Focus;

        public (nint ForegroundWindow, nint FocusWindow) ReadWindows()
        {
            Win32Focus focus = Focus;
            return (focus.ForegroundWindow, focus.FocusWindow);
        }
    }

    /// <summary>A read the test holds up until it is disposed (or the time passes), then answers with its element.</summary>
    private sealed class Hang(TimeSpan duration) : IDisposable
    {
        private readonly ManualResetEventSlim _released = new();
        private readonly ManualResetEventSlim _entered = new();

        internal void Enter()
        {
            _entered.Set();
            _ = _released.Wait(duration);
        }

        internal void WaitUntilEntered() => Assert.True(_entered.Wait(_timeout), "The read did not start.");

        public void Dispose() => _released.Set();
    }

    /// <summary>
    /// Answers each read with the next scripted answer (the last one again once they run out), hands out a fake text
    /// pattern per element and counts what is released.
    /// </summary>
    private sealed class ScriptedElementReader : IFocusElementReader
    {
        private readonly ConcurrentQueue<Func<FocusRead>> _answers = new();
        private readonly ConcurrentDictionary<nint, int> _released = new();
        private readonly ConcurrentBag<Hang> _hangs = [];
        private Func<FocusRead>? _always;
        private Func<FocusRead>? _last;
        private int _reads;

        internal int Reads => Volatile.Read(ref _reads);

        internal void Answer(FocusedElement element) => _answers.Enqueue(() => ReadOf(element));

        internal void AnswerAlways(FocusedElement element) => _always = () => ReadOf(element);

        internal void Fail() => _answers.Enqueue(() => FocusRead.Failed);

        internal void FailAlways() => _always = () => FocusRead.Failed;

        internal Hang Hang(TimeSpan duration, FocusedElement element)
        {
            var hang = new Hang(duration);
            _hangs.Add(hang);
            _answers.Enqueue(() =>
            {
                hang.Enter();
                return ReadOf(element);
            });
            return hang;
        }

        internal void ReleaseHangs()
        {
            foreach (Hang hang in _hangs)
            {
                hang.Dispose();
            }
        }

        /// <summary>The fake text pattern handed out with <paramref name="element"/>: its runtime id's last int.</summary>
        internal nint TextPatternOf(FocusedElement element) => 0x7000 + element.RuntimeId[^1];

        internal int ReleasedCountOf(FocusedElement element) => _released.GetValueOrDefault(TextPatternOf(element));

        public FocusRead Read()
        {
            _ = Interlocked.Increment(ref _reads);
            Func<FocusRead> answer = _always ?? (_answers.TryDequeue(out Func<FocusRead>? next) ? _last = next : _last ?? (() => FocusRead.Failed));
            return answer();
        }

        public void Release(FocusRead read)
        {
            if (read.TextPattern != 0)
            {
                _ = _released.AddOrUpdate(read.TextPattern, 1, (_, count) => count + 1);
            }
        }

        public void Dispose()
        {
        }

        private FocusRead ReadOf(FocusedElement element) => new(FocusReadStatus.Read, element, TextPatternOf(element));
    }
}
