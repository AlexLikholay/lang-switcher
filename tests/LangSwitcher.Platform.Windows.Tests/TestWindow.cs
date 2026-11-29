using System.Runtime.InteropServices;
using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>A key as a window received it: the scan code and direction of a key message.</summary>
/// <param name="Code">The scan code of the message, extended flag included.</param>
/// <param name="Direction">Key-down (also auto-repeat) or key-up.</param>
internal readonly record struct ReceivedKey(ScanCode Code, KeyDirection Direction);

/// <summary>
/// A top-level window in the foreground, on a thread of its own, that records the key messages and characters it
/// receives (ticket 011). Injected input goes to the foreground window, so every test that sends keys sends them here.
/// </summary>
internal sealed unsafe class TestWindow : IDisposable
{
    private const uint ActivateLayoutMessage = TestInterop.WindowMessageApp + 1;
    private const uint CapsLockMessage = TestInterop.WindowMessageApp + 2;
    private const uint TakeForegroundMessage = TestInterop.WindowMessageApp + 3;

    [ThreadStatic]
    private static TestWindow? _current;

    private readonly Thread _thread;
    private readonly TaskCompletionSource<nint> _created = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _lock = new();
    private readonly List<ReceivedKey> _keys = [];
    private readonly StringBuilder _text = new();
    private bool _disposed;

    private TestWindow() => _thread = new Thread(Run) { IsBackground = true, Name = "Test window" };

    /// <summary>The window handle.</summary>
    internal nint Handle { get; private set; }

    /// <summary>
    /// The key messages received so far, in order, whatever key they are for; a key-down message with a repeat count
    /// counts as that many key-downs.
    /// </summary>
    internal IReadOnlyList<ReceivedKey> Keys
    {
        get
        {
            lock (_lock)
            {
                return [.. _keys];
            }
        }
    }

    /// <summary>The characters received so far (<c>WM_CHAR</c>).</summary>
    internal string Text
    {
        get
        {
            lock (_lock)
            {
                return _text.ToString();
            }
        }
    }

    /// <summary>
    /// The Caps Lock toggle as the window's thread sees it. Read it only once the window has received every key sent:
    /// the question is answered before key messages that are still queued.
    /// </summary>
    internal bool CapsLockOn => TestInterop.SendMessage(Handle, CapsLockMessage, 0, 0) != 0;

    /// <summary>Opens the window and brings it to the foreground.</summary>
    /// <exception cref="InvalidOperationException">The window could not take the foreground (no interactive desktop).</exception>
    internal static TestWindow Open()
    {
        var window = new TestWindow();
        window._thread.Start();
        window.Handle = window._created.Task.GetAwaiter().GetResult();
        try
        {
            window.EnsureForeground();
        }
        catch
        {
            window.Dispose();
            throw;
        }

        return window;
    }

    /// <summary>Brings the window back to the foreground if it lost it; fails if it cannot.</summary>
    /// <exception cref="InvalidOperationException">The window is not in the foreground afterwards.</exception>
    internal void EnsureForeground()
    {
        if (TestInterop.GetForegroundWindow() == Handle)
        {
            return;
        }

        _ = TestInterop.SendMessage(Handle, TakeForegroundMessage, 0, 0);
        if (TestInterop.GetForegroundWindow() != Handle)
        {
            throw new InvalidOperationException(
                "The test window could not take the foreground. RequiresDesktop tests need an unlocked interactive "
                + "session; keep hands off the keyboard and mouse while they run (ADR-0020).");
        }
    }

    /// <summary>
    /// Waits until the window has received the keys a test sent, and returns the key messages of those keys, in order.
    /// Key messages of other keys are left out: Windows sends AltGr's synthetic Left Ctrl when the foreground changes.
    /// </summary>
    internal IReadOnlyList<ReceivedKey> WaitForKeys(IReadOnlyCollection<TestKey> sent, TimeSpan timeout)
    {
        HashSet<ScanCode> codes = [.. sent.Select(key => key.Code)];
        List<ReceivedKey> Received() => [.. Keys.Where(key => codes.Contains(key.Code))];
        _ = SpinWait.SpinUntil(() => Received().Count >= sent.Count, timeout);
        return Received();
    }

    /// <summary>Activates a layout on the window's thread, as the user would in this window.</summary>
    /// <returns>The layout that was active before.</returns>
    internal nint ActivateLayout(nint hkl) => TestInterop.SendMessage(Handle, ActivateLayoutMessage, 0, hkl);

    /// <summary>Closes the window and ends its thread.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Handle != 0)
        {
            _ = TestInterop.PostMessage(Handle, TestInterop.WindowMessageClose, 0, 0);
        }

        _thread.Join();
    }

    [UnmanagedCallersOnly]
    private static nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam)
    {
        try
        {
            return _current?.OnMessage(window, message, wParam, lParam) ?? TestInterop.DefWindowProc(window, message, wParam, lParam);
        }
        catch
        {
            // Nothing may escape into Windows; a failed test window shows up as missing keys.
            return 0;
        }
    }

    private static ScanCode ScanCodeOf(nint lParam) => new((byte)(lParam >> 16), IsExtended: ((lParam >> 24) & 1) != 0);

    private static KeyDirection DirectionOf(nint lParam) => ((lParam >> 31) & 1) != 0 ? KeyDirection.Up : KeyDirection.Down;

    /// <summary>How many key presses a key or character message stands for: its repeat count, at least one.</summary>
    private static int RepeatCountOf(nint lParam) => Math.Max((int)(lParam & 0xFFFF), 1);

    private void Run()
    {
        _current = this;
        string className = "LangSwitcher.Tests." + Guid.NewGuid().ToString("N");
        nint instance = NativeMethods.GetModuleHandle(null);
        fixed (char* name = className)
        {
            var windowClass = new TestInterop.WindowClass
            {
                Size = (uint)sizeof(TestInterop.WindowClass),
                WindowProcedure = &WindowProcedure,
                Instance = instance,
                ClassName = name,
            };
            if (TestInterop.RegisterClassEx(&windowClass) == 0)
            {
                _created.SetException(new InvalidOperationException($"RegisterClassEx failed ({Marshal.GetLastPInvokeError()})."));
                return;
            }
        }

        nint handle = TestInterop.CreateWindowEx(
            TestInterop.ExtendedStyleTopmost, className, "Lang Switcher test window", TestInterop.VisibleOverlappedWindow,
            100, 100, 480, 160, 0, 0, instance, 0);
        if (handle == 0)
        {
            _created.SetException(new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastPInvokeError()})."));
            return;
        }

        _created.SetResult(handle);
        while (NativeMethods.GetMessage(out NativeMethods.Message message, 0, 0, 0) > 0)
        {
            _ = TestInterop.TranslateMessage(&message);
            _ = TestInterop.DispatchMessage(&message);
        }

        _ = TestInterop.UnregisterClass(className, instance);
    }

    private nint OnMessage(nint window, uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case TestInterop.WindowMessageKeyDown or TestInterop.WindowMessageKeyUp
                or TestInterop.WindowMessageSysKeyDown or TestInterop.WindowMessageSysKeyUp:
                lock (_lock)
                {
                    // Windows merges repeated key-downs the window has not read yet into one message (ticket 012).
                    _keys.AddRange(Enumerable.Repeat(new ReceivedKey(ScanCodeOf(lParam), DirectionOf(lParam)), RepeatCountOf(lParam)));
                }

                break;
            case TestInterop.WindowMessageChar:
                lock (_lock)
                {
                    _ = _text.Append((char)wParam, RepeatCountOf(lParam));
                }

                return 0;
            case ActivateLayoutMessage:
                return TestInterop.ActivateKeyboardLayout(lParam, 0);
            case CapsLockMessage:
                return TestInterop.GetKeyState(TestInterop.VirtualKeyCapital) & 1;
            case TakeForegroundMessage:
                TakeForeground(window);
                return 0;
            case TestInterop.WindowMessageDestroy:
                TestInterop.PostQuitMessage(0);
                return 0;
        }

        return TestInterop.DefWindowProc(window, message, wParam, lParam);
    }

    /// <summary>
    /// Windows lets only the foreground process change the foreground; a thread that shares the foreground thread's
    /// input state may. Runs on the window's thread.
    /// </summary>
    private void TakeForeground(nint window)
    {
        uint own = NativeMethods.GetCurrentThreadId();
        uint foreground = TestInterop.GetWindowThreadProcessId(TestInterop.GetForegroundWindow(), 0);
        bool attached = foreground != 0 && foreground != own && TestInterop.AttachThreadInput(own, foreground, doAttach: true);
        try
        {
            _ = TestInterop.BringWindowToTop(window);
            _ = TestInterop.SetForegroundWindow(window);
            _ = TestInterop.SetFocus(window);
        }
        finally
        {
            if (attached)
            {
                _ = TestInterop.AttachThreadInput(own, foreground, doAttach: false);
            }
        }
    }
}
