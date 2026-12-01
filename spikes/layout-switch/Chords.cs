using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LayoutSwitchSpike;

/// <summary>
/// A switch hotkey as the fallback of ARCHITECTURE §5.5 step 4 would emulate it: its keys pressed in order and released
/// in reverse, in one <c>SendInput</c> call, by virtual key and scan code, each event with the spike's marker.
/// </summary>
internal sealed unsafe class Chord
{
    /// <summary>Tags the spike's events (<c>dwExtraInfo</c>); nothing reads it, it only keeps them apart from others.</summary>
    internal const uint Marker = 0x4C531017;

    internal static readonly Chord AltShift = new(
        "alt-shift", 300, (Native.VirtualKeyLeftMenu, 0x38, false), (Native.VirtualKeyLeftShift, 0x2A, false));

    internal static readonly Chord CtrlShift = new(
        "ctrl-shift", 300, (Native.VirtualKeyLeftControl, 0x1D, false), (Native.VirtualKeyLeftShift, 0x2A, false));

    /// <summary>Windows 8+'s input switcher: always on, shows a flyout.</summary>
    internal static readonly Chord WinSpace = new(
        "win-space", 1000, (Native.VirtualKeyLeftWindows, 0x5B, true), (Native.VirtualKeySpace, 0x39, false));

    private readonly Native.Input[] _inputs;

    private Chord(string name, double timeoutMs, params (ushort VirtualKey, ushort ScanCode, bool Extended)[] keys)
    {
        Name = name;
        TimeoutMs = timeoutMs;
        IEnumerable<Native.Input> presses = keys.Select(key => Key(key.VirtualKey, key.ScanCode, key.Extended, up: false));
        IEnumerable<Native.Input> releases = Enumerable.Reverse(keys).Select(key => Key(key.VirtualKey, key.ScanCode, key.Extended, up: true));
        _inputs = [.. presses, .. releases];
    }

    internal static IReadOnlyList<Chord> All { get; } = [AltShift, CtrlShift, WinSpace];

    internal string Name { get; }

    /// <summary>How long to wait for the layout to change after one press.</summary>
    internal double TimeoutMs { get; }

    internal int Events => _inputs.Length;

    internal static Chord? Named(string name) => All.FirstOrDefault(chord => chord.Name == name);

    /// <summary>Sends the chord; returns how many events <c>SendInput</c> inserted.</summary>
    internal uint Send()
    {
        fixed (Native.Input* inputs = _inputs)
        {
            return Native.SendInput((uint)_inputs.Length, inputs, sizeof(Native.Input));
        }
    }

    internal static Native.Input Key(ushort virtualKey, ushort scanCode, bool extended, bool up) => new()
    {
        Type = Native.InputKeyboard,
        Keyboard = new Native.KeyboardInput
        {
            VirtualKey = virtualKey,
            ScanCode = scanCode,
            Flags = (extended ? Native.KeyEventExtendedKey : 0) | (up ? Native.KeyEventKeyUp : 0),
            ExtraInfo = Marker,
        },
    };

    public override string ToString() => Name;
}

/// <summary>The modifier keys Windows has down (<c>GetAsyncKeyState</c>): what an emulated chord must not leave behind.</summary>
internal static unsafe class Modifiers
{
    private static readonly (ushort VirtualKey, ushort ScanCode, bool Extended, string Name)[] _keys =
    [
        (Native.VirtualKeyLeftShift, 0x2A, false, "LShift"),
        (Native.VirtualKeyRightShift, 0x36, false, "RShift"),
        (Native.VirtualKeyLeftControl, 0x1D, false, "LCtrl"),
        (Native.VirtualKeyRightControl, 0x1D, true, "RCtrl"),
        (Native.VirtualKeyLeftMenu, 0x38, false, "LAlt"),
        (Native.VirtualKeyRightMenu, 0x38, true, "RAlt"),
        (Native.VirtualKeyLeftWindows, 0x5B, true, "LWin"),
        (Native.VirtualKeyRightWindows, 0x5C, true, "RWin"),
    ];

    internal static bool AnyDown() => _keys.Any(key => IsDown(key.VirtualKey));

    internal static string Down() => string.Join("+", _keys.Where(key => IsDown(key.VirtualKey)).Select(key => key.Name));

    /// <summary>Releases every modifier that is down (key-ups with the spike's marker), so that nothing stays stuck.</summary>
    internal static void Release()
    {
        Native.Input[] ups = [.. _keys.Where(key => IsDown(key.VirtualKey)).Select(key => Chord.Key(key.VirtualKey, key.ScanCode, key.Extended, up: true))];
        if (ups.Length == 0)
        {
            return;
        }

        fixed (Native.Input* inputs = ups)
        {
            _ = Native.SendInput((uint)ups.Length, inputs, sizeof(Native.Input));
        }
    }

    /// <summary>Waits until no modifier is down (the user let go of the measurement hotkey).</summary>
    internal static bool WaitUntilUp(int timeoutMs)
    {
        long start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < timeoutMs)
        {
            if (!AnyDown())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }

    private static bool IsDown(ushort virtualKey) => (Native.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
}

/// <summary>
/// Polls a condition about every millisecond on a high-resolution waitable timer, as <c>SwitchToAsync</c> polls its
/// confirmation (a sleep would follow the 15.6 ms tick).
/// </summary>
internal sealed unsafe class Poller : IDisposable
{
    private readonly nint _timer;

    internal Poller()
    {
        _timer = Native.CreateWaitableTimerEx(0, 0, Native.CreateWaitableTimerHighResolution, Native.TimerAllAccess);
        if (_timer == 0)
        {
            throw new InvalidOperationException($"No high-resolution timer (error {Marshal.GetLastPInvokeError()}).");
        }
    }

    /// <summary>
    /// The time from <paramref name="start"/> at which <paramref name="condition"/> held, or null when it did not hold
    /// within <paramref name="timeoutMs"/> of <paramref name="start"/>.
    /// </summary>
    internal double? Until(Func<bool> condition, long start, double timeoutMs)
    {
        while (true)
        {
            if (condition())
            {
                return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }

            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= timeoutMs)
            {
                return null;
            }

            long due = -10_000; // 1 ms, relative, in 100 ns units
            _ = Native.SetWaitableTimer(_timer, &due, 0, 0, 0, false);
            _ = Native.WaitForSingleObject(_timer, Native.Infinite);
        }
    }

    public void Dispose() => _ = Native.CloseHandle(_timer);
}
