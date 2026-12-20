using System.ComponentModel;
using System.Runtime.InteropServices;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.Tests.Shared;

/// <summary>One key event to inject: a scan code (as a keyboard sends it) and a direction.</summary>
/// <param name="Code">The key.</param>
/// <param name="Direction">Press or release.</param>
internal readonly record struct TestKey(ScanCode Code, KeyDirection Direction)
{
    internal static TestKey Down(ScanCode code) => new(code, KeyDirection.Down);

    internal static TestKey Up(ScanCode code) => new(code, KeyDirection.Up);

    /// <summary>A press and a release.</summary>
    internal static TestKey[] Tap(ScanCode code) => [Down(code), Up(code)];
}

/// <summary>
/// Injects keys into the test window with <c>SendInput</c>, by scan code so that Windows treats them like a keyboard's
/// (ticket 011). Every batch is one <c>SendInput</c> call, so a test that fails afterwards leaves no key held, as
/// long as each batch releases what it presses. <c>SendInput</c> returns once the low-level hooks have seen the keys.
/// </summary>
internal static unsafe class TestInput
{
    /// <summary>
    /// Clicks the left mouse button in the middle of the test window, or of its Edit control if it has one, as test input
    /// (ticket 073): the cursor is put there first, then the press and the release are one batch.
    /// </summary>
    /// <exception cref="InvalidOperationException">The test window is not in the foreground, so nothing is sent.</exception>
    /// <exception cref="Win32Exception">Windows did not insert both events.</exception>
    internal static void Click(TestWindow window)
    {
        window.EnsureForeground();
        TestInterop.Rectangle bounds;
        if (!TestInterop.GetWindowRect(window.EditHandle != 0 ? window.EditHandle : window.Handle, &bounds)
            || !TestInterop.SetCursorPos((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "The cursor could not be put on the test window.");
        }

        SendMouse(window, [TestInterop.MouseEventLeftDown, TestInterop.MouseEventLeftUp]);
    }

    /// <summary>
    /// Selects the text of the test window's Edit control with the mouse, as test input (ticket 034): pressed in the middle of
    /// the control, right of a short text, and released at its left edge.
    /// </summary>
    /// <exception cref="InvalidOperationException">The test window is not in the foreground, so nothing is sent.</exception>
    /// <exception cref="Win32Exception">Windows did not insert every event.</exception>
    internal static void DragToTheStart(TestWindow window)
    {
        window.EnsureForeground();
        TestInterop.Rectangle bounds;
        if (!TestInterop.GetWindowRect(window.EditHandle, &bounds))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "The Edit control has no rectangle.");
        }

        // One batch, so that the control gets the move while the button is down: a cursor put there by SetCursorPos is seen
        // only once the messages sent before it are handled, the release included.
        ulong marker = InputMarkers.Test;
        int middle = (bounds.Top + bounds.Bottom) / 2;
        Insert(
        [
            At((bounds.Left + bounds.Right) / 2, middle, TestInterop.MouseEventMove),
            At((bounds.Left + bounds.Right) / 2, middle, TestInterop.MouseEventLeftDown),
            At(bounds.Left + 1, middle, TestInterop.MouseEventMove),
            At(bounds.Left + 1, middle, TestInterop.MouseEventLeftUp),
        ]);

        TestInterop.Input At(int x, int y, uint flags) => new()
        {
            Type = TestInterop.InputMouse,
            Mouse = new TestInterop.MouseInput
            {
                X = (int)Math.Ceiling(x * 65536.0 / TestInterop.GetSystemMetrics(TestInterop.ScreenWidth)),
                Y = (int)Math.Ceiling(y * 65536.0 / TestInterop.GetSystemMetrics(TestInterop.ScreenHeight)),
                Flags = flags | TestInterop.MouseEventMove | TestInterop.MouseEventAbsolute,
                ExtraInfo = (nuint)marker,
            },
        };
    }

    /// <summary>Moves the mouse by one pixel back and forth <paramref name="moves"/> times, as test input (ticket 073).</summary>
    /// <exception cref="InvalidOperationException">The test window is not in the foreground, so nothing is sent.</exception>
    /// <exception cref="Win32Exception">Windows did not insert every move.</exception>
    internal static void MoveMouse(TestWindow window, int moves) =>
        SendMouse(window, [.. Enumerable.Repeat(TestInterop.MouseEventMove, moves)], alternate: true);

    /// <summary>Sends keys as test input (<see cref="InputMarkers.Test"/>).</summary>
    internal static void Send(TestWindow window, params ReadOnlySpan<TestKey> keys) => Send(window, InputMarkers.Test, keys);

    /// <summary>Sends keys tagged with <paramref name="marker"/> as their extra information.</summary>
    /// <exception cref="InvalidOperationException">The test window is not in the foreground, so nothing is sent.</exception>
    /// <exception cref="Win32Exception">Windows did not insert every key.</exception>
    internal static void Send(TestWindow window, ulong marker, params ReadOnlySpan<TestKey> keys)
    {
        var inputs = new TestInterop.Input[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            TestKey key = keys[i];
            inputs[i] = new TestInterop.Input
            {
                Type = TestInterop.InputKeyboard,
                Keyboard = new TestInterop.KeyboardInput
                {
                    ScanCode = key.Code.MakeCode,
                    Flags = TestInterop.KeyEventScanCode
                        | (key.Code.IsExtended ? TestInterop.KeyEventExtendedKey : 0)
                        | (key.Direction == KeyDirection.Up ? TestInterop.KeyEventKeyUp : 0),
                    ExtraInfo = (nuint)marker,
                },
            };
        }

        // Keys sent while another window is in the foreground would type into it.
        window.EnsureForeground();
        Insert(inputs);
    }

    /// <summary>Sends mouse events of the given flags, each with the test marker; moves alternate right and left.</summary>
    private static void SendMouse(TestWindow window, uint[] flags, bool alternate = false)
    {
        ulong marker = InputMarkers.Test;
        var inputs = new TestInterop.Input[flags.Length];
        for (int i = 0; i < flags.Length; i++)
        {
            inputs[i] = new TestInterop.Input
            {
                Type = TestInterop.InputMouse,
                Mouse = new TestInterop.MouseInput { X = alternate ? (i % 2 == 0 ? 1 : -1) : 0, Flags = flags[i], ExtraInfo = (nuint)marker },
            };
        }

        window.EnsureForeground();
        Insert(inputs);
    }

    private static void Insert(TestInterop.Input[] inputs)
    {
        fixed (TestInterop.Input* first = inputs)
        {
            uint inserted = TestInterop.SendInput((uint)inputs.Length, first, sizeof(TestInterop.Input));
            if (inserted != inputs.Length)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), $"SendInput inserted {inserted} of {inputs.Length} events.");
            }
        }
    }
}
