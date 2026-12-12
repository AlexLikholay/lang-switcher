using System.Collections.Concurrent;
using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The product's UIA reader, timed for the failure messages of the desktop tests (tickets 007 and 008), content-free:
/// how long the client took to create, and each read of the focused element and of the text before the caret: when it
/// started (from <paramref name="start"/>), how long it took and how it ended. A focus read that failed is followed by a
/// probe on the same thread, the focused element asked for once more by a client of the probe's own, whose result code
/// and time say whether UIA timed out, refused at once or answered. Text reads count the reads the process made before.
/// </summary>
internal sealed class TimedUiaReader : IFocusElementReader
{
    private static int _textReadsInProcess;

    private readonly UiaFocusReader _reader;
    private readonly ConcurrentQueue<string> _log;
    private readonly long _start;
    private nint _probe;

    /// <summary>Creates the product's reader (on the provider's UIA thread) and notes how long that took.</summary>
    internal TimedUiaReader(ConcurrentQueue<string> log, long start)
    {
        _log = log;
        _start = start;
        double startedAtMs = SinceStartMs();
        long started = Stopwatch.GetTimestamp();
        _reader = new UiaFocusReader();
        _log.Enqueue($"client created at {startedAtMs:F1} ms in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} ms");
    }

    public FocusRead Read()
    {
        double startedAtMs = SinceStartMs();
        long started = Stopwatch.GetTimestamp();
        FocusRead read = _reader.Read();
        string took = $"focus read at {startedAtMs:F1} ms: {read.Status} after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} ms";
        _log.Enqueue(read.Status == FocusReadStatus.Failed ? $"{took}, {Probe()}" : took);
        return read;
    }

    public CaretText ReadBeforeCaret(FocusedElement element, int length)
    {
        int before = Interlocked.Increment(ref _textReadsInProcess) - 1;
        double startedAtMs = SinceStartMs();
        long started = Stopwatch.GetTimestamp();
        CaretText text = _reader.ReadBeforeCaret(element, length);
        _log.Enqueue($"text read at {startedAtMs:F1} ms after {before} reads in the process: {text.Status} after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} ms");
        return text;
    }

    public SelectionText ReadSelection(FocusedElement element, int length) => _reader.ReadSelection(element, length);

    public void Dispose()
    {
        Uia.Release(_probe);
        _probe = 0;
        _reader.Dispose();
    }

    private string Probe()
    {
        if (_probe == 0 && (Uia.Create(out _probe) < 0 || _probe == 0))
        {
            _probe = 0;
            return "the probe's client could not be created";
        }

        long started = Stopwatch.GetTimestamp();
        int hr = Uia.GetFocusedElement(_probe, out nint element);
        TimeSpan took = Stopwatch.GetElapsedTime(started);
        Uia.Release(element);
        return $"probe: the focused element 0x{hr:X8}{(hr == Uia.ErrorTimeout ? " (UIA_E_TIMEOUT)" : string.Empty)}{(hr >= 0 && element == 0 ? " (none)" : string.Empty)} after {took.TotalMilliseconds:F2} ms";
    }

    private double SinceStartMs() => Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
}
