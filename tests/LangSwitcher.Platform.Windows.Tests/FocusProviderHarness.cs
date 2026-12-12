using System.Collections.Concurrent;
using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>How long the tests of the focus context provider on fake readers wait for what they expect.</summary>
internal static class FocusTestTimes
{
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
}

/// <summary>A provider on fake readers, with what it publishes recorded.</summary>
internal sealed class FocusProviderHarness : IDisposable
{
    private readonly FocusTimings _harnessTimings;

    internal FocusProviderHarness(Win32Focus focus, FocusTimings? timings = null)
    {
        Win32 = new FakeWin32Reader(focus);
        _harnessTimings = timings ?? FocusTimings.Default;
    }

    internal FakeWin32Reader Win32 { get; }

    internal ScriptedElementReader Reader { get; } = new();

    internal RecordingDiagnosticsSink Diagnostics { get; } = new();

    internal SnapshotRecorder Recorder { get; } = new();

    internal WindowsFocusContextProvider Provider { get; private set; } = null!;

    /// <summary>When the last <see cref="MoveTo"/> reported the change.</summary>
    internal long LastMoveAt { get; private set; }

    /// <summary>
    /// A provider started on <paramref name="focus"/>, whose first classification (<paramref name="element"/>) was
    /// published, and whose UIA thread is free again: it publishes the classification before it takes its next work, and
    /// until then a request is refused as busy (ADR-0032; ticket 008: a selection read asked in between was no selection,
    /// counted <c>Busy</c>, 1 run in 100).
    /// </summary>
    internal static FocusProviderHarness Started(Win32Focus focus, FocusedElement element, FocusTimings? timings = null)
    {
        var harness = new FocusProviderHarness(focus, timings);
        harness.Reader.Answer(element);
        harness.Start();
        Assert.True(harness.WaitUntilCurrentIs(FocusClassification.FromElement(focus, element)), "The start's classification was not published.");
        Assert.True(SpinWait.SpinUntil(() => !harness.Provider.IsUiaThreadAtWork, FocusTestTimes.Timeout), "The UIA thread stayed at work after the start's classification.");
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
    internal bool WaitUntilCurrentIs(FocusSnapshot snapshot) => SpinWait.SpinUntil(() => Provider.Current == snapshot, FocusTestTimes.Timeout);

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
        Reader.Caret.ReleaseHangs();
        Reader.Selection.ReleaseHangs();
        Recorder.Dispose();
    }
}

/// <summary>Records each published snapshot with when it came.</summary>
internal sealed class SnapshotRecorder : IDisposable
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
        _published.TryTake(out (FocusSnapshot, long) next, FocusTestTimes.Timeout) ? next : throw new TimeoutException("No snapshot was published.");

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

internal sealed class FakeWin32Reader(Win32Focus focus) : IWin32FocusReader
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
internal sealed class Hang(TimeSpan duration) : IDisposable
{
    private readonly ManualResetEventSlim _released = new();
    private readonly ManualResetEventSlim _entered = new();

    internal void Enter()
    {
        _entered.Set();
        _ = _released.Wait(duration);
    }

    internal void WaitUntilEntered() => Assert.True(_entered.Wait(FocusTestTimes.Timeout), "The read did not start.");

    public void Dispose() => _released.Set();
}

/// <summary>
/// Answers each read with the next scripted answer (the last one again once they run out), and each read of the text
/// before the caret from <see cref="Caret"/>.
/// </summary>
internal sealed class ScriptedElementReader : IFocusElementReader
{
    private readonly ConcurrentQueue<Func<FocusRead>> _answers = new();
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

    public FocusRead Read()
    {
        _ = Interlocked.Increment(ref _reads);
        Func<FocusRead> answer = _always ?? (_answers.TryDequeue(out Func<FocusRead>? next) ? _last = next : _last ?? (() => FocusRead.Failed));
        return answer();
    }

    /// <summary>
    /// The reads of the text before the caret (ticket 071): answered from <see cref="Caret"/>, each with the element, the
    /// length asked for and the thread it ran on recorded.
    /// </summary>
    public CaretText ReadBeforeCaret(FocusedElement element, int length)
    {
        CaretReads.Enqueue((element, length, Environment.CurrentManagedThreadId));
        return Caret.Next();
    }

    /// <summary>
    /// The reads of the selection (ticket 072): answered from <see cref="Selection"/>, each with the element, the length
    /// asked for and the thread it ran on recorded.
    /// </summary>
    public SelectionText ReadSelection(FocusedElement element, int length)
    {
        SelectionReads.Enqueue((element, length, Environment.CurrentManagedThreadId));
        return Selection.Next();
    }

    /// <summary>What the reads of the selection answer.</summary>
    internal ScriptedSelection Selection { get; } = new();

    /// <summary>Each read of the selection: the element it was to read, the length asked for, its thread.</summary>
    internal ConcurrentQueue<(FocusedElement Element, int Length, int Thread)> SelectionReads { get; } = new();

    /// <summary>The thread the latest <see cref="Read"/> ran on.</summary>
    internal int ReadThread { get; private set; }

    /// <summary>What the reads of the text before the caret answer.</summary>
    internal ScriptedCaret Caret { get; } = new();

    /// <summary>Each read of the text before the caret: the element it was to read, the length asked for, its thread.</summary>
    internal ConcurrentQueue<(FocusedElement Element, int Length, int Thread)> CaretReads { get; } = new();

    public void Dispose()
    {
    }

    private FocusRead ReadOf(FocusedElement element)
    {
        ReadThread = Environment.CurrentManagedThreadId;
        return new(FocusReadStatus.Read, element);
    }
}

/// <summary>
/// Scripted answers to the reads of one kind (tickets 071, 072): each read takes the next one, the last one again once
/// they run out; a hang holds its read up until it is disposed.
/// </summary>
internal class ScriptedAnswers<T>(T failed)
{
    private readonly ConcurrentQueue<Func<T>> _answers = new();
    private readonly ConcurrentBag<Hang> _hangs = [];
    private Func<T> _last = () => failed;

    internal void Answer(T answer) => _answers.Enqueue(() => answer);

    /// <summary>A read that throws, as a fault in the reader would.</summary>
    internal void Throw() => _answers.Enqueue(() => throw new InvalidOperationException("A faulty read."));

    internal Hang Hang(TimeSpan duration, T answer)
    {
        var hang = new Hang(duration);
        _hangs.Add(hang);
        _answers.Enqueue(() =>
        {
            hang.Enter();
            return answer;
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

    internal T Next()
    {
        if (_answers.TryDequeue(out Func<T>? next))
        {
            _last = next;
        }

        return _last();
    }
}

/// <summary>The scripted answers to reads of the text before the caret (ticket 071).</summary>
internal sealed class ScriptedCaret() : ScriptedAnswers<CaretText>(CaretText.Failed)
{
    internal void Answer(string text) => Answer(CaretText.Of(text));
}

/// <summary>The scripted answers to reads of the selection (ticket 072).</summary>
internal sealed class ScriptedSelection() : ScriptedAnswers<SelectionText>(SelectionText.Failed)
{
    internal void Answer(string text) => Answer(SelectionText.Of(text));
}
