using System.Diagnostics;
using System.Globalization;

namespace LayoutSwitchSpike;

/// <summary>
/// Watches the foreground every 20 ms (015's sampling idea, finer) and reports a layout change of the target thread or
/// of the foreground window's thread while the windows stay the same and the spike is not switching: the user's own
/// switch. Content-free: windows' classes, threads and layouts only.
/// </summary>
internal sealed class Sampler : IDisposable
{
    private readonly InstalledLayouts _layouts;
    private readonly Action<UserSwitch> _report;
    private readonly Thread _thread;
    private volatile bool _paused;
    private volatile bool _rebase = true;
    private volatile bool _stopping;

    internal Sampler(InstalledLayouts layouts, Action<UserSwitch> report)
    {
        _layouts = layouts;
        _report = report;
        _thread = new Thread(Loop) { IsBackground = true, Name = "Sampler" };
        _thread.Start();
    }

    /// <summary>The spike's own switches are not the user's: pause while measuring.</summary>
    internal void Pause() => _paused = true;

    internal void Resume()
    {
        _rebase = true;
        _paused = false;
    }

    public void Dispose()
    {
        _stopping = true;
        _ = _thread.Join(1000);
    }

    private void Loop()
    {
        FocusFacts previous = default;
        uint previousTarget = 0;
        uint previousForeground = 0;
        long foregroundChanged = Stopwatch.GetTimestamp();
        while (!_stopping)
        {
            Thread.Sleep(20);
            if (_paused)
            {
                continue;
            }

            FocusFacts now = FocusFacts.Read();
            uint target = Threads.LayoutOf(now.ObservedThread);
            uint foreground = Threads.LayoutOf(now.RealForegroundThread);
            if (now.Foreground != previous.Foreground)
            {
                foregroundChanged = Stopwatch.GetTimestamp();
            }

            bool sameWindows = !_rebase && now.Foreground != 0 && now.Foreground == previous.Foreground && now.Focus == previous.Focus;
            _rebase = false;
            if (sameWindows && (target != previousTarget || foreground != previousForeground))
            {
                _report(new UserSwitch
                {
                    Time = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
                    Application = Threads.ProcessName(now.ForegroundProcess),
                    ForegroundClass = Native.ClassNameOf(now.Foreground),
                    FocusClass = Native.ClassNameOf(now.Focus),
                    HasFocusWindow = now.HasFocusWindow,
                    FocusOnForegroundThread = now.OnForegroundThread,
                    PerAppInputMethod = PerAppInputSetting.Get(),
                    TargetFrom = _layouts.Name(previousTarget),
                    TargetTo = _layouts.Name(target),
                    ForegroundFrom = _layouts.Name(previousForeground),
                    ForegroundTo = _layouts.Name(foreground),
                    SinceForegroundChangeMs = Math.Round(Measurement.Since(foregroundChanged), 1),
                });
            }

            previous = now;
            previousTarget = target;
            previousForeground = foreground;
        }
    }
}
