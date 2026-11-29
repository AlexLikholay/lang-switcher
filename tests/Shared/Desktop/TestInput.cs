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
        fixed (TestInterop.Input* first = inputs)
        {
            uint inserted = TestInterop.SendInput((uint)inputs.Length, first, sizeof(TestInterop.Input));
            if (inserted != inputs.Length)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), $"SendInput inserted {inserted} of {inputs.Length} keys.");
            }
        }
    }
}
