using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>What the hook does with a key event (ticket 012).</summary>
internal enum HookAction
{
    /// <summary>Pass the event on to the other hooks and the target (<c>CallNextHookEx</c>).</summary>
    Pass,

    /// <summary>Swallow the event: no other hook and no window sees it, and Windows' key state does not change.</summary>
    Swallow,
}

/// <summary>What the hook thread runs (tickets 011, 012). Every member is called on the hook thread, one at a time.</summary>
internal interface IHookThreadHandler
{
    /// <summary>Handles one key event inside the hook callback. If it throws, the event is passed on.</summary>
    HookAction OnKeyEvent(in LowLevelKeyEvent keyEvent);

    /// <summary>
    /// A mouse button went down (ticket 073). Called inside the mouse hook's callback, which only this call delays; if it
    /// throws, the event is passed on.
    /// </summary>
    void OnMouseButtonDown();

    /// <summary>
    /// The last mouse button that was down went up (ticket 034). Called as <see cref="OnMouseButtonDown"/> is.
    /// </summary>
    void OnMouseButtonsUp();

    /// <summary>The thread's watchdog timer fired. Called outside any hook callback.</summary>
    void OnTimer();

    /// <summary>
    /// Runs the handler's paths once, before the hooks are installed, without changing its state or reporting anything,
    /// so that the first key does not pay the JIT (ticket 075). If it throws, the hooks are installed all the same.
    /// </summary>
    void WarmUp();

    /// <summary>
    /// The hooks missed input and were reinstalled (ticket 075): the keys and buttons between them never reached the
    /// handler. Called outside any hook callback.
    /// </summary>
    void OnInputMissed();

    /// <summary>The thread's periodic tick (every <see cref="HookThread.TickInterval"/>; ticket 073). Called outside any hook callback.</summary>
    void OnTick();

    /// <summary>Work posted to the thread, or <see cref="OnTimer"/>, threw. The thread keeps running.</summary>
    void OnFault();

    /// <summary>The thread is about to remove the hook and end; the hook still sees input.</summary>
    void OnStopping();
}

/// <summary>
/// The hook thread (ARCHITECTURE §4.1, ADR-0016): a thread of its own that installs <c>WH_KEYBOARD_LL</c> and
/// <c>WH_MOUSE_LL</c> (ticket 073) and waits for the messages through which Windows calls the hooks, for work posted to it,
/// for its watchdog timer and for its tick. The keyboard callback hands each event to the handler, times it, and passes
/// the key on with <c>CallNextHookEx</c> unless the handler swallows it; the mouse callback hands only a button going
/// down to the handler and passes every event on. Posted work, the timer and the tick run outside any callback, so that
/// they may call <c>SendInput</c>: the hook then sees those events inside the call, on this thread (measured in ticket
/// 012). At each tick the hook watchdog reinstalls both hooks if Windows saw input they did not; the callbacks' paths run
/// once before the hooks are installed, they allocate nothing, and their timings go to the diagnostics (ticket 075).
/// </summary>
internal sealed unsafe class HookThread : IDisposable
{
    /// <summary>Wakes the thread for posted work.</summary>
    private const uint WorkMessage = NativeMethods.FirstApplicationMessage;

    /// <summary>How often the handler's tick comes (<see cref="IHookThreadHandler.OnTick"/>; a USER timer, on the 15.6 ms tick).</summary>
    internal static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>The hook thread whose thread this is: Windows calls a low-level hook on the thread that installed it.</summary>
    [ThreadStatic]
    private static HookThread? _current;

    private readonly IHookThreadHandler _handler;
    private readonly HighResolutionTimer? _timer;
    private readonly IDiagnosticsSink? _diagnostics;

    /// <summary>Every how many ticks the callbacks' timings are reported to the diagnostics.</summary>
    private readonly int _timingReportTicks;
    private readonly ConcurrentQueue<Action> _work = new();

    /// <summary>Taken to post work, and once by the thread when it stops taking work; never inside a callback.</summary>
    private readonly Lock _posting = new();

    private readonly Thread _thread;
    private readonly TaskCompletionSource _installed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;
    private bool _stopped;
    private int _disposed;

    // Used on the hook thread only, but for the allocation count, which other threads read.
    private nint _module;
    private nint _keyboardHook;
    private nint _mouseHook;

    /// <summary>The mouse buttons down, as the mouse hook saw them; the hook thread's.</summary>
    private MouseButtons _mouseButtons;
    private HookWatchdog _watchdog = new(0);
    private int _ticksToTimingReport;
    private long _keyboardCallbacksReported;
    private long _mouseCallbacksReported;
    private long _allocatedBytes;

    private HookThread(IHookThreadHandler handler, HighResolutionTimer? timer, IDiagnosticsSink? diagnostics, TimeSpan timingReportInterval)
    {
        _handler = handler;
        _timer = timer;
        _diagnostics = diagnostics;
        _timingReportTicks = Math.Max(1, (int)(timingReportInterval / TickInterval));
        _ticksToTimingReport = _timingReportTicks;

        // Windows holds every key until the callback returns, so the thread must get the processor at once.
        _thread = new Thread(Run) { IsBackground = true, Name = "Keyboard hook", Priority = ThreadPriority.Highest };
    }

    /// <summary>How long the keyboard callbacks took, from the event to the hand-over to <c>CallNextHookEx</c> or the swallow.</summary>
    internal CallbackTimingHistogram Timings { get; } = new();

    /// <summary>How long the mouse callbacks took, every event's (moves too), up to the hand-over to <c>CallNextHookEx</c> (ticket 073).</summary>
    internal CallbackTimingHistogram MouseTimings { get; } = new();

    /// <summary>How often the callbacks' timings are reported to the diagnostics by default (ticket 075).</summary>
    internal static readonly TimeSpan DefaultTimingReportInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The bytes the callbacks allocated on the hook thread (ticket 075), counted around each callback with
    /// <see cref="GC.GetAllocatedBytesForCurrentThread"/>.
    /// </summary>
    internal long AllocatedBytes => Volatile.Read(ref _allocatedBytes);

    /// <summary>Starts the thread and returns once the hooks are installed.</summary>
    /// <param name="handler">What handles the key events, the mouse buttons, the timer, the tick and the posted work's faults.</param>
    /// <param name="timer">The timer the thread waits on and reports to <see cref="IHookThreadHandler.OnTimer"/>, if any.</param>
    /// <param name="diagnostics">
    /// Where the hook watchdog counts reinstalls and the callbacks' timings are reported (ticket 075); nowhere when
    /// <see langword="null"/>.
    /// </param>
    /// <param name="timingReportInterval">How often the timings are reported; <see cref="DefaultTimingReportInterval"/> when <see langword="null"/>.</param>
    /// <exception cref="Win32Exception">Windows did not install a hook, or set the tick's timer.</exception>
    internal static HookThread Start(
        IHookThreadHandler handler, HighResolutionTimer? timer = null, IDiagnosticsSink? diagnostics = null, TimeSpan? timingReportInterval = null)
    {
        var hook = new HookThread(handler, timer, diagnostics, timingReportInterval ?? DefaultTimingReportInterval);
        hook._thread.Start();
        hook._installed.Task.GetAwaiter().GetResult();
        return hook;
    }

    /// <summary>
    /// Runs <paramref name="work"/> on the hook thread, after the work posted before it and outside any hook callback.
    /// Returns at once. Work taken before the thread stops runs, before the handler stops
    /// (<see cref="IHookThreadHandler.OnStopping"/>); once the thread stops (<see cref="Dispose"/>), work is refused and
    /// never runs, so whoever waits for it can tell (ticket 013).
    /// </summary>
    /// <returns>Whether the work was taken.</returns>
    internal bool Post(Action work)
    {
        lock (_posting)
        {
            if (_stopped)
            {
                return false;
            }

            _work.Enqueue(work);
        }

        // A wake-up that cannot be posted (a full queue) leaves the work for the thread's next wake-up.
        _ = NativeMethods.PostThreadMessage(_threadId, WorkMessage, 0, 0);
        return true;
    }

    /// <summary>
    /// Removes both hooks without telling anyone, as Windows does when it drops a hook (test-only, ticket 075), and
    /// returns once they are removed; the hook watchdog must find out and reinstall them.
    /// </summary>
    /// <returns>Whether the thread took the work.</returns>
    internal bool RemoveHooksSilently()
    {
        using var removed = new ManualResetEventSlim();
        if (!Post(() =>
            {
                _ = NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _ = NativeMethods.UnhookWindowsHookEx(_mouseHook);
                removed.Set();
            }))
        {
            return false;
        }

        removed.Wait();
        return true;
    }

    /// <summary>
    /// Runs the work posted before, lets the handler release what it holds (<see cref="IHookThreadHandler.OnStopping"/>),
    /// removes the hook and ends the thread; no handler call is running or follows when it returns.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _ = NativeMethods.PostThreadMessage(_threadId, NativeMethods.QuitMessage, 0, 0);
        _thread.Join();
    }

    [UnmanagedCallersOnly]
    private static nint MouseCallback(int code, nint wParam, nint lParam)
    {
        try
        {
            // A negative code asks the hook to pass the event on untouched.
            if (code >= 0)
            {
                _current?.OnMouseEvent((uint)wParam);
            }
        }
        catch
        {
            // An exception escaping into Windows would end the process; the event passes on (ADR-0016).
        }

        return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static nint Callback(int code, nint wParam, nint lParam)
    {
        try
        {
            // A negative code asks the hook to pass the event on untouched.
            if (code >= 0 && _current?.OnKeyEvent((NativeMethods.LowLevelKeyboardInput*)lParam) == HookAction.Swallow)
            {
                return 1;
            }
        }
        catch
        {
            // An exception escaping into Windows would end the process; the key passes on (ADR-0016). The handler
            // counts its own faults.
        }

        return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
    }

    private void Run()
    {
        // A thread gets its message queue with its first message call; from then on WM_QUIT can be posted to it.
        _ = NativeMethods.PeekMessage(out _, 0, NativeMethods.FirstUserMessage, NativeMethods.FirstUserMessage, NativeMethods.PeekNoRemove);
        _threadId = NativeMethods.GetCurrentThreadId();
        _current = this;
        WarmUp();
        _module = NativeMethods.GetModuleHandle(null);
        _watchdog = new HookWatchdog(TickCount());
        _keyboardHook = InstallKeyboardHook();
        if (_keyboardHook == 0)
        {
            _installed.SetException(new Win32Exception(Marshal.GetLastPInvokeError(), "Windows did not install the keyboard hook."));
            return;
        }

        // Without the mouse hook a click would not reset the token, so the source does not start (ticket 073).
        _mouseHook = InstallMouseHook();
        nuint tick = _mouseHook == 0 ? 0 : NativeMethods.SetTimer(0, 0, (uint)TickInterval.TotalMilliseconds, 0);
        if (tick == 0)
        {
            var error = new Win32Exception(
                Marshal.GetLastPInvokeError(), _mouseHook == 0 ? "Windows did not install the mouse hook." : "Windows did not set the hook thread's tick.");
            if (_mouseHook != 0)
            {
                _ = NativeMethods.UnhookWindowsHookEx(_mouseHook);
            }

            _ = NativeMethods.UnhookWindowsHookEx(_keyboardHook);
            _current = null;
            _installed.SetException(error);
            return;
        }

        _installed.SetResult();
        try
        {
            RunLoop();
        }
        finally
        {
            // The quit can come before work posted earlier is run: that work runs now, and no work is taken from now on.
            lock (_posting)
            {
                _stopped = true;
            }

            RunPostedWork();

            // While the hook is still installed: what the handler replays now passes through it as own input.
            RunSafely(_handler.OnStopping);
            _ = NativeMethods.KillTimer(0, tick);
            _ = NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _ = NativeMethods.UnhookWindowsHookEx(_keyboardHook);
            _current = null;
        }
    }

    /// <summary>
    /// Waits for messages (Windows calls the hook from inside the wait and <c>PeekMessage</c>), posted work and the
    /// timer, until <c>WM_QUIT</c>.
    /// </summary>
    private void RunLoop()
    {
        nint timer = _timer?.Handle ?? 0;
        uint handles = timer != 0 ? 1u : 0u;
        while (true)
        {
            uint woken = NativeMethods.MsgWaitForMultipleObjectsEx(
                handles, &timer, NativeMethods.Infinite, NativeMethods.QueueAllInput, NativeMethods.WaitInputAvailable);
            if (handles == 1 && woken == NativeMethods.WaitObject0)
            {
                RunSafely(_handler.OnTimer);
            }
            else if (woken == NativeMethods.WaitFailed && NativeMethods.GetMessage(out _, 0, 0, 0) <= 0)
            {
                // A wait that fails cannot spin: GetMessage blocks (and calls the hook) until the next message.
                return;
            }

            while (NativeMethods.PeekMessage(out NativeMethods.Message message, 0, 0, 0, NativeMethods.PeekRemove))
            {
                if (message.Id == NativeMethods.QuitMessage)
                {
                    return;
                }

                if (message.Id == NativeMethods.TimerMessage && message.Window == 0)
                {
                    RunSafely(CheckHooks);
                    RunSafely(ReportTimings);
                    RunSafely(_handler.OnTick);
                }
            }

            RunPostedWork();
        }
    }

    /// <summary>
    /// Runs the callbacks' own code once before the hooks are installed (ticket 075): each callback with a negative code,
    /// which passes straight on, the timing and the allocation count on a histogram of their own; then the handler's.
    /// </summary>
    private void WarmUp()
    {
        long start = Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        _ = ((delegate* unmanaged<int, nint, nint, nint>)&Callback)(-1, 0, 0);
        _ = ((delegate* unmanaged<int, nint, nint, nint>)&MouseCallback)(-1, 0, 0);
        _watchdog.HookEventSeen(TickCount());
        new CallbackTimingHistogram().Record(Stopwatch.GetElapsedTime(start));
        CountAllocated(allocated);
        RunSafely(_handler.WarmUp);
    }

    /// <summary>The tick count in milliseconds, the clock of <c>GetLastInputInfo</c> (<c>GetTickCount</c>).</summary>
    private static uint TickCount() => unchecked((uint)Environment.TickCount);

    private nint InstallKeyboardHook() => NativeMethods.SetWindowsHookEx(NativeMethods.LowLevelKeyboardHook, &Callback, _module, 0);

    private nint InstallMouseHook() => NativeMethods.SetWindowsHookEx(NativeMethods.LowLevelMouseHook, &MouseCallback, _module, 0);

    /// <summary>
    /// The hook watchdog (ARCHITECTURE §4.1, ADR-0016, ticket 075): input Windows saw that the hooks did not see by the
    /// next tick means Windows removed or bypassed them. Both are reinstalled, since Windows removes either for the same
    /// timeout (from 073), and the handler is told that input was missed. A hook that cannot be installed is tried again
    /// once input is missed again.
    /// </summary>
    private void CheckHooks()
    {
        var info = new NativeMethods.LastInputInfo { Size = (uint)sizeof(NativeMethods.LastInputInfo) };
        if (!NativeMethods.GetLastInputInfo(ref info) || !_watchdog.Check(info.Time))
        {
            return;
        }

        // Removing first: a hook Windows has not removed must not see a key twice. No callback runs in between, as
        // Windows calls the hooks only while this thread waits for messages.
        _ = NativeMethods.UnhookWindowsHookEx(_keyboardHook);
        _ = NativeMethods.UnhookWindowsHookEx(_mouseHook);
        _keyboardHook = InstallKeyboardHook();
        _mouseHook = InstallMouseHook();
        _diagnostics?.Count(_keyboardHook != 0 && _mouseHook != 0 ? KeyboardHookDiagnostic.HooksReinstalled : KeyboardHookDiagnostic.HookReinstallFailed);
        _handler.OnInputMissed();
    }

    /// <summary>
    /// Reports the callbacks' p99 and maximum since the start to the diagnostics, every report interval while callbacks
    /// came (ticket 075); outside any callback.
    /// </summary>
    private void ReportTimings()
    {
        if (_diagnostics is null || --_ticksToTimingReport > 0)
        {
            return;
        }

        _ticksToTimingReport = _timingReportTicks;
        Report(Timings, ref _keyboardCallbacksReported, KeyboardHookMetric.KeyboardCallbackP99, KeyboardHookMetric.KeyboardCallbackMax);
        Report(MouseTimings, ref _mouseCallbacksReported, KeyboardHookMetric.MouseCallbackP99, KeyboardHookMetric.MouseCallbackMax);

        void Report(CallbackTimingHistogram timings, ref long reported, KeyboardHookMetric p99, KeyboardHookMetric max)
        {
            long count = timings.Count;
            if (count == reported)
            {
                return;
            }

            reported = count;
            _diagnostics.RecordDuration(p99, timings.Percentile(0.99));
            _diagnostics.RecordDuration(max, timings.Max);
        }
    }

    /// <summary>Runs the posted work, in the order it was posted, including work posted while it runs.</summary>
    private void RunPostedWork()
    {
        while (_work.TryDequeue(out Action? work))
        {
            RunSafely(work);
        }
    }

    /// <summary>Runs work outside a callback; a fault is reported to the handler and never ends the thread.</summary>
    private void RunSafely(Action work)
    {
        try
        {
            work();
        }
        catch
        {
            try
            {
                _handler.OnFault();
            }
            catch
            {
                // The thread must survive: it owns the hook.
            }
        }
    }

    /// <summary>Hands a button going down to the handler; every mouse event is timed.</summary>
    private void OnMouseEvent(uint message)
    {
        long start = Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            _watchdog.HookEventSeen(TickCount());
            switch (_mouseButtons.Follow(message))
            {
                case MouseButtonChange.Down:
                    _handler.OnMouseButtonDown();
                    break;
                case MouseButtonChange.AllUp:
                    _handler.OnMouseButtonsUp();
                    break;
                default:
                    break;
            }
        }
        finally
        {
            MouseTimings.Record(Stopwatch.GetElapsedTime(start));
            CountAllocated(allocated);
        }
    }

    private HookAction OnKeyEvent(NativeMethods.LowLevelKeyboardInput* input)
    {
        long start = Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            _watchdog.HookEventSeen(TickCount());
            var keyEvent = new LowLevelKeyEvent(input->VirtualKey, input->ScanCode, (LowLevelKeyFlags)input->Flags, input->Time, input->ExtraInfo);
            return _handler.OnKeyEvent(in keyEvent);
        }
        finally
        {
            Timings.Record(Stopwatch.GetElapsedTime(start));
            CountAllocated(allocated);
        }
    }

    /// <summary>Adds what the callback allocated since <paramref name="before"/> (one writer, the hook thread).</summary>
    private void CountAllocated(long before)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0)
        {
            Volatile.Write(ref _allocatedBytes, _allocatedBytes + allocated);
        }
    }
}
