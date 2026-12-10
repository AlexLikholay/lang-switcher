using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>The clipboard functions the clipboard bridge calls (ticket 072).</summary>
internal static partial class NativeMethods
{
    /// <summary><c>HWND_MESSAGE</c>: the parent of a message-only window.</summary>
    internal const nint MessageOnlyParent = -3;

    /// <summary><c>GMEM_MOVEABLE</c>: the allocation <c>SetClipboardData</c> takes.</summary>
    internal const uint GlobalMoveable = 0x0002;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool OpenClipboard(nint hWndNewOwner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EmptyClipboard();

    /// <summary><c>EnumClipboardFormats</c>: the format after <paramref name="format"/> (0 for the first); 0 after the last.</summary>
    [LibraryImport("user32.dll")]
    internal static partial uint EnumClipboardFormats(uint format);

    [LibraryImport("user32.dll")]
    internal static partial nint GetClipboardData(uint uFormat);

    [LibraryImport("user32.dll")]
    internal static partial nint SetClipboardData(uint uFormat, nint hMem);

    [LibraryImport("user32.dll")]
    internal static partial uint GetClipboardSequenceNumber();

    /// <summary><c>GetClipboardFormatNameW</c>: the length of a registered format's name; 0 for a standard format.</summary>
    [LibraryImport("user32.dll", EntryPoint = "GetClipboardFormatNameW")]
    internal static unsafe partial int GetClipboardFormatName(uint format, char* lpszFormatName, int cchMaxCount);

    [LibraryImport("user32.dll")]
    internal static partial nint GetClipboardOwner();

    /// <summary><c>IsHungAppWindow</c>: whether the window has not read its messages for a while; sends no message.</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsHungAppWindow(nint hwnd);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CreateWindowEx(
        uint dwExStyle, string lpClassName, string? lpWindowName, uint dwStyle, int x, int y, int nWidth, int nHeight,
        nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyWindow(nint hWnd);

    [LibraryImport("kernel32.dll")]
    internal static partial nint GlobalAlloc(uint uFlags, nuint dwBytes);

    [LibraryImport("kernel32.dll")]
    internal static partial nint GlobalLock(nint hMem);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GlobalUnlock(nint hMem);

    [LibraryImport("kernel32.dll")]
    internal static partial nuint GlobalSize(nint hMem);

    [LibraryImport("kernel32.dll")]
    internal static partial nint GlobalFree(nint hMem);

    /// <summary><c>CopyEnhMetaFileW</c> into memory (no file name).</summary>
    [LibraryImport("gdi32.dll", EntryPoint = "CopyEnhMetaFileW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CopyEnhMetaFile(nint hEnh, string? lpFileName);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DeleteEnhMetaFile(nint hmf);
}
