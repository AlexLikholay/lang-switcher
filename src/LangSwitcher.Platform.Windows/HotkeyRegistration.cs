using System.Runtime.InteropServices;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>Whether another program registered a hotkey chord (<see cref="HotkeyRegistration.Check"/>).</summary>
public enum HotkeyAvailability
{
    /// <summary>No program registered the chord: Windows let it be registered.</summary>
    Free,

    /// <summary>Another program, or Windows itself, registered the chord.</summary>
    Taken,

    /// <summary>The chord could not be checked: its key has no virtual key in the current layout, or Windows failed otherwise.</summary>
    Unavailable,
}

/// <summary>
/// The conflict check of the hotkey editor (ADR-0040, ticket 074): registers the chord with <c>RegisterHotKey</c> and
/// unregisters it at once. Our own chords are swallowed by the hook, not registered, so the editor checks them against each
/// other itself (094).
/// </summary>
public static class HotkeyRegistration
{
    private const uint ModAlt = 0x1;
    private const uint ModControl = 0x2;
    private const uint ModShift = 0x4;
    private const uint ModWin = 0x8;
    private const uint ModNoRepeat = 0x4000;
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    /// <summary><c>MapVirtualKeyEx</c>: a scan code (with the <c>0xE0</c> prefix for extended keys) to its virtual key.</summary>
    private const uint MapScanCodeToVirtualKeyEx = 3;

    /// <summary>Pause's virtual key: its scan code without the extended flag maps to Num Lock (ticket 012).</summary>
    private const uint VirtualKeyPause = 0x13;

    /// <summary>The scan code Windows reports for Pause.</summary>
    private static readonly ScanCode _pause = new(0x45, IsExtended: false);

    /// <summary>The registration's id on the calling thread; unregistered before the call returns.</summary>
    private const int CheckId = 0x4C53;

    /// <summary>Whether another program registered <paramref name="chord"/>. Any thread; registers nothing it keeps.</summary>
    /// <param name="chord">The chord; its key is read in the calling thread's layout.</param>
    /// <returns>Whether the chord is free.</returns>
    public static HotkeyAvailability Check(KeyChord chord)
    {
        uint virtualKey = VirtualKeyOf(chord.Key);
        if (virtualKey == 0)
        {
            return HotkeyAvailability.Unavailable;
        }

        if (NativeMethods.RegisterHotKey(0, CheckId, ModifiersOf(chord.Modifiers) | ModNoRepeat, virtualKey))
        {
            _ = NativeMethods.UnregisterHotKey(0, CheckId);
            return HotkeyAvailability.Free;
        }

        return Marshal.GetLastPInvokeError() == ErrorHotkeyAlreadyRegistered ? HotkeyAvailability.Taken : HotkeyAvailability.Unavailable;
    }

    private static uint VirtualKeyOf(ScanCode key)
    {
        if (key.MakeCode == 0)
        {
            return 0;
        }

        return key == _pause ? VirtualKeyPause : NativeMethods.MapVirtualKeyEx(key.Value, MapScanCodeToVirtualKeyEx, NativeMethods.GetKeyboardLayout(0));
    }

    private static uint ModifiersOf(ModifierState modifiers) =>
        ((modifiers & ModifierState.Alt) != 0 ? ModAlt : 0)
        | ((modifiers & ModifierState.Ctrl) != 0 ? ModControl : 0)
        | ((modifiers & ModifierState.Shift) != 0 ? ModShift : 0)
        | ((modifiers & ModifierState.Win) != 0 ? ModWin : 0);
}
