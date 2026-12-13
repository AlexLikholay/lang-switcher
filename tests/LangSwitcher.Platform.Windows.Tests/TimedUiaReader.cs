using System.Collections.Concurrent;
using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The product's UIA reader, timed for the failure messages of the desktop tests (tickets 007 and 008), content-free:
/// how long the client took to create, and each read of the focused element and of the text before the caret: when it
/// started (from <paramref name="start"/>), how long it took and how it ended (ticket 009: the selection's reads too). A focus read that failed is followed by a
/// probe on the same thread, the focused element asked for once more by a client of the probe's own, whose result code
/// and time say whether UIA timed out, refused at once or answered. Text reads count the reads the process made before.
/// <para>
/// Ticket 009: a focus read that succeeded gives the element's facts (control type, keyboard focus, text pattern, class),
/// and one that took longer than UIA's timeouts or found no text pattern is followed by a probe of the text pattern, each
/// step timed. Without probes (<c>probes: false</c>) the reader adds no UIA call of its own: the hang test's provider must
/// make only the product's calls.
/// </para>
/// </summary>
internal sealed class TimedUiaReader : IFocusElementReader
{
    private static int _textReadsInProcess;

    private readonly UiaFocusReader _reader;
    private readonly ConcurrentQueue<string> _log;
    private readonly long _start;
    private readonly bool _probes;
    private nint _probe;

    /// <summary>Creates the product's reader (on the provider's UIA thread) and notes how long that took.</summary>
    internal TimedUiaReader(ConcurrentQueue<string> log, long start, bool probes = true)
    {
        _log = log;
        _start = start;
        _probes = probes;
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
        TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
        string took = $"focus read at {startedAtMs:F1} ms: {read.Status} after {elapsed.TotalMilliseconds:F2} ms";
        if (read.Element is { } element)
        {
            took += $" ({Facts(element)})";
        }

        bool doubtful = read.Status == FocusReadStatus.Failed || elapsed > TimeSpan.FromMilliseconds(Uia.TimeoutMilliseconds) || read.Element is { HasTextPattern: false };
        _log.Enqueue(!_probes || !doubtful ? took
            : read.Status == FocusReadStatus.Failed ? $"{took}, {Probe()}"
            : $"{took}, {ProbeTextPattern()}");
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

    public SelectionText ReadSelection(FocusedElement element, int length)
    {
        double startedAtMs = SinceStartMs();
        long started = Stopwatch.GetTimestamp();
        SelectionText selection = _reader.ReadSelection(element, length);
        _log.Enqueue($"selection read at {startedAtMs:F1} ms: {selection.Status} after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} ms");
        return selection;
    }

    public void Dispose()
    {
        Uia.Release(_probe);
        _probe = 0;
        _reader.Dispose();
    }

    private string Probe()
    {
        if (!_probes)
        {
            return "no probe";
        }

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

    /// <summary>The element's facts the classification uses, content-free.</summary>
    private static string Facts(FocusedElement element) =>
        $"control type {element.ControlType}, keyboard focus {element.HasKeyboardFocus}, text pattern {element.HasTextPattern}, caret range {element.HasCaretRange}, "
        + $"text selection {element.TextSelection}, read-only {element.ValueIsReadOnly?.ToString() ?? "-"}, legacy state 0x{element.LegacyState ?? 0:X}, class {element.ClassName}";

    /// <summary>The focused element and its text patterns asked for once more by the probe's client, each step timed.</summary>
    private string ProbeTextPattern()
    {
        if (_probe == 0 && (Uia.Create(out _probe) < 0 || _probe == 0))
        {
            _probe = 0;
            return "the probe's client could not be created";
        }

        long started = Stopwatch.GetTimestamp();
        int hr = Uia.GetFocusedElement(_probe, out nint element);
        string focused = $"probe: the focused element 0x{hr:X8} after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} ms";
        if (hr < 0 || element == 0)
        {
            Uia.Release(element);
            return focused;
        }

        try
        {
            long patternStarted = Stopwatch.GetTimestamp();
            int hr2 = Uia.GetTextPattern2(element, out nint pattern2);
            double took2 = Stopwatch.GetElapsedTime(patternStarted).TotalMilliseconds;
            Uia.Release(pattern2);
            patternStarted = Stopwatch.GetTimestamp();
            int hr1 = Uia.GetTextPattern(element, out nint pattern);
            double took1 = Stopwatch.GetElapsedTime(patternStarted).TotalMilliseconds;
            Uia.Release(pattern);
            return $"{focused}, TextPattern2 0x{hr2:X8}{(pattern2 == 0 ? " (none)" : string.Empty)} after {took2:F2} ms, "
                + $"TextPattern 0x{hr1:X8}{(pattern == 0 ? " (none)" : string.Empty)} after {took1:F2} ms";
        }
        finally
        {
            Uia.Release(element);
        }
    }

    private double SinceStartMs() => Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
}
