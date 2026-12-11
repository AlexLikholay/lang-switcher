using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>Win32 functions that find the thread of a classic console window (ticket 073).</summary>
internal static partial class NativeMethods
{
    /// <summary>
    /// <c>ImmGetDefaultIMEWnd</c>: the default IME window of the thread that owns a window, 0 when it has none. Windows
    /// names its real thread, also for a console window, whose own thread it names as the console client's.
    /// </summary>
    [LibraryImport("imm32.dll")]
    internal static partial nint ImmGetDefaultIMEWnd(nint hWnd);

    /// <summary><c>EnumThreadWindows</c>: calls <paramref name="lpfn"/> for each top-level window of a thread until it returns 0.</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool EnumThreadWindows(uint dwThreadId, delegate* unmanaged<nint, nint, int> lpfn, nint lParam);
}
