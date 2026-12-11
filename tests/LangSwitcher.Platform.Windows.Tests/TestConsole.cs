using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A classic console window for a test (ticket 073): <c>conhost.exe</c> started directly in a console of its own, which
/// never hands the console to Windows Terminal, running <c>cmd.exe</c> with a title of its own, in the foreground. Its window and layout
/// belong to conhost, while Windows names a thread of cmd.exe as the window's (spike 017).
/// </summary>
internal sealed unsafe partial class TestConsole : IDisposable
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private readonly Process _host;

    private TestConsole(Process host, nint window)
    {
        _host = host;
        Window = window;
    }

    internal nint Window { get; }

    /// <summary>Starts the console and brings its window to the foreground, from a test window that has it.</summary>
    /// <exception cref="InvalidOperationException">The console's window did not show, or could not take the foreground.</exception>
    internal static TestConsole Open(TestWindow foreground)
    {
        string title = $"LangSwitcher-073-{Guid.NewGuid():N}";
        Process host = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "conhost.exe"), $"cmd.exe /k title {title}") { UseShellExecute = true })
            ?? throw new InvalidOperationException("conhost.exe did not start.");
        try
        {
            nint window = 0;
            if (!SpinWait.SpinUntil(() => (window = FindByTitle(title)) != 0, _timeout))
            {
                throw new InvalidOperationException("The console's window did not show.");
            }

            var console = new TestConsole(host, window);

            // A new console window usually takes the foreground itself; else the test window, which has it, hands it over.
            if (!SpinWait.SpinUntil(() => TestInterop.GetForegroundWindow() == window, TimeSpan.FromSeconds(1)))
            {
                foreground.EnsureForeground();
                _ = SetForegroundWindow(window);
            }

            if (!SpinWait.SpinUntil(() => TestInterop.GetForegroundWindow() == window, _timeout))
            {
                throw new InvalidOperationException("The console's window could not take the foreground.");
            }

            return console;
        }
        catch
        {
            host.Kill(entireProcessTree: true);
            host.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _host.Kill(entireProcessTree: true);
        _ = _host.WaitForExit(_timeout);
        _host.Dispose();
    }

    /// <summary>The console window whose title has <paramref name="title"/> (cmd.exe may put "Administrator: " before it).</summary>
    private static nint FindByTitle(string title)
    {
        char* text = stackalloc char[256];
        for (nint window = FindWindowEx(0, 0, "ConsoleWindowClass", null); window != 0; window = FindWindowEx(0, window, "ConsoleWindowClass", null))
        {
            int length = GetWindowText(window, text, 256);
            if (new ReadOnlySpan<char>(text, Math.Max(length, 0)).Contains(title, StringComparison.Ordinal))
            {
                return window;
            }
        }

        return 0;
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint childAfter, string? className, string? windowName);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")]
    private static partial int GetWindowText(nint window, char* text, int maxCount);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);
}
