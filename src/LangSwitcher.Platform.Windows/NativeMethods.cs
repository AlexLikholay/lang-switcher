using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace LangSwitcher.Platform.Windows;

/// <summary>The Win32 functions this assembly calls, and their constants.</summary>
internal static partial class NativeMethods
{
    /// <summary><c>LoadKeyboardLayout</c>: do not tell the shell, so that loading a layout for a capture stays quiet.</summary>
    internal const uint KlfNotTellShell = 0x00000080;

    /// <summary><c>MapVirtualKeyEx</c>: scan code (with the <c>0xE0</c> prefix for extended keys) to virtual key.</summary>
    internal const uint MapScanCodeToVirtualKeyEx = 3;

    /// <summary>
    /// <c>ToUnicodeEx</c>: leave the keyboard state unchanged (Windows 10 1607 and later). The state, including a
    /// pending dead key, is shared by the whole session: a translation without this flag would consume or set the
    /// user's dead key in whatever application they are typing in (measured in ticket 010).
    /// </summary>
    internal const uint ToUnicodeDoNotChangeKeyboardState = 0x4;

    /// <summary><c>LCIDToLocaleName</c>: also name neutral locales (a language without a region).</summary>
    internal const uint LocaleAllowNeutralNames = 0x08000000;

    /// <summary><c>LOCALE_NAME_MAX_LENGTH</c>, including the terminating null.</summary>
    internal const int LocaleNameMaxLength = 85;

    /// <summary><c>WH_KEYBOARD_LL</c>: the low-level keyboard hook.</summary>
    internal const int LowLevelKeyboardHook = 13;

    /// <summary><c>WH_MOUSE_LL</c>: the low-level mouse hook (ticket 073).</summary>
    internal const int LowLevelMouseHook = 14;

    /// <summary><c>WM_LBUTTONDOWN</c>, as a low-level mouse hook gets it.</summary>
    internal const uint LeftButtonDownMessage = 0x0201;

    /// <summary><c>WM_LBUTTONUP</c>, as a low-level mouse hook gets it.</summary>
    internal const uint LeftButtonUpMessage = 0x0202;

    /// <summary><c>WM_RBUTTONDOWN</c>, as a low-level mouse hook gets it.</summary>
    internal const uint RightButtonDownMessage = 0x0204;

    /// <summary><c>WM_RBUTTONUP</c>, as a low-level mouse hook gets it.</summary>
    internal const uint RightButtonUpMessage = 0x0205;

    /// <summary><c>WM_MBUTTONDOWN</c>, as a low-level mouse hook gets it.</summary>
    internal const uint MiddleButtonDownMessage = 0x0207;

    /// <summary><c>WM_MBUTTONUP</c>, as a low-level mouse hook gets it.</summary>
    internal const uint MiddleButtonUpMessage = 0x0208;

    /// <summary><c>WM_XBUTTONDOWN</c>, as a low-level mouse hook gets it.</summary>
    internal const uint ExtraButtonDownMessage = 0x020B;

    /// <summary><c>WM_XBUTTONUP</c>, as a low-level mouse hook gets it.</summary>
    internal const uint ExtraButtonUpMessage = 0x020C;

    /// <summary><c>WM_TIMER</c>: a timer of <see cref="SetTimer"/> is due.</summary>
    internal const uint TimerMessage = 0x0113;

    /// <summary><c>WM_QUIT</c>: ends a message loop.</summary>
    internal const uint QuitMessage = 0x0012;

    /// <summary><c>WM_USER</c>: the first private message.</summary>
    internal const uint FirstUserMessage = 0x0400;

    /// <summary><c>PM_NOREMOVE</c>.</summary>
    internal const uint PeekNoRemove = 0;

    /// <summary><c>PM_REMOVE</c>.</summary>
    internal const uint PeekRemove = 1;

    /// <summary><c>WM_APP</c>: the first message an application may define for its own threads.</summary>
    internal const uint FirstApplicationMessage = 0x8000;

    /// <summary><c>QS_ALLINPUT</c>: wake for any message, sent messages (and so low-level hook calls) included.</summary>
    internal const uint QueueAllInput = 0x04FF;

    /// <summary><c>MWMO_INPUTAVAILABLE</c>: also return for messages already in the queue.</summary>
    internal const uint WaitInputAvailable = 0x0004;

    /// <summary><c>INFINITE</c>.</summary>
    internal const uint Infinite = 0xFFFFFFFF;

    /// <summary><c>WAIT_OBJECT_0</c>: the first handle of a wait was signaled.</summary>
    internal const uint WaitObject0 = 0;

    /// <summary><c>WAIT_FAILED</c>.</summary>
    internal const uint WaitFailed = 0xFFFFFFFF;

    /// <summary><c>CREATE_WAITABLE_TIMER_HIGH_RESOLUTION</c> (Windows 10 1803 and later): about 1 ms instead of the 15.6 ms tick.</summary>
    internal const uint CreateWaitableTimerHighResolution = 0x00000002;

    /// <summary><c>TIMER_ALL_ACCESS</c>.</summary>
    internal const uint TimerAllAccess = 0x001F0003;

    /// <summary><c>INPUT_KEYBOARD</c>.</summary>
    internal const uint InputKeyboard = 1;

    /// <summary><c>KEYEVENTF_EXTENDEDKEY</c>: the key sends the E0 prefix.</summary>
    internal const uint KeyEventExtendedKey = 0x0001;

    /// <summary><c>KEYEVENTF_KEYUP</c>.</summary>
    internal const uint KeyEventKeyUp = 0x0002;

    /// <summary>
    /// <c>KEYEVENTF_UNICODE</c>: the event types the UTF-16 unit in <c>wScan</c>, whatever the layout: Windows sends it as
    /// virtual key <c>VK_PACKET</c>, which <c>TranslateMessage</c> turns into that character. <c>wVk</c> must be 0.
    /// </summary>
    internal const uint KeyEventUnicode = 0x0004;

    /// <summary><c>KEYEVENTF_SCANCODE</c>: the key is given by its scan code, which the active layout maps to a virtual key.</summary>
    internal const uint KeyEventScanCode = 0x0008;

    /// <summary>
    /// <c>WM_INPUTLANGCHANGEREQUEST</c>: asks a window to switch to the input locale in <c>lParam</c>; the window accepts
    /// by passing it to <c>DefWindowProc</c>, which activates the layout, and refuses by not passing it on.
    /// </summary>
    internal const uint InputLanguageChangeRequestMessage = 0x0050;

    /// <summary>
    /// <c>SPI_GETTHREADLOCALINPUTSETTINGS</c>: whether input settings are local (<see langword="true"/>, "Let me use a
    /// different input method for each app window") or global to the session (Windows' default).
    /// </summary>
    internal const uint GetThreadLocalInputSettings = 0x104E;

    /// <summary><c>EVENT_SYSTEM_FOREGROUND</c>: the WinEvent of another window becoming the foreground window (ticket 015).</summary>
    internal const uint ForegroundWinEvent = 0x0003;

    /// <summary>
    /// <c>WINEVENT_OUTOFCONTEXT</c>: the WinEvent callback runs in this process, on the thread that set the hook, while it
    /// retrieves messages.
    /// </summary>
    internal const uint WinEventOutOfContext = 0x0000;

    /// <summary><c>PROCESS_QUERY_LIMITED_INFORMATION</c>: enough to read a process's image name.</summary>
    internal const uint ProcessQueryLimitedInformation = 0x1000;

    /// <summary><c>KEYBDINPUT</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort ScanCode;
        internal uint Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary><c>INPUT</c> for a keyboard event: 40 bytes on 64-bit Windows, sized by its largest member, <c>MOUSEINPUT</c>.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct Input
    {
        [FieldOffset(0)]
        internal uint Type;

        [FieldOffset(8)]
        internal KeyboardInput Keyboard;
    }

    /// <summary><c>KBDLLHOOKSTRUCT</c>: what Windows reports to a low-level keyboard hook.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct LowLevelKeyboardInput
    {
        internal uint VirtualKey;
        internal uint ScanCode;
        internal uint Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary><c>LASTINPUTINFO</c>: its size, and the tick count of the last input event (ticket 075).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct LastInputInfo
    {
        internal uint Size;
        internal uint Time;
    }

    /// <summary><c>GUITHREADINFO</c>: the active, focus and caret windows of a thread's input state (ADR-0031).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct GuiThreadInfo
    {
        internal uint Size;
        internal uint Flags;
        internal nint Active;
        internal nint Focus;
        internal nint Capture;
        internal nint MenuOwner;
        internal nint MoveSize;
        internal nint Caret;
        internal int CaretLeft;
        internal int CaretTop;
        internal int CaretRight;
        internal int CaretBottom;
    }

    /// <summary><c>MSG</c>: a message of a thread's message queue.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Message
    {
        internal nint Window;
        internal uint Id;
        internal nuint WParam;
        internal nint LParam;
        internal uint Time;
        internal int X;
        internal int Y;
        internal uint Private;
    }

    [LibraryImport("user32.dll")]
    internal static partial int GetKeyboardLayoutList(int nBuff, Span<nint> lpList);

    [LibraryImport("user32.dll", EntryPoint = "LoadKeyboardLayoutW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint LoadKeyboardLayout(string pwszKLID, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnloadKeyboardLayout(nint hkl);

    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyExW")]
    internal static partial uint MapVirtualKeyEx(uint uCode, uint uMapType, nint dwhkl);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnregisterHotKey(nint hWnd, int id);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ToUnicodeEx(
        uint wVirtKey, uint wScanCode, ReadOnlySpan<byte> lpKeyState, Span<char> pwszBuff, int cchBuff, uint wFlags, nint dwhkl);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int LCIDToLocaleName(uint locale, Span<char> lpName, int cchName, uint dwFlags);

    /// <summary><c>GetMessageW</c>: &gt; 0 for a message, 0 for <c>WM_QUIT</c>, -1 for an error.</summary>
    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    internal static partial int GetMessage(out Message lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PeekMessage(out Message lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostThreadMessage(uint idThread, uint msg, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    internal static unsafe partial nint SetWindowsHookEx(int idHook, delegate* unmanaged<int, nint, nint, nint> lpfn, nint hmod, uint dwThreadId);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWindowsHookEx(nint hhk);

    /// <summary>
    /// <c>SetTimer</c> without a window or a callback: <see cref="TimerMessage"/> is posted to the calling thread every
    /// <paramref name="uElapse"/> milliseconds; the timer's id, or 0 when Windows did not set it.
    /// </summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial nuint SetTimer(nint hWnd, nuint nIDEvent, uint uElapse, nint lpTimerFunc);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool KillTimer(nint hWnd, nuint uIDEvent);

    /// <summary><c>GetLastInputInfo</c>: the tick count of the session's last input event, any device, any source (ticket 075).</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetLastInputInfo(ref LastInputInfo plii);

    [LibraryImport("user32.dll")]
    internal static partial nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    internal static partial short GetKeyState(int nVirtKey);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetKeyboardState(Span<byte> lpKeyState);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint GetModuleHandle(string? lpModuleName);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetCurrentThreadId();

    /// <summary><c>SendInput</c>: the number of events inserted into the input stream, as one uninterrupted batch.</summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    internal static unsafe partial uint SendInput(uint cInputs, Input* pInputs, int cbSize);

    /// <summary><c>MsgWaitForMultipleObjectsEx</c>: <c>WAIT_OBJECT_0 + i</c> for a handle, <c>WAIT_OBJECT_0 + nCount</c> for input.</summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    internal static unsafe partial uint MsgWaitForMultipleObjectsEx(uint nCount, nint* pHandles, uint dwMilliseconds, uint dwWakeMask, uint dwFlags);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", SetLastError = true)]
    internal static partial nint CreateWaitableTimerEx(nint lpTimerAttributes, nint lpTimerName, uint dwFlags, uint dwDesiredAccess);

    /// <summary><c>SetWaitableTimer</c>; a negative due time is relative, in 100 ns units.</summary>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool SetWaitableTimer(
        nint hTimer, long* lpDueTime, int lPeriod, nint pfnCompletionRoutine, nint lpArgToCompletionRoutine, [MarshalAs(UnmanagedType.Bool)] bool fResume);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CancelWaitableTimer(nint hTimer);

    [LibraryImport("kernel32.dll")]
    internal static partial uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint hObject);

    /// <summary><c>GetForegroundWindow</c>: the window that gets the user's input, and injected input; 0 when there is none.</summary>
    [LibraryImport("user32.dll")]
    internal static partial nint GetForegroundWindow();

    /// <summary><c>SetForegroundWindow</c>: brings a window to the foreground, which Windows allows the process that had the last input.</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(nint window);

    /// <summary><c>GetWindowThreadProcessId</c>: the thread that created the window; 0 for a window that does not exist.</summary>
    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint hWnd, nint lpdwProcessId);

    /// <summary><c>ActivateKeyboardLayout</c>: the calling thread's input locale; the one before, 0 on failure.</summary>
    [LibraryImport("user32.dll")]
    internal static partial nint ActivateKeyboardLayout(nint hkl, uint flags);

    /// <summary><c>GetKeyboardLayout</c>: the active input locale of a thread; 0 for a thread that does not exist.</summary>
    [LibraryImport("user32.dll")]
    internal static partial nint GetKeyboardLayout(uint idThread);

    /// <summary>
    /// <c>GetGUIThreadInfo</c>: the windows of a thread's input state; its focus window may belong to another thread
    /// that shares the input state (ADR-0031). <c>cbSize</c> must be set.
    /// </summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool GetGUIThreadInfo(uint idThread, GuiThreadInfo* pgui);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint hWnd, uint msg, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool SystemParametersInfo(uint uiAction, uint uiParam, void* pvParam, uint fWinIni);

    /// <summary><c>GetAsyncKeyState</c>: the high bit is set while Windows has the key down; a key the hook swallowed is not.</summary>
    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int vKey);

    /// <summary><c>SetWinEventHook</c>: the hook, or 0 when Windows did not set it.</summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    internal static unsafe partial nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint hmodWinEventProc,
        delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> pfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWinEvent(nint hWinEventHook);

    /// <summary><c>OpenProcess</c>: a handle to close with <see cref="CloseHandle"/>, or 0 when access is denied.</summary>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    /// <summary>
    /// <c>QueryFullProcessImageNameW</c>, Win32 path format: <paramref name="lpdwSize"/> is the buffer's size in characters
    /// on the way in, the path's length on the way out.
    /// </summary>
    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool QueryFullProcessImageName(nint hProcess, uint dwFlags, char* lpExeName, uint* lpdwSize);
}
