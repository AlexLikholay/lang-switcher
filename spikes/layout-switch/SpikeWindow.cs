using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace LayoutSwitchSpike;

/// <summary>What a self-test window does with <c>WM_INPUTLANGCHANGEREQUEST</c>.</summary>
internal enum WindowKind
{
    /// <summary>An Edit control has the focus; the request goes to it and on to <c>DefWindowProc</c>.</summary>
    Accepting,

    /// <summary>The top-level window has the focus itself and refuses the request (returns without <c>DefWindowProc</c>).</summary>
    Refusing,

    /// <summary>An Edit control has the focus; its top-level window refuses every request that reaches it.</summary>
    RefusingParent,
}

/// <summary>
/// A window of the self-test on a thread of its own, in the spike's process (as 013's test window): it counts the
/// <c>WM_INPUTLANGCHANGEREQUEST</c> and <c>WM_INPUTLANGCHANGE</c> its top-level window receives, so that the self-test
/// shows which path each way of switching takes.
/// </summary>
internal sealed unsafe class SpikeWindow : IDisposable
{
    private const string ClassName = "LayoutSwitchSpike.Window";
    private const uint TakeForegroundMessage = Native.WindowMessageApp + 17;

    private static readonly ConcurrentDictionary<nint, nint> _edits = new();
    private static readonly ConcurrentDictionary<nint, bool> _refusing = new();
    private static readonly Lock _registration = new();
    private static bool _registered;
    private static int _requests;
    private static int _changes;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _created = new();
    private readonly WindowKind _kind;
    private nint _window;
    private int _error;

    private SpikeWindow(WindowKind kind)
    {
        _kind = kind;
        _thread = new Thread(Run) { IsBackground = true, Name = $"Window {kind}" };
    }

    /// <summary>Requests and changes received by the self-test's top-level windows so far.</summary>
    internal static (int Requests, int Changes) Counters => (Volatile.Read(ref _requests), Volatile.Read(ref _changes));

    internal nint Handle => _window;

    internal uint ThreadId => Native.GetWindowThreadProcessId(_window, out _);

    internal string Name => _kind switch
    {
        WindowKind.Accepting => "accepting (Edit)",
        WindowKind.Refusing => "refusing (no child)",
        _ => "refusing parent (Edit)",
    };

    internal static SpikeWindow Open(WindowKind kind)
    {
        var window = new SpikeWindow(kind);
        window._thread.Start();
        if (!window._created.Wait(5000) || window._window == 0)
        {
            throw new InvalidOperationException($"The {kind} window could not be created (error {window._error}).");
        }

        return window;
    }

    /// <summary>Brings the window to the foreground with the focus on its Edit control, or itself; true when it is there.</summary>
    internal bool TakeForeground()
    {
        _ = Native.SendMessage(_window, TakeForegroundMessage, 0, 0);
        Thread.Sleep(200);
        return Native.GetForegroundWindow() == _window;
    }

    public void Dispose()
    {
        _ = Native.PostMessage(_window, Native.WindowMessageClose, 0, 0);
        _ = _thread.Join(2000);
        _created.Dispose();
    }

    private static void Register()
    {
        lock (_registration)
        {
            if (_registered)
            {
                return;
            }

            fixed (char* name = ClassName)
            {
                var windowClass = new Native.WindowClass
                {
                    Size = (uint)sizeof(Native.WindowClass),
                    WindowProcedure = &Procedure,
                    Instance = Native.GetModuleHandle(0),
                    Background = 6, // COLOR_WINDOW + 1
                    ClassName = name,
                };
                if (Native.RegisterClassEx(&windowClass) == 0)
                {
                    throw new InvalidOperationException($"RegisterClassEx failed (error {Marshal.GetLastPInvokeError()}).");
                }
            }

            _registered = true;
        }
    }

    private void Run()
    {
        try
        {
            Register();
            nint instance = Native.GetModuleHandle(0);
            nint window = Native.CreateWindowEx(
                0, ClassName, $"Spike 017: {Name}", Native.VisibleOverlappedWindow, 240, 240, 560, 140, 0, 0, instance, 0);
            if (window == 0)
            {
                _error = Marshal.GetLastPInvokeError();
                return;
            }

            if (_kind != WindowKind.Refusing)
            {
                _edits[window] = Native.CreateWindowEx(0, "EDIT", "", Native.ChildEdit, 10, 10, 520, 26, window, 1, instance, 0);
            }

            if (_kind != WindowKind.Accepting)
            {
                _refusing[window] = true;
            }

            _window = window;
        }
        finally
        {
            _created.Set();
        }

        Native.Message message;
        while (Native.GetMessage(&message, 0, 0, 0) > 0)
        {
            _ = Native.TranslateMessage(&message);
            _ = Native.DispatchMessage(&message);
        }
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case Native.WindowMessageInputLanguageChangeRequest:
                _ = Interlocked.Increment(ref _requests);
                if (_refusing.ContainsKey(window))
                {
                    return 0;
                }

                break;
            case Native.WindowMessageInputLanguageChange:
                _ = Interlocked.Increment(ref _changes);
                break;
            case Native.WindowMessageSetFocus when _edits.TryGetValue(window, out nint edit):
                _ = Native.SetFocus(edit);
                return 0;
            case TakeForegroundMessage:
                TakeForeground(window);
                return 0;
            case Native.WindowMessageDestroy:
                _ = _edits.TryRemove(window, out _);
                _ = _refusing.TryRemove(window, out _);
                Native.PostQuitMessage(0);
                return 0;
            default:
                break;
        }

        return Native.DefWindowProc(window, message, wParam, lParam);
    }

    /// <summary>
    /// Windows lets only the foreground process change the foreground; a thread that shares the foreground thread's
    /// input state may (as 013's test window does it). Runs on the window's thread.
    /// </summary>
    private static void TakeForeground(nint window)
    {
        uint own = Native.GetCurrentThreadId();
        uint foreground = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out _);
        bool attached = foreground != 0 && foreground != own && Native.AttachThreadInput(own, foreground, doAttach: true);
        try
        {
            _ = Native.BringWindowToTop(window);
            _ = Native.SetForegroundWindow(window);
            _ = Native.SetFocus(_edits.TryGetValue(window, out nint edit) ? edit : window);
        }
        finally
        {
            if (attached)
            {
                _ = Native.AttachThreadInput(own, foreground, doAttach: false);
            }
        }
    }
}
