using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Direct <c>ToUnicodeEx</c> calls for the tests: the oracle a built map is compared with, and the only place that
/// sets or clears a pending dead key on purpose.
/// </summary>
internal static class Translations
{
    private const uint ChangeKeyboardState = 0;
    private const uint DoNotChangeKeyboardState = 0x4;
    private const uint VirtualKeySpace = 0x20;
    private static readonly ScanCode _space = new(0x39, IsExtended: false);

    /// <summary>What one key types in isolation, read without changing the session's keyboard state.</summary>
    public static (string Text, bool IsDeadKey) Isolated(Hkl hkl, ScanCode key, ModifierState modifiers) =>
        Translate(hkl, VirtualKeyOf(hkl, key), key, modifiers, DoNotChangeKeyboardState);

    /// <summary>Whether a dead key is pending for <paramref name="hkl"/>: Space then types something else than a space.</summary>
    public static bool DeadKeyIsPending(Hkl hkl) =>
        Translate(hkl, VirtualKeySpace, _space, ModifierState.None, DoNotChangeKeyboardState) is not (" ", false);

    /// <summary>Presses a dead key the way an application's message loop does: the dead key stays pending.</summary>
    public static void PressDeadKey(Hkl hkl, ScanCode deadKey)
    {
        (string _, bool isDeadKey) = Translate(hkl, VirtualKeyOf(hkl, deadKey), deadKey, ModifierState.None, ChangeKeyboardState);
        Assert.True(isDeadKey, $"{deadKey} is not a dead key in {hkl}.");
    }

    /// <summary>Completes a pending dead key with Space, as a user would, so that nothing stays pending.</summary>
    public static void ReleaseDeadKey(Hkl hkl) =>
        Translate(hkl, VirtualKeySpace, _space, ModifierState.None, ChangeKeyboardState);

    private static uint VirtualKeyOf(Hkl hkl, ScanCode key) =>
        NativeMethods.MapVirtualKeyEx(key.Value, NativeMethods.MapScanCodeToVirtualKeyEx, hkl.Handle);

    private static (string Text, bool IsDeadKey) Translate(Hkl hkl, uint virtualKey, ScanCode key, ModifierState modifiers, uint flags)
    {
        Span<byte> keyState = stackalloc byte[256];
        ModifierKeyState.Fill(modifiers, keyState);
        Span<char> buffer = stackalloc char[16];
        int result = NativeMethods.ToUnicodeEx(virtualKey, key.MakeCode, keyState, buffer, buffer.Length, flags, hkl.Handle);
        return result switch
        {
            > 0 => (new string(buffer[..result]), false),
            < 0 => (new string(buffer[..1]), true),
            _ => (string.Empty, false),
        };
    }
}
