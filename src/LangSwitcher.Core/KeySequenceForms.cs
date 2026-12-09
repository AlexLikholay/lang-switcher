using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The key-sequence form (CONTEXT; ticket 060): the form a key sequence is matched in by exceptions and implicit learning,
/// Shift and Caps Lock ignored (ADR-0025). Two characters for each key, in order: its scan code
/// (<see cref="ScanCode.Value"/>) and its modifiers other than Shift and Caps Lock. The key kind, the direction and the
/// timestamp are not part of it. The user store stores it, and Core and the store match by it.
/// </summary>
public static class KeySequenceForms
{
    /// <summary>The modifiers a key-sequence form leaves out.</summary>
    public const ModifierState IgnoredModifiers = ModifierState.Shift | ModifierState.CapsLock;

    /// <summary>The characters of the form for each key.</summary>
    public const int CharsPerKey = 2;

    /// <summary>The length of the form of a number of keys.</summary>
    /// <param name="keyCount">The number of keys.</param>
    /// <returns>The number of characters of the form.</returns>
    public static int Length(int keyCount) => keyCount * CharsPerKey;

    /// <summary>Writes the form of a key sequence.</summary>
    /// <param name="keys">The key sequence.</param>
    /// <param name="destination">At least <see cref="Length"/> characters for the keys.</param>
    public static void Write(ReadOnlySpan<Keystroke> keys, Span<char> destination)
    {
        if (destination.Length < Length(keys.Length))
        {
            throw new ArgumentException("The destination is shorter than the form.", nameof(destination));
        }

        for (int i = 0; i < keys.Length; i++)
        {
            destination[i * CharsPerKey] = (char)keys[i].Code.Value;
            destination[(i * CharsPerKey) + 1] = (char)(keys[i].Modifiers & ~IgnoredModifiers);
        }
    }

    /// <summary>The form of a key sequence.</summary>
    /// <param name="keys">The key sequence.</param>
    /// <returns>Its form.</returns>
    public static string Of(ReadOnlySpan<Keystroke> keys)
    {
        char[] form = new char[Length(keys.Length)];
        Write(keys, form);
        return new string(form);
    }
}
