using System.Collections.Frozen;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// The hotkeys of the settings (ticket 061) as the keyboard source and the engine take them (ADR-0040, ticket 074): each
/// assigned chord a <see cref="HotkeyBinding"/> of a <see cref="KeyChord"/> whose key is its scan code, its physical place
/// (<c>K</c> is <c>0x25</c> under every layout); <see cref="ManualConversionTrigger.Pause"/> the binding of
/// <see cref="Hotkey.ManualConversion"/> to Pause (<c>0x45</c>) with no double-tap key; double Right Ctrl and double Right
/// Shift the engine's own double-tap key with no binding.
/// </summary>
internal static class HotkeyBindings
{
    /// <summary>The scan code of Pause as the keyboard source reports it (ticket 074).</summary>
    internal static readonly ScanCode PauseKey = new(0x45, IsExtended: false);

    /// <summary>The chord text of Pause alone, the key of <see cref="ManualConversionTrigger.Pause"/>.</summary>
    internal const string PauseText = "Pause";

    /// <summary>The scan codes (set 1) of every key a chord of the settings may name (<see cref="HotkeyChord"/>).</summary>
    private static readonly FrozenDictionary<string, ScanCode> _keys = BuildKeys();

    /// <summary>The names of <see cref="_keys"/> by scan code.</summary>
    private static readonly FrozenDictionary<ScanCode, string> _names = _keys.ToFrozenDictionary(key => key.Value, key => key.Key);

    /// <summary>The bindings and the engine's part of the hotkey settings.</summary>
    /// <param name="hotkeys">The hotkey settings; their chords are valid (<see cref="HotkeyChord.IsValid"/>), as the store keeps them.</param>
    /// <returns>The chords to swallow, the double-tap key (none for Pause) and the double-tap interval.</returns>
    /// <exception cref="ArgumentException">A chord is not valid.</exception>
    internal static (IReadOnlyList<HotkeyBinding> Bindings, KeyKind? ManualConversionKey, TimeSpan DoubleTapInterval) For(HotkeySettings hotkeys)
    {
        ArgumentNullException.ThrowIfNull(hotkeys);
        List<HotkeyBinding> bindings = [];
        KeyKind? doubleTapKey = hotkeys.ManualConversion switch
        {
            ManualConversionTrigger.DoubleRightShift => KeyKind.RightShift,
            ManualConversionTrigger.Pause => null,
            _ => KeyKind.RightCtrl,
        };
        if (hotkeys.ManualConversion == ManualConversionTrigger.Pause)
        {
            bindings.Add(new HotkeyBinding(Hotkey.ManualConversion, new KeyChord(ModifierState.None, PauseKey)));
        }

        foreach ((Hotkey hotkey, string? chord) in (ReadOnlySpan<(Hotkey, string?)>)
            [
                (Hotkey.ConvertSelection, hotkeys.ConvertSelection),
                (Hotkey.Pause, hotkeys.Pause),
                (Hotkey.AddLastWord, hotkeys.AddLastWord),
                (Hotkey.AcceptTypoFix, hotkeys.AcceptTypoFix),
                (Hotkey.AddSelection, hotkeys.AddSelection),
            ])
        {
            if (chord is not null)
            {
                bindings.Add(new HotkeyBinding(hotkey, Chord(chord)));
            }
        }

        return (bindings, doubleTapKey, hotkeys.DoubleTapInterval);
    }

    /// <summary>A chord's text (<c>Ctrl+Shift+K</c>) as a <see cref="KeyChord"/>.</summary>
    /// <param name="chord">The text, valid by <see cref="HotkeyChord.IsValid"/>.</param>
    /// <returns>The chord.</returns>
    /// <exception cref="ArgumentException">The text is not a valid chord.</exception>
    internal static KeyChord Chord(string chord)
    {
        ArgumentNullException.ThrowIfNull(chord);
        if (!HotkeyChord.IsValid(chord))
        {
            throw new ArgumentException("Not a chord of the settings.", nameof(chord));
        }

        string[] parts = chord.Split('+');
        ModifierState modifiers = ModifierState.None;
        foreach (string modifier in parts[..^1])
        {
            modifiers |= modifier switch
            {
                "Ctrl" => ModifierState.Ctrl,
                "Alt" => ModifierState.Alt,
                "Shift" => ModifierState.Shift,
                _ => ModifierState.Win,
            };
        }

        return new KeyChord(modifiers, _keys[parts[^1]]);
    }

    /// <summary>
    /// The text of the chord a key-down makes with the modifiers held, as the settings name it (ticket 094).
    /// </summary>
    /// <param name="keystroke">The key-down, as a key capture gives it.</param>
    /// <returns>The text; <see langword="null"/> where the settings accept no such chord (<see cref="HotkeyChord.IsValid"/>), or with AltGr.</returns>
    internal static string? TextOf(in Keystroke keystroke)
    {
        if ((keystroke.Modifiers & ModifierState.AltGr) != 0 || !_names.TryGetValue(keystroke.Code, out string? key))
        {
            return null;
        }

        string chord = string.Concat(
            (keystroke.Modifiers & ModifierState.Ctrl) != 0 ? "Ctrl+" : "",
            (keystroke.Modifiers & ModifierState.Alt) != 0 ? "Alt+" : "",
            (keystroke.Modifiers & ModifierState.Shift) != 0 ? "Shift+" : "",
            (keystroke.Modifiers & ModifierState.Win) != 0 ? "Win+" : "") + key;
        return HotkeyChord.IsValid(chord) ? chord : null;
    }

    private static FrozenDictionary<string, ScanCode> BuildKeys()
    {
        var keys = new Dictionary<string, ScanCode>(StringComparer.Ordinal);
        void Row(string letters, byte first)
        {
            for (int i = 0; i < letters.Length; i++)
            {
                keys[letters[i].ToString()] = new ScanCode((byte)(first + i), IsExtended: false);
            }
        }

        Row("1234567890", 0x02);
        Row("QWERTYUIOP", 0x10);
        Row("ASDFGHJKL", 0x1E);
        Row("ZXCVBNM", 0x2C);
        for (int n = 1; n <= 10; n++)
        {
            keys[$"F{n}"] = new ScanCode((byte)(0x3A + n), IsExtended: false);
        }

        keys["F11"] = new ScanCode(0x57, IsExtended: false);
        keys["F12"] = new ScanCode(0x58, IsExtended: false);
        for (int n = 13; n <= 23; n++)
        {
            keys[$"F{n}"] = new ScanCode((byte)(0x64 + n - 13), IsExtended: false);
        }

        keys["F24"] = new ScanCode(0x76, IsExtended: false);
        keys["Space"] = new ScanCode(0x39, IsExtended: false);
        keys[PauseText] = PauseKey;
        keys["Insert"] = new ScanCode(0x52, IsExtended: true);
        keys["Delete"] = new ScanCode(0x53, IsExtended: true);
        keys["Home"] = new ScanCode(0x47, IsExtended: true);
        keys["End"] = new ScanCode(0x4F, IsExtended: true);
        keys["PageUp"] = new ScanCode(0x49, IsExtended: true);
        keys["PageDown"] = new ScanCode(0x51, IsExtended: true);
        return keys.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
