using System.Diagnostics;
using System.Globalization;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// What paused the test process's threads since it was started (ticket 008), for failure messages, content-free: the
/// garbage collector's collections and pause time, which stop every managed thread (a fake application's thread, the
/// bridge's thread, a test window's managed window procedure), and the longest gap a watcher thread saw between two
/// wake-ups 1 ms apart; a long gap without a GC pause as long points at the machine.
/// </summary>
internal sealed class ProcessPauses : IDisposable
{
    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly int[] _collections = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
    private readonly TimeSpan _paused = GC.GetTotalPauseDuration();
    private readonly Thread _watcher;
    private volatile bool _stopping;
    private long _longestGap;
    private long _longestGapAt;

    internal ProcessPauses()
    {
        _watcher = new Thread(Watch) { IsBackground = true, Name = "Pause watcher", Priority = ThreadPriority.AboveNormal };
        _watcher.Start();
    }

    /// <summary>What was seen until now.</summary>
    public override string ToString()
    {
        Stop();
        return string.Create(
            CultureInfo.InvariantCulture,
            $"in the {Stopwatch.GetElapsedTime(_start).TotalMilliseconds:F1} ms since the start: GC collections gen0/1/2 "
            + $"{GC.CollectionCount(0) - _collections[0]}/{GC.CollectionCount(1) - _collections[1]}/{GC.CollectionCount(2) - _collections[2]}, "
            + $"GC paused {(GC.GetTotalPauseDuration() - _paused).TotalMilliseconds:F1} ms, the longest gap between two wake-ups "
            + $"{Stopwatch.GetElapsedTime(0, Interlocked.Read(ref _longestGap)).TotalMilliseconds:F1} ms at "
            + $"{Stopwatch.GetElapsedTime(_start, Interlocked.Read(ref _longestGapAt)).TotalMilliseconds:F1} ms");
    }

    public void Dispose() => Stop();

    private void Stop()
    {
        _stopping = true;
        _ = _watcher.Join(TimeSpan.FromSeconds(2));
    }

    private void Watch()
    {
        long last = Stopwatch.GetTimestamp();
        while (!_stopping)
        {
            Thread.Sleep(1);
            long now = Stopwatch.GetTimestamp();
            if (now - last > Interlocked.Read(ref _longestGap))
            {
                Interlocked.Exchange(ref _longestGap, now - last);
                Interlocked.Exchange(ref _longestGapAt, last);
            }

            last = now;
        }
    }
}
