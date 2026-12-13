using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.Tests.Shared;

/// <summary>A key as a window received it: the scan code and direction of a key message.</summary>
/// <param name="Code">The scan code of the message, extended flag included.</param>
/// <param name="Direction">Key-down (also auto-repeat) or key-up.</param>
internal readonly record struct ReceivedKey(ScanCode Code, KeyDirection Direction);

/// <summary>The Edit control a test window may hold (ticket 013): it then has the keyboard focus and gets the keys.</summary>
internal enum TestEdit
{
    /// <summary>No Edit control: the window itself gets the keys and records them.</summary>
    None,

    /// <summary>A single-line Edit control.</summary>
    SingleLine,

    /// <summary>A multiline Edit control, in which Enter starts a new line.</summary>
    MultiLine,

    /// <summary>A single-line Edit control with <c>ES_PASSWORD</c>: a password field (ticket 070).</summary>
    Password,

    /// <summary>
    /// A single-line Edit control created by a thread of its own, as the text control of Notepad on Windows 11 is (ticket
    /// 015, ADR-0031): the keyboard focus, and the keyboard layout the keys are typed in, are that thread's.
    /// </summary>
    SingleLineOnItsOwnThread,

    /// <summary>A single-line RichEdit control (<c>RICHEDIT50W</c>), which has a UI Automation provider of its own (ticket 071).</summary>
    RichEdit,

    /// <summary>A multiline RichEdit control (<c>RICHEDIT50W</c>), in which Enter starts a new paragraph (ticket 072).</summary>
    MultiLineRichEdit,
}

/// <summary>
/// A top-level window in the foreground, on a thread of its own, that records the key messages and characters it
/// receives (ticket 011), or holds a focused Edit control whose text tests read back (ticket 013), possibly created by
/// another thread (ticket 015). Injected input goes to the foreground window, so every test that sends keys sends them
/// here.
/// </summary>
internal sealed unsafe class TestWindow : IDisposable
{
    private const uint ActivateLayoutMessage = TestInterop.WindowMessageApp + 1;
    private const uint CapsLockMessage = TestInterop.WindowMessageApp + 2;
    private const uint TakeForegroundMessage = TestInterop.WindowMessageApp + 3;

    /// <summary>Wakes the Edit control's own thread for the work queued for it.</summary>
    private const uint EditWorkMessage = TestInterop.WindowMessageApp + 4;

    /// <summary>Blocks the window's thread for the milliseconds in its <c>wParam</c> (ticket 071).</summary>
    private const uint HangMessage = TestInterop.WindowMessageApp + 5;

    [ThreadStatic]
    private static TestWindow? _current;

    private readonly TestEdit _editKind;
    private readonly Thread _thread;
    private readonly TaskCompletionSource<nint> _created = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<nint> _editCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentQueue<Action> _editWork = new();
    private readonly Lock _lock = new();
    private readonly List<ReceivedKey> _keys = [];
    private readonly StringBuilder _text = new();
    private readonly ManualResetEventSlim _hanging = new();
    private Thread? _editThread;
    private nint _edit;
    private uint _threadId;
    private uint _editThreadId;
    private bool _rejectsLayoutRequests;
    private int _hangOnFocusMilliseconds;
    private int _layoutRequests;
    private bool _disposed;

    private TestWindow(TestEdit edit)
    {
        _editKind = edit;
        _thread = new Thread(Run) { IsBackground = true, Name = "Test window" };
    }

    /// <summary>The window handle.</summary>
    internal nint Handle { get; private set; }

    /// <summary>The window's Edit control; 0 without one.</summary>
    internal nint EditHandle => Volatile.Read(ref _edit);

    /// <summary>The active layout of the thread of the window's Edit control: the window's own thread unless the control has one.</summary>
    internal Hkl EditLayout => Hkl.FromHandle(NativeMethods.GetKeyboardLayout(_editThread is null ? _threadId : _editThreadId));

    /// <summary>The text of the window's Edit control (<c>WM_GETTEXT</c>).</summary>
    internal string EditText
    {
        get
        {
            int length = (int)TestInterop.SendMessage(_edit, TestInterop.WindowMessageGetTextLength, 0, 0);
            char[] buffer = new char[length + 1];
            fixed (char* text = buffer)
            {
                int copied = (int)TestInterop.SendMessage(_edit, TestInterop.WindowMessageGetText, (nuint)buffer.Length, (nint)text);
                return new string(buffer, 0, copied);
            }
        }
    }

    /// <summary>
    /// Whether the window refuses requests to switch its layout (<c>WM_INPUTLANGCHANGEREQUEST</c>), as an application
    /// that does not pass them to <c>DefWindowProc</c> does.
    /// </summary>
    internal bool RejectsLayoutRequests
    {
        get => Volatile.Read(ref _rejectsLayoutRequests);
        set => Volatile.Write(ref _rejectsLayoutRequests, value);
    }

    /// <summary>
    /// Takes the foreground and the focus, and then hangs (ticket 070): the window's thread blocks for
    /// <paramref name="duration"/> as soon as the window receives the focus, so a UI Automation client that asks it about
    /// the new focus gets no answer meanwhile, however it asks. Returns once the window is in the foreground, without
    /// waiting for the hang to end.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window did not take the foreground.</exception>
    internal void TakeForegroundAndHang(TimeSpan duration)
    {
        Volatile.Write(ref _hangOnFocusMilliseconds, (int)duration.TotalMilliseconds);
        _ = TestInterop.PostMessage(Handle, TakeForegroundMessage, 0, 0);
        if (!SpinWait.SpinUntil(() => TestInterop.GetForegroundWindow() == Handle, TimeSpan.FromSeconds(2)))
        {
            throw new InvalidOperationException("The test window could not take the foreground (ADR-0020).");
        }
    }

    /// <summary>
    /// Sets the text of the window's Edit control as the application would (<c>WM_SETTEXT</c>) and puts the caret at its
    /// end (ticket 071).
    /// </summary>
    internal void SetEditText(string text)
    {
        fixed (char* chars = text)
        {
            _ = TestInterop.SendMessage(_edit, TestInterop.WindowMessageSetText, 0, (nint)chars);
        }

        _ = TestInterop.SendMessage(_edit, TestInterop.EditSetSelection, (nuint)text.Length, text.Length);
    }

    /// <summary>Selects <paramref name="length"/> characters of the Edit control's text from <paramref name="start"/> (<c>EM_SETSEL</c>; ticket 072).</summary>
    internal void SelectEditText(int start, int length) =>
        _ = TestInterop.SendMessage(_edit, TestInterop.EditSetSelection, (nuint)start, start + length);

    /// <summary>
    /// Blocks the window's thread, which owns its Edit control, for <paramref name="duration"/> (ticket 071): a UI
    /// Automation client that asks the control anything meanwhile gets no answer. Returns once the thread blocks.
    /// </summary>
    internal void Hang(TimeSpan duration)
    {
        _hanging.Reset();
        _ = TestInterop.PostMessage(Handle, HangMessage, (nuint)duration.TotalMilliseconds, 0);
        if (!_hanging.Wait(TimeSpan.FromSeconds(2)))
        {
            throw new InvalidOperationException("The test window's thread did not start to hang.");
        }
    }

    /// <summary>How many requests to switch its layout the window received.</summary>
    internal int LayoutRequests => Volatile.Read(ref _layoutRequests);

    /// <summary>The active layout of the window's thread.</summary>
    internal Hkl ActiveLayout => Hkl.FromHandle(NativeMethods.GetKeyboardLayout(_threadId));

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
    /// <param name="edit">The Edit control the window holds, which then has the focus.</param>
    /// <exception cref="InvalidOperationException">The window could not take the foreground (no interactive desktop).</exception>
    internal static TestWindow Open(TestEdit edit = TestEdit.None)
    {
        var window = new TestWindow(edit);
        window._thread.Start();
        window.Handle = window._created.Task.GetAwaiter().GetResult();
        try
        {
            if (edit == TestEdit.SingleLineOnItsOwnThread)
            {
                window.StartEditThread();
            }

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
        IReadOnlyList<ReceivedKey> Received() => KeysSent(Keys, codes);
        _ = SpinWait.SpinUntil(() => Received().Count >= sent.Count, timeout);
        return Received();
    }

    /// <summary>
    /// The key messages of <paramref name="codes"/> among <paramref name="received"/>, in order, without AltGr's
    /// synthetic Left Ctrl key-up: a Left Ctrl up with no Left Ctrl down before it. Windows sends it when the window
    /// takes the foreground while its thread's layout has AltGr, as a new thread's has where the session's default
    /// layout is Ukrainian (Enhanced) (ticket 011). An orphan key-up of any other key is kept, so a test still sees it.
    /// </summary>
    internal static IReadOnlyList<ReceivedKey> KeysSent(IEnumerable<ReceivedKey> received, ICollection<ScanCode> codes)
    {
        var leftCtrl = new ScanCode(0x1D, IsExtended: false);
        bool leftCtrlDown = false;
        List<ReceivedKey> kept = [];
        foreach (ReceivedKey key in received.Where(key => codes.Contains(key.Code)))
        {
            if (key.Code == leftCtrl)
            {
                if (key.Direction == KeyDirection.Up && !leftCtrlDown)
                {
                    continue;
                }

                leftCtrlDown = key.Direction == KeyDirection.Down;
            }

            kept.Add(key);
        }

        return kept;
    }

    /// <summary>Waits until the Edit control's text is <paramref name="expected"/>; its text then, or at the timeout.</summary>
    internal string WaitForEditText(string expected, TimeSpan timeout)
    {
        _ = SpinWait.SpinUntil(() => EditText == expected, timeout);
        return EditText;
    }

    /// <summary>Activates a layout on the window's thread, as the user would in this window.</summary>
    /// <returns>The layout that was active before.</returns>
    internal nint ActivateLayout(nint hkl) => TestInterop.SendMessage(Handle, ActivateLayoutMessage, 0, hkl);

    /// <summary>
    /// Activates a layout on the thread of the window's Edit control, as the user's switch hotkey does while they type in
    /// it (ticket 015): on the window's own thread unless the control has one.
    /// </summary>
    /// <returns>The layout that was active there before.</returns>
    internal nint ActivateEditLayout(nint hkl)
    {
        if (_editThread is null)
        {
            return ActivateLayout(hkl);
        }

        var activated = new TaskCompletionSource<nint>(TaskCreationOptions.RunContinuationsAsynchronously);
        _editWork.Enqueue(() => activated.SetResult(TestInterop.ActivateKeyboardLayout(hkl, 0)));
        _ = NativeMethods.PostThreadMessage(_editThreadId, EditWorkMessage, 0, 0);
        return activated.Task.GetAwaiter().GetResult();
    }

    /// <summary>Closes the window and ends its thread, and the Edit control's thread if it has one.</summary>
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

        // Destroying the window destroys the Edit control too, through the messages its thread reads until it quits.
        _thread.Join();
        if (_editThread is not null)
        {
            _ = NativeMethods.PostThreadMessage(_editThreadId, NativeMethods.QuitMessage, 0, 0);
            _editThread.Join();
        }

        _hanging.Dispose();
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
        _threadId = NativeMethods.GetCurrentThreadId();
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

        if (_editKind is TestEdit.RichEdit or TestEdit.MultiLineRichEdit)
        {
            // RICHEDIT50W is registered by Msftedit.dll, loaded once for the process.
            if (TestInterop.LoadLibrary("Msftedit.dll") == 0)
            {
                _created.SetException(new InvalidOperationException($"Msftedit.dll could not be loaded ({Marshal.GetLastPInvokeError()})."));
                return;
            }

            _edit = TestInterop.CreateWindowEx(
                0, "RICHEDIT50W", string.Empty,
                TestInterop.VisibleBorderedChild | (_editKind == TestEdit.MultiLineRichEdit ? TestInterop.EditMultiLine : TestInterop.EditAutoHorizontalScroll),
                8, 8, 448, _editKind == TestEdit.MultiLineRichEdit ? 96 : 24,
                handle, 1, instance, 0);
            if (_edit == 0)
            {
                _created.SetException(new InvalidOperationException($"CreateWindowEx failed for the RichEdit control ({Marshal.GetLastPInvokeError()})."));
                return;
            }

            _ = TestInterop.SetFocus(_edit);
        }
        else if (_editKind is TestEdit.SingleLine or TestEdit.MultiLine or TestEdit.Password)
        {
            uint style = TestInterop.VisibleBorderedChild | _editKind switch
            {
                TestEdit.MultiLine => TestInterop.EditMultiLine,
                TestEdit.Password => TestInterop.EditAutoHorizontalScroll | TestInterop.EditPassword,
                _ => TestInterop.EditAutoHorizontalScroll,
            };
            int height = _editKind == TestEdit.MultiLine ? 96 : 24;
            _edit = TestInterop.CreateWindowEx(0, "EDIT", string.Empty, style, 8, 8, 448, height, handle, 1, instance, 0);
            if (_edit == 0)
            {
                _created.SetException(new InvalidOperationException($"CreateWindowEx failed for the Edit control ({Marshal.GetLastPInvokeError()})."));
                return;
            }

            // The window was activated while it was created, before the Edit control existed.
            _ = TestInterop.SetFocus(_edit);
        }

        _created.SetResult(handle);
        while (NativeMethods.GetMessage(out NativeMethods.Message message, 0, 0, 0) > 0)
        {
            _ = TestInterop.TranslateMessage(&message);
            _ = TestInterop.DispatchMessage(&message);
        }

        _ = TestInterop.UnregisterClass(className, instance);
    }

    /// <summary>
    /// Creates the Edit control on a thread of its own, while the window's thread reads its messages: creating a child
    /// window sends messages to its parent. Windows attaches the input of the two threads, so the control can take the
    /// focus of the window, and its thread then gets the keys.
    /// </summary>
    private void StartEditThread()
    {
        _editThread = new Thread(RunEdit) { IsBackground = true, Name = "Test window's Edit control" };
        _editThread.Start();
        Volatile.Write(ref _edit, _editCreated.Task.GetAwaiter().GetResult());
    }

    private void RunEdit()
    {
        _editThreadId = NativeMethods.GetCurrentThreadId();
        nint edit = TestInterop.CreateWindowEx(
            0, "EDIT", string.Empty, TestInterop.VisibleBorderedChild | TestInterop.EditAutoHorizontalScroll, 8, 8, 448, 24, Handle, 1,
            NativeMethods.GetModuleHandle(null), 0);
        if (edit == 0)
        {
            _editCreated.SetException(new InvalidOperationException($"CreateWindowEx failed for the Edit control's thread ({Marshal.GetLastPInvokeError()})."));
            return;
        }

        // The window took the focus when it was activated, before the control existed; the threads share their input now.
        _ = TestInterop.SetFocus(edit);
        _editCreated.SetResult(edit);
        while (NativeMethods.GetMessage(out NativeMethods.Message message, 0, 0, 0) > 0)
        {
            if (message.Window == 0 && message.Id == EditWorkMessage)
            {
                while (_editWork.TryDequeue(out Action? work))
                {
                    work();
                }

                continue;
            }

            _ = TestInterop.TranslateMessage(&message);
            _ = TestInterop.DispatchMessage(&message);
        }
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
            case TestInterop.WindowMessageSetFocus when Volatile.Read(ref _hangOnFocusMilliseconds) > 0:
                Thread.Sleep(Interlocked.Exchange(ref _hangOnFocusMilliseconds, 0));
                break;
            case TestInterop.WindowMessageSetFocus when _edit != 0:
                // The window takes the foreground, and so the focus, as soon as it is created: the Edit control takes it on.
                _ = TestInterop.SetFocus(_edit);
                return 0;
            case TestInterop.WindowMessageInputLanguageChangeRequest:
                _ = Interlocked.Increment(ref _layoutRequests);
                if (RejectsLayoutRequests)
                {
                    return 0;
                }

                break;
            case ActivateLayoutMessage:
                return TestInterop.ActivateKeyboardLayout(lParam, 0);
            case CapsLockMessage:
                return TestInterop.GetKeyState(TestInterop.VirtualKeyCapital) & 1;
            case TakeForegroundMessage:
                TakeForeground(window);
                return 0;
            case HangMessage:
                _hanging.Set();
                Thread.Sleep((int)wParam);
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
            _ = TestInterop.SetFocus(_edit != 0 ? _edit : window);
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
