using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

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

    /// <summary>The thread's watchdog timer fired. Called outside any hook callback.</summary>
    void OnTimer();

    /// <summary>Work posted to the thread, or <see cref="OnTimer"/>, threw. The thread keeps running.</summary>
    void OnFault();

    /// <summary>The thread is about to remove the hook and end; the hook still sees input.</summary>
    void OnStopping();
}

/// <summary>
/// The hook thread (ARCHITECTURE §4.1, ADR-0016): a thread of its own that installs <c>WH_KEYBOARD_LL</c> and waits for
/// the messages through which Windows calls the hook, for work posted to it and for its watchdog timer. The callback
/// hands each event to the handler, times it, and passes the key on with <c>CallNextHookEx</c> unless the handler
/// swallows it. Posted work and the timer run outside any callback, so that they may call <c>SendInput</c>: the hook
/// then sees those events inside the call, on this thread (measured in ticket 012).
/// </summary>
internal sealed unsafe class HookThread : IDisposable
{
    /// <summary>Wakes the thread for posted work.</summary>
    private const uint WorkMessage = NativeMethods.FirstApplicationMessage;

    /// <summary>The hook thread whose thread this is: Windows calls a low-level hook on the thread that installed it.</summary>
    [ThreadStatic]
    private static HookThread? _current;

    private readonly IHookThreadHandler _handler;
    private readonly HighResolutionTimer? _timer;
    private readonly ConcurrentQueue<Action> _work = new();

    /// <summary>Taken to post work, and once by the thread when it stops taking work; never inside a callback.</summary>
    private readonly Lock _posting = new();

    private readonly Thread _thread;
    private readonly TaskCompletionSource _installed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;
    private bool _stopped;
    private int _disposed;

    private HookThread(IHookThreadHandler handler, HighResolutionTimer? timer)
    {
        _handler = handler;
        _timer = timer;

        // Windows holds every key until the callback returns, so the thread must get the processor at once.
        _thread = new Thread(Run) { IsBackground = true, Name = "Keyboard hook", Priority = ThreadPriority.Highest };
    }

    /// <summary>How long the callbacks took, from the event to the hand-over to <c>CallNextHookEx</c> or the swallow.</summary>
    internal CallbackTimingHistogram Timings { get; } = new();

    /// <summary>Starts the thread and returns once the hook is installed.</summary>
    /// <param name="handler">What handles the key events, the timer and the posted work's faults.</param>
    /// <param name="timer">The timer the thread waits on and reports to <see cref="IHookThreadHandler.OnTimer"/>, if any.</param>
    /// <exception cref="Win32Exception">Windows did not install the hook.</exception>
    internal static HookThread Start(IHookThreadHandler handler, HighResolutionTimer? timer = null)
    {
        var hook = new HookThread(handler, timer);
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
        nint hook = NativeMethods.SetWindowsHookEx(NativeMethods.LowLevelKeyboardHook, &Callback, NativeMethods.GetModuleHandle(null), 0);
        if (hook == 0)
        {
            _installed.SetException(new Win32Exception(Marshal.GetLastPInvokeError(), "Windows did not install the keyboard hook."));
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
            _ = NativeMethods.UnhookWindowsHookEx(hook);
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
            }

            RunPostedWork();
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

    private HookAction OnKeyEvent(NativeMethods.LowLevelKeyboardInput* input)
    {
        long start = Stopwatch.GetTimestamp();
        try
        {
            var keyEvent = new LowLevelKeyEvent(input->VirtualKey, input->ScanCode, (LowLevelKeyFlags)input->Flags, input->Time, input->ExtraInfo);
            return _handler.OnKeyEvent(in keyEvent);
        }
        finally
        {
            Timings.Record(Stopwatch.GetElapsedTime(start));
        }
    }
}
