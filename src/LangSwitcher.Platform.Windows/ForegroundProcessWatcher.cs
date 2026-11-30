using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 removes it once the focus provider of ticket 070 exists): the image file name of
/// the foreground window's process, and a notification when another window takes the foreground. A thread of its own
/// sets a WinEvent hook for <c>EVENT_SYSTEM_FOREGROUND</c> and retrieves messages, inside which Windows calls the hook.
/// </summary>
public sealed unsafe class ForegroundProcessWatcher : IDisposable
{
    /// <summary>Enough for the paths of nearly every process; a longer one is read again into a buffer of the Win32 maximum.</summary>
    private const int UsualPathLength = 1_024;

    /// <summary>The longest path Win32 knows, in characters.</summary>
    private const int LongestPathLength = 32_767;

    /// <summary>The watcher whose thread this is: Windows calls an out-of-context WinEvent hook on the thread that set it.</summary>
    [ThreadStatic]
    private static ForegroundProcessWatcher? _current;

    private readonly Thread _thread;
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;
    private int _disposed;

    /// <summary>Starts watching the foreground; returns once the WinEvent hook is set.</summary>
    /// <exception cref="Win32Exception">Windows did not set the hook.</exception>
    public ForegroundProcessWatcher()
    {
        // The tracer's arming follows the foreground through this thread: it must not wait behind ordinary work.
        _thread = new Thread(Run) { IsBackground = true, Name = "Foreground watcher (tracer)", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
        _started.Task.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Raised on the watcher's thread after another window took the foreground. Read the foreground again in the handler
    /// (<see cref="ReadForegroundProcessName"/>): it may have changed once more. An exception a handler throws is dropped.
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>The image file name of the foreground window's process, e.g. <c>Notepad.exe</c>; read from Windows now.</summary>
    /// <returns>The name; <see langword="null"/> without a foreground window or when the process cannot be read.</returns>
    public static string? ReadForegroundProcessName()
    {
        nint window = NativeMethods.GetForegroundWindow();
        uint processId = 0;
        if (window == 0 || NativeMethods.GetWindowThreadProcessId(window, (nint)(&processId)) == 0 || processId == 0)
        {
            return null;
        }

        nint process = NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, bInheritHandle: false, processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            string? path = ImagePathOf(process, stackalloc char[UsualPathLength]) ?? ImagePathOf(process, new char[LongestPathLength]);
            return path is null ? null : Path.GetFileName(path);
        }
        finally
        {
            _ = NativeMethods.CloseHandle(process);
        }
    }

    /// <summary>Stops watching: removes the hook and ends the thread; no <see cref="Changed"/> follows when it returns.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _ = NativeMethods.PostThreadMessage(_threadId, NativeMethods.QuitMessage, 0, 0);
        _thread.Join();
    }

    /// <summary>The image path of a process, or <see langword="null"/> when it does not fit the buffer or cannot be read.</summary>
    private static string? ImagePathOf(nint process, Span<char> buffer)
    {
        uint length = (uint)buffer.Length;
        fixed (char* characters = buffer)
        {
            return NativeMethods.QueryFullProcessImageName(process, 0, characters, &length) ? new string(characters, 0, (int)length) : null;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnWinEvent(nint hook, uint winEvent, nint window, int objectId, int childId, uint eventThread, uint eventTime)
    {
        try
        {
            ForegroundProcessWatcher? watcher = _current;
            watcher?.Changed?.Invoke(watcher, EventArgs.Empty);
        }
        catch
        {
            // An exception escaping into Windows would end the process; the subscriber reads the foreground again next time.
        }
    }

    private void Run()
    {
        // A thread gets its message queue with its first message call; from then on WM_QUIT can be posted to it.
        _ = NativeMethods.PeekMessage(out _, 0, NativeMethods.FirstUserMessage, NativeMethods.FirstUserMessage, NativeMethods.PeekNoRemove);
        _threadId = NativeMethods.GetCurrentThreadId();
        _current = this;
        nint hook = NativeMethods.SetWinEventHook(
            NativeMethods.ForegroundWinEvent, NativeMethods.ForegroundWinEvent, 0, &OnWinEvent, 0, 0, NativeMethods.WinEventOutOfContext);
        if (hook == 0)
        {
            _current = null;
            _started.SetException(new Win32Exception(Marshal.GetLastPInvokeError(), "Windows did not set the foreground WinEvent hook."));
            return;
        }

        _started.SetResult();
        try
        {
            // Windows calls the hook inside GetMessage; the only message posted to this thread is WM_QUIT.
            while (NativeMethods.GetMessage(out _, 0, 0, 0) > 0)
            {
            }
        }
        finally
        {
            _ = NativeMethods.UnhookWinEvent(hook);
            _current = null;
        }
    }
}
