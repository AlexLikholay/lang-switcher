using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests;

/// <summary>
/// The hotkey settings as the keyboard source and the engine take them (ADR-0040, tickets 074 and 090): chords by scan
/// code, Pause as a binding, the double taps as the engine's key.
/// </summary>
public sealed class HotkeyBindingsTests
{
    [Fact]
    public void TheDefaults_AreDoubleRightCtrl_At300Ms_WithNoChord()
    {
        (IReadOnlyList<HotkeyBinding> bindings, KeyKind? key, TimeSpan interval) = HotkeyBindings.For(HotkeySettings.Default);

        Assert.Empty(bindings);
        Assert.Equal(KeyKind.RightCtrl, key);
        Assert.Equal(TimeSpan.FromMilliseconds(300), interval);
    }

    [Fact]
    public void DoubleRightShift_IsTheEnginesKey_AndTheIntervalIsPassed()
    {
        var settings = HotkeySettings.Default with { ManualConversion = ManualConversionTrigger.DoubleRightShift, DoubleTapInterval = TimeSpan.FromMilliseconds(450) };

        (IReadOnlyList<HotkeyBinding> bindings, KeyKind? key, TimeSpan interval) = HotkeyBindings.For(settings);

        Assert.Empty(bindings);
        Assert.Equal(KeyKind.RightShift, key);
        Assert.Equal(TimeSpan.FromMilliseconds(450), interval);
    }

    [Fact]
    public void Pause_IsABindingOfManualConversion_AndNoDoubleTapKey()
    {
        (IReadOnlyList<HotkeyBinding> bindings, KeyKind? key, _) = HotkeyBindings.For(HotkeySettings.Default with { ManualConversion = ManualConversionTrigger.Pause });

        HotkeyBinding binding = Assert.Single(bindings);
        Assert.Equal(Hotkey.ManualConversion, binding.Hotkey);
        Assert.Equal(new KeyChord(ModifierState.None, new ScanCode(0x45, IsExtended: false)), binding.Chord);
        Assert.Null(key);
    }

    [Fact]
    public void EachAssignedChord_IsBoundToItsHotkey()
    {
        var settings = HotkeySettings.Default with { ConvertSelection = "Ctrl+Shift+K", Pause = "Win+F13", AddLastWord = "Ctrl+Alt+Delete", AcceptTypoFix = "F9", AddSelection = "Ctrl+Shift+D" };

        IReadOnlyList<HotkeyBinding> bindings = HotkeyBindings.For(settings).Bindings;

        Assert.Equal(
            [
                new HotkeyBinding(Hotkey.ConvertSelection, new KeyChord(ModifierState.Ctrl | ModifierState.Shift, new ScanCode(0x25, false))),
                new HotkeyBinding(Hotkey.Pause, new KeyChord(ModifierState.Win, new ScanCode(0x64, false))),
                new HotkeyBinding(Hotkey.AddLastWord, new KeyChord(ModifierState.Ctrl | ModifierState.Alt, new ScanCode(0x53, true))),
                new HotkeyBinding(Hotkey.AcceptTypoFix, new KeyChord(ModifierState.None, new ScanCode(0x43, false))),
                new HotkeyBinding(Hotkey.AddSelection, new KeyChord(ModifierState.Ctrl | ModifierState.Shift, new ScanCode(0x20, false))),
            ],
            bindings);
    }

    [Theory]
    [InlineData("Ctrl+A", 0x1E, false)]
    [InlineData("Ctrl+Z", 0x2C, false)]
    [InlineData("Ctrl+Q", 0x10, false)]
    [InlineData("Ctrl+P", 0x19, false)]
    [InlineData("Ctrl+L", 0x26, false)]
    [InlineData("Ctrl+M", 0x32, false)]
    [InlineData("Ctrl+1", 0x02, false)]
    [InlineData("Ctrl+0", 0x0B, false)]
    [InlineData("F1", 0x3B, false)]
    [InlineData("F10", 0x44, false)]
    [InlineData("F11", 0x57, false)]
    [InlineData("F12", 0x58, false)]
    [InlineData("F23", 0x6E, false)]
    [InlineData("F24", 0x76, false)]
    [InlineData("Pause", 0x45, false)]
    [InlineData("Alt+Space", 0x39, false)]
    [InlineData("Ctrl+Insert", 0x52, true)]
    [InlineData("Ctrl+Home", 0x47, true)]
    [InlineData("Ctrl+End", 0x4F, true)]
    [InlineData("Ctrl+PageUp", 0x49, true)]
    [InlineData("Ctrl+PageDown", 0x51, true)]
    public void AChordsKey_IsItsScanCode(string chord, int makeCode, bool extended) =>
        Assert.Equal(new ScanCode((byte)makeCode, extended), HotkeyBindings.Chord(chord).Key);

    [Theory]
    [InlineData("Ctrl+Alt+Shift+Win+K")]
    [InlineData("Ctrl+0")]
    [InlineData("Alt+Space")]
    [InlineData("Win+PageDown")]
    [InlineData("Shift+F13")]
    [InlineData("F24")]
    [InlineData("Pause")]
    public void ACapturedChord_IsTheTextThatNamesIt(string chord)
    {
        // Ticket 094: what the editor saves is what the keyboard source then takes; Caps Lock is no part of it.
        KeyChord keys = HotkeyBindings.Chord(chord);

        Assert.Equal(chord, HotkeyBindings.TextOf(new Keystroke(keys.Key, KeyKind.Other, keys.Modifiers | ModifierState.CapsLock, KeyDirection.Down, 0)));
    }

    [Theory]
    [InlineData(0x25, false, ModifierState.None)] // K alone types
    [InlineData(0x25, false, ModifierState.Shift)] // so does Shift+K
    [InlineData(0x25, false, ModifierState.AltGr)] // and AltGr+K
    [InlineData(0x3B, false, ModifierState.AltGr)] // AltGr+F1: AltGr fires no chord
    [InlineData(0x1C, false, ModifierState.Ctrl)] // Enter has no name in the settings
    [InlineData(0x47, false, ModifierState.Ctrl)] // the numpad's 7 is not Home
    [InlineData(0x46, true, ModifierState.Ctrl)] // Ctrl+Pause comes as Break
    public void KeysThatMakeNoChord_HaveNoText(byte makeCode, bool extended, ModifierState modifiers) =>
        Assert.Null(HotkeyBindings.TextOf(new Keystroke(new ScanCode(makeCode, extended), KeyKind.Other, modifiers, KeyDirection.Down, 0)));

    [Fact]
    public void EveryModifier_IsTaken()
    {
        Assert.Equal(KeyChord.ChordModifiers, HotkeyBindings.Chord("Ctrl+Alt+Shift+Win+K").Modifiers);
    }

    [Theory]
    [InlineData("K")]
    [InlineData("Shift+K")]
    [InlineData("Ctrl+")]
    [InlineData("Alt+Ctrl+K")]
    public void AnInvalidChord_IsRefused(string chord) => Assert.Throws<ArgumentException>(() => HotkeyBindings.Chord(chord));
}
