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
/// The gate watchdog's timer on Windows (ticket 012): a high-resolution waitable timer that the hook thread waits on
/// together with its messages. Measured on the dev machine: 150 ms fire after 150.1–151.0 ms, where a USER timer
/// (<c>SetTimer</c>) fires on the 15.6 ms system tick, after 149–168 ms.
/// </summary>
internal sealed unsafe class WatchdogTimer : IGateTimer, IDisposable
{
    private int _disposed;

    /// <summary>Creates the timer, high-resolution where Windows has it (Windows 10 1803 and later).</summary>
    /// <exception cref="Win32Exception">Windows could not create a timer.</exception>
    internal WatchdogTimer()
    {
        // An auto-reset timer: the wait that sees it fire also resets it.
        Handle = NativeMethods.CreateWaitableTimerEx(0, 0, NativeMethods.CreateWaitableTimerHighResolution, NativeMethods.TimerAllAccess);
        if (Handle == 0)
        {
            Handle = NativeMethods.CreateWaitableTimerEx(0, 0, 0, NativeMethods.TimerAllAccess);
        }

        if (Handle == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Windows did not create the gate watchdog's timer.");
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

    /// <summary>Closes the timer. Call it once the hook thread has ended.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _ = NativeMethods.CloseHandle(Handle);
        }
    }
}
