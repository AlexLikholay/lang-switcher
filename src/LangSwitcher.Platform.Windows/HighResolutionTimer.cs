using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>The gate watchdog's one-shot timer (ticket 012). Used on the hook thread only.</summary>
internal interface IGateTimer
{
    /// <summary>Starts the timer, or restarts it if it is running, to fire once after <paramref name="dueTime"/>.</summary>
    /// <returns><see langword="false"/> when Windows could not start it.</returns>
    bool Start(TimeSpan dueTime);

    /// <summary>Stops the timer; a firing that is already due is taken back.</summary>
    void Stop();
}

/// <summary>
/// A one-shot high-resolution waitable timer: the gate watchdog's timer, which the hook thread waits on together with its
/// messages (ticket 012), and the pace of the layout switch's confirmation polling (ticket 013). Measured on the dev
/// machine: 150 ms fire after 150.1–151.0 ms, where a USER timer (<c>SetTimer</c>) fires on the 15.6 ms system tick,
/// after 149–168 ms; <c>Thread.Sleep</c> and <c>Task.Delay</c> follow that tick too.
/// </summary>
internal sealed unsafe class HighResolutionTimer : IGateTimer, IDisposable
{
    private int _disposed;

    /// <summary>Creates the timer, high-resolution where Windows has it (Windows 10 1803 and later).</summary>
    /// <exception cref="Win32Exception">Windows could not create a timer.</exception>
    internal HighResolutionTimer()
    {
        // An auto-reset timer: the wait that sees it fire also resets it.
        Handle = NativeMethods.CreateWaitableTimerEx(0, 0, NativeMethods.CreateWaitableTimerHighResolution, NativeMethods.TimerAllAccess);
        if (Handle == 0)
        {
            Handle = NativeMethods.CreateWaitableTimerEx(0, 0, 0, NativeMethods.TimerAllAccess);
        }

        if (Handle == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Windows did not create a high-resolution timer.");
        }
    }

    /// <summary>The timer's handle, signaled when it fires.</summary>
    internal nint Handle { get; }

    /// <inheritdoc/>
    public bool Start(TimeSpan dueTime)
    {
        // Relative due times are negative, in 100 ns units: the unit of TimeSpan ticks.
        long due = -Math.Max(dueTime.Ticks, 1);
        return NativeMethods.SetWaitableTimer(Handle, &due, 0, 0, 0, fResume: false);
    }

    /// <inheritdoc/>
    public void Stop()
    {
        // Cancelling leaves a timer that already fired signaled; a wait that does not block takes the signal back.
        _ = NativeMethods.CancelWaitableTimer(Handle);
        _ = NativeMethods.WaitForSingleObject(Handle, 0);
    }

    /// <summary>
    /// Blocks the calling thread until <paramref name="dueTime"/> has passed, at about 1 ms resolution; returns at once if
    /// Windows could not start the timer. The timer must not be waited on by another thread meanwhile.
    /// </summary>
    internal void Wait(TimeSpan dueTime)
    {
        if (Start(dueTime))
        {
            _ = NativeMethods.WaitForSingleObject(Handle, NativeMethods.Infinite);
        }
    }

    /// <summary>Closes the timer, once no thread waits on it (for the gate watchdog: once the hook thread has ended).</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _ = NativeMethods.CloseHandle(Handle);
        }
    }
}
