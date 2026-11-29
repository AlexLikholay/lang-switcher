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

    /// <summary><c>WM_QUIT</c>: ends a message loop.</summary>
    internal const uint QuitMessage = 0x0012;

    /// <summary><c>WM_USER</c>: the first private message.</summary>
    internal const uint FirstUserMessage = 0x0400;

    /// <summary><c>PM_NOREMOVE</c>.</summary>
    internal const uint PeekNoRemove = 0;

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
}
