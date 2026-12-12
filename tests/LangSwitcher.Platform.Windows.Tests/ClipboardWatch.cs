using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Watches the real clipboard while a desktop test of the clipboard bridge copies (ticket 008: the RichEdit's copy did not
/// reach the clipboard within the bridge's 100 ms in 1–3 runs of 100, with nothing said why). From its creation until it
/// is disposed it notes, every millisecond or so, each change of the clipboard's sequence number and which process has the
/// clipboard open, and at its creation the foreground, the focus and the keys Windows has down. Content-free: process
/// names, times and states, never what the clipboard holds.
/// </summary>
internal sealed partial class ClipboardWatch : IDisposable
{
    private const int VirtualKeyShift = 0x10;
    private const int VirtualKeyControl = 0x11;
    private const int VirtualKeyMenu = 0x12;
    private const int VirtualKeyInsert = 0x2D;
    private const int VirtualKeyLeftWindows = 0x5B;

    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly ConcurrentQueue<string> _events = new();
    private readonly string _atStart;
    private readonly Thread _thread;
    private volatile bool _stopping;

    /// <summary>Starts watching, while <paramref name="window"/>'s Edit control is to be copied from.</summary>
    internal ClipboardWatch(TestWindow window)
    {
        string down = string.Join(
            " ",
            new[] { ("Shift", VirtualKeyShift), ("Ctrl", VirtualKeyControl), ("Alt", VirtualKeyMenu), ("Insert", VirtualKeyInsert), ("Win", VirtualKeyLeftWindows) }
                .Where(key => TestInterop.GetAsyncKeyState(key.Item2) < 0)
                .Select(key => key.Item1));
        Win32Focus focus = new Win32FocusReader().Read();
        _atStart = $"at the start: foreground is the test window: {focus.ForegroundWindow == window.Handle}, focus in its Edit control: "
            + $"{focus.FocusWindow == window.EditHandle}, keys down: [{down}], sequence number {GetClipboardSequenceNumber()}, open by {OpenBy()}";
        _thread = new Thread(Watch) { IsBackground = true, Name = "Clipboard watch" };
        _thread.Start();
    }

    /// <summary>What was seen, in order, with times in milliseconds from the start.</summary>
    internal string Describe()
    {
        Stop();
        return $"Clipboard watch {_atStart}; then [{string.Join("; ", _events)}].";
    }

    public void Dispose() => Stop();

    private void Stop()
    {
        _stopping = true;
        _ = _thread.Join(TimeSpan.FromSeconds(2));
    }

    private void Watch()
    {
        uint sequence = GetClipboardSequenceNumber();
        string openBy = OpenBy();
        while (!_stopping)
        {
            Thread.Sleep(1);
            double at = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            uint nowSequence = GetClipboardSequenceNumber();
            if (nowSequence != sequence)
            {
                _events.Enqueue($"{at:F1} ms: sequence number {nowSequence}");
                sequence = nowSequence;
            }

            string nowOpenBy = OpenBy();
            if (nowOpenBy != openBy)
            {
                _events.Enqueue($"{at:F1} ms: open by {nowOpenBy}");
                openBy = nowOpenBy;
            }
        }
    }

    /// <summary>The process whose window has the clipboard open: none, or one that opened it without a window, cannot be told apart.</summary>
    private static string OpenBy()
    {
        nint window = GetOpenClipboardWindow();
        if (window == 0)
        {
            return "no window";
        }

        uint processId;
        unsafe
        {
            _ = TestInterop.GetWindowThreadProcessId(window, (nint)(&processId));
        }

        if (processId == Environment.ProcessId)
        {
            return "a window of the test process";
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return $"a window of {process.ProcessName}";
        }
        catch (ArgumentException)
        {
            return "a window of a process that ended";
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetOpenClipboardWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetClipboardSequenceNumber();
}
