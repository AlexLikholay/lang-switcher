using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>Handles one low-level key event on the hook thread. It may throw: the hook thread swallows it and passes the key on.</summary>
internal delegate void LowLevelKeyEventHandler(in LowLevelKeyEvent keyEvent);

/// <summary>
/// The hook thread (ARCHITECTURE §4.1, ADR-0016): a thread of its own that installs <c>WH_KEYBOARD_LL</c> and runs the
/// message loop through which Windows calls the hook. The callback hands each event to the handler, times it, and
/// always passes the key on with <c>CallNextHookEx</c>; nothing is held or swallowed yet (the input gate, ticket 012).
/// </summary>
internal sealed unsafe class HookThread : IDisposable
{
    /// <summary>The hook thread whose thread this is: Windows calls a low-level hook on the thread that installed it.</summary>
    [ThreadStatic]
    private static HookThread? _current;

    private readonly LowLevelKeyEventHandler _onKeyEvent;
    private readonly Thread _thread;
    private readonly TaskCompletionSource _installed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;
    private int _disposed;

    private HookThread(LowLevelKeyEventHandler onKeyEvent)
    {
        _onKeyEvent = onKeyEvent;

        // Windows holds every key until the callback returns, so the thread must get the processor at once.
        _thread = new Thread(Run) { IsBackground = true, Name = "Keyboard hook", Priority = ThreadPriority.Highest };
    }

    /// <summary>How long the callbacks took, from the event to the hand-over to <c>CallNextHookEx</c>.</summary>
    internal CallbackTimingHistogram Timings { get; } = new();

    /// <summary>Starts the thread and returns once the hook is installed.</summary>
    /// <exception cref="Win32Exception">Windows did not install the hook.</exception>
    internal static HookThread Start(LowLevelKeyEventHandler onKeyEvent)
    {
        var hook = new HookThread(onKeyEvent);
        hook._thread.Start();
        hook._installed.Task.GetAwaiter().GetResult();
        return hook;
    }

    /// <summary>Removes the hook and ends the thread; no handler call is running or follows when it returns.</summary>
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
            if (code >= 0)
            {
                _current?.OnKeyEvent((NativeMethods.LowLevelKeyboardInput*)lParam);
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
            // Windows calls the hook from inside GetMessage. The loop ends with WM_QUIT (0), or -1 on an error.
            while (NativeMethods.GetMessage(out _, 0, 0, 0) > 0)
            {
            }
        }
        finally
        {
            _ = NativeMethods.UnhookWindowsHookEx(hook);
            _current = null;
        }
    }

    private void OnKeyEvent(NativeMethods.LowLevelKeyboardInput* input)
    {
        long start = Stopwatch.GetTimestamp();
        try
        {
            var keyEvent = new LowLevelKeyEvent(input->VirtualKey, input->ScanCode, (LowLevelKeyFlags)input->Flags, input->Time, input->ExtraInfo);
            _onKeyEvent(in keyEvent);
        }
        finally
        {
            Timings.Record(Stopwatch.GetElapsedTime(start));
        }
    }
}
