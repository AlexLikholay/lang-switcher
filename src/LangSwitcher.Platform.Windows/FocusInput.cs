namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The window with the keyboard focus in the foreground and the thread whose layout the user types in (ADR-0031): the
/// focus window of the foreground window's thread, which may belong to another thread sharing its input, or the
/// foreground window when no window has the focus; for a classic console window, the console host's thread (ticket 073).
/// </summary>
/// <param name="Window">The window; 0 without a foreground window.</param>
/// <param name="Thread">Its thread; 0 without a foreground window, or for a console whose host thread cannot be told.</param>
internal readonly unsafe record struct FocusInput(nint Window, uint Thread)
{
    private const string ConsoleWindowClass = "ConsoleWindowClass";

    /// <summary>The layout of the thread; <see langword="null"/> without one.</summary>
    internal Hkl? Layout => LayoutOf(Thread);

    /// <summary>The active layout of a thread; <see langword="null"/> for no thread.</summary>
    internal static Hkl? LayoutOf(uint thread)
    {
        // Thread 0 would be the calling thread.
        nint hkl = thread == 0 ? 0 : NativeMethods.GetKeyboardLayout(thread);
        return hkl == 0 ? null : Hkl.FromHandle(hkl);
    }

    /// <summary>Reads the input with the keyboard focus now: a few microseconds, a console's too (measured, ticket 073).</summary>
    internal static FocusInput Read()
    {
        nint foreground = NativeMethods.GetForegroundWindow();
        if (foreground == 0)
        {
            return default;
        }

        if (IsConsole(foreground))
        {
            // The console window has the focus itself.
            return new FocusInput(foreground, ConsoleHostThreads.Of(foreground));
        }

        uint foregroundThread = NativeMethods.GetWindowThreadProcessId(foreground, 0);
        if (foregroundThread == 0)
        {
            return default;
        }

        var input = new NativeMethods.GuiThreadInfo { Size = (uint)sizeof(NativeMethods.GuiThreadInfo) };
        uint focusThread = NativeMethods.GetGUIThreadInfo(foregroundThread, &input) && input.Focus != 0
            ? NativeMethods.GetWindowThreadProcessId(input.Focus, 0)
            : 0;
        return focusThread != 0 ? new FocusInput(input.Focus, focusThread) : new FocusInput(foreground, foregroundThread);
    }

    private static bool IsConsole(nint window)
    {
        const int ClassNameLength = 32;
        char* name = stackalloc char[ClassNameLength];
        int length = NativeMethods.GetClassName(window, name, ClassNameLength);
        return new ReadOnlySpan<char>(name, Math.Max(length, 0)).SequenceEqual(ConsoleWindowClass);
    }
}
