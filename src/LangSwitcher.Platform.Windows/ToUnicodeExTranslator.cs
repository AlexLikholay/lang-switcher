using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>Translates keys of one layout with <c>ToUnicodeEx</c>, never changing the keyboard state.</summary>
/// <param name="hkl">The layout; it must be loaded in the session.</param>
internal sealed class ToUnicodeExTranslator(Hkl hkl) : IKeyTranslator
{
    /// <summary>Room for the longest ligature a layout can type.</summary>
    private const int BufferLength = 16;

    /// <inheritdoc/>
    public KeyTranslation Translate(ScanCode key, ModifierState modifiers)
    {
        uint virtualKey = NativeMethods.MapVirtualKeyEx(key.Value, NativeMethods.MapScanCodeToVirtualKeyEx, hkl.Handle);
        if (virtualKey == 0)
        {
            return default;
        }

        Span<byte> keyState = stackalloc byte[256];
        ModifierKeyState.Fill(modifiers, keyState);
        Span<char> buffer = stackalloc char[BufferLength];
        int result = NativeMethods.ToUnicodeEx(
            virtualKey, key.MakeCode, keyState, buffer, BufferLength, NativeMethods.ToUnicodeDoNotChangeKeyboardState, hkl.Handle);

        // > 0: that many UTF-16 code units typed; < 0: a dead key, with the character it shows by itself first.
        return result switch
        {
            > 0 => new KeyTranslation(new string(buffer[..result]), IsDeadKey: false),
            < 0 when buffer[0] != '\0' => new KeyTranslation(new string(buffer[..1]), IsDeadKey: true),
            _ => default,
        };
    }
}
