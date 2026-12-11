using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The thread of a classic console window (<c>ConsoleWindowClass</c>; ticket 073, from spike 017). Windows names a
/// thread of the console's client (cmd.exe) as the window's (<c>GetWindowThreadProcessId</c>), which has no layout, while
/// the window and its layout belong to the console host (conhost.exe). The host's thread is that of the window's default
/// IME window, which Windows names truly, checked to own the console window: about 5 µs, where enumerating the host
/// processes' threads took 38–63 ms (measured).
/// </summary>
internal static unsafe class ConsoleHostThreads
{
    /// <summary>The console host's thread that owns a console window; 0 when it cannot be told.</summary>
    internal static uint Of(nint window)
    {
        nint ime = NativeMethods.ImmGetDefaultIMEWnd(window);
        uint thread = ime == 0 ? 0 : NativeMethods.GetWindowThreadProcessId(ime, 0);
        return thread != 0 && Owns(thread, window) ? thread : 0;
    }

    private static bool Owns(uint thread, nint window)
    {
        nint sought = window;
        _ = NativeMethods.EnumThreadWindows(thread, &Visit, (nint)(&sought));
        return sought == 0;
    }

    /// <summary>Stops the enumeration at the window sought, which it marks found by clearing it.</summary>
    [UnmanagedCallersOnly]
    private static int Visit(nint window, nint sought)
    {
        var target = (nint*)sought;
        if (*target != window)
        {
            return 1;
        }

        *target = 0;
        return 0;
    }
}
