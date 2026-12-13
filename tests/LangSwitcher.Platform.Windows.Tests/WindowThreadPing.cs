using System.Diagnostics;
using System.Globalization;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Whether a test window's thread answered sent messages while a test ran (ticket 009), for failure messages,
/// content-free: a watcher thread sends it <c>WM_NULL</c> every 5 ms and notes each answer slower than 20 ms, when it
/// was sent (from <paramref name="start"/>) and how long it took. A UI Automation provider of a control (RichEdit's own,
/// UIA's proxies of a Win32 Edit) answers on that thread, so a UIA call that took far longer than UIA's 50 ms timeouts
/// while the thread answered slowly points at the thread; one while the thread answered at once points elsewhere.
/// </summary>
internal sealed class WindowThreadPing : IDisposable
{
    private static readonly TimeSpan _slow = TimeSpan.FromMilliseconds(20);
    private const uint TimeoutMilliseconds = 2000;
    private const int Shown = 12;

    private readonly nint _window;
    private readonly long _start;
    private readonly Thread _watcher;
    private readonly Lock _lock = new();
    private readonly List<string> _slowAnswers = [];
    private volatile bool _stopping;
    private int _pings;
    private int _slowCount;

    internal WindowThreadPing(nint window, long start)
    {
        _window = window;
        _start = start;
        _watcher = new Thread(Watch) { IsBackground = true, Name = "Window thread ping", Priority = ThreadPriority.AboveNormal };
        _watcher.Start();
    }

    /// <summary>What was seen until now.</summary>
    public override string ToString()
    {
        lock (_lock)
        {
            string answers = _slowAnswers.Count == 0 ? string.Empty : $": [{string.Join("; ", _slowAnswers)}{(_slowCount > Shown ? "; …" : string.Empty)}]";
            return string.Create(
                CultureInfo.InvariantCulture,
                $"the window's thread answered {Volatile.Read(ref _pings)} pings, {_slowCount} slower than {_slow.TotalMilliseconds} ms{answers}");
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _ = _watcher.Join(TimeSpan.FromSeconds(3));
    }

    private void Watch()
    {
        while (!_stopping)
        {
            double sentAtMs = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            long sent = Stopwatch.GetTimestamp();
            bool answered = TestInterop.SendMessageTimeout(_window, TestInterop.WindowMessageNull, 0, 0, 0, TimeoutMilliseconds, out _) != 0;
            TimeSpan took = Stopwatch.GetElapsedTime(sent);
            _ = Interlocked.Increment(ref _pings);
            if (took > _slow || !answered)
            {
                lock (_lock)
                {
                    _slowCount++;
                    if (_slowAnswers.Count < Shown)
                    {
                        _slowAnswers.Add(string.Create(
                            CultureInfo.InvariantCulture,
                            $"sent at {sentAtMs:F1} ms, {(answered ? "answered" : "no answer")} after {took.TotalMilliseconds:F1} ms"));
                    }
                }
            }

            Thread.Sleep(5);
        }
    }
}
