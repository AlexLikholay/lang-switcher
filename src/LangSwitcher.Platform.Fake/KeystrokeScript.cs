using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// A keystroke script (CONTEXT): what a simulated user does, step by step, for a <see cref="FakeKeyboardSource"/> to
/// play. Text is typed as the physical keys that type it in a layout, found through the layout's inverse map, so that
/// replayed streams are synthesized from text, never recorded from real typing (ARCHITECTURE §11.3). Each method adds
/// its steps and returns the script.
/// </summary>
/// <remarks>
/// The keys are physical: what they type depends on the layout active when the platform delivers them, not on the
/// layout named here. The script types with Caps Lock off. Keys pressed with a modifier come with the press and release
/// of that modifier's key: Left Shift for Shift, Right Alt for AltGr, Left Ctrl, Left Alt and Left Windows for Ctrl, Alt
/// and Win; every keystroke carries the modifiers held before it (ADR-0021).
/// </remarks>
public sealed class KeystrokeScript
{
    /// <summary>The modifiers a script holds by pressing their keys.</summary>
    private const ModifierState HeldModifiers = ModifierState.Shift | ModifierState.Ctrl | ModifierState.Alt | ModifierState.AltGr | ModifierState.Win;

    /// <summary>The order in which modifier keys are pressed; they are released in the reverse order.</summary>
    private static readonly ModifierState[] _pressOrder = [ModifierState.Ctrl, ModifierState.Alt, ModifierState.Win, ModifierState.Shift, ModifierState.AltGr];

    private readonly List<ScriptStep> _steps = [];

    /// <summary>The steps, in order.</summary>
    internal IReadOnlyList<ScriptStep> Steps => _steps;

    /// <summary>
    /// The keystrokes of the script's key steps, in order, as the keyboard source reports them but stamped 0: what a tool
    /// that classifies typed text needs to know of the keys (ticket 050).
    /// </summary>
    public IEnumerable<Keystroke> Keystrokes => _steps.OfType<KeyStep>().Select(step => step.Keystroke);

    /// <summary>
    /// Types a text as the keys that type it in a layout: each character's key with the fewest modifiers (none, Shift,
    /// AltGr, Shift and AltGr), pressed and released; a space, a line feed and a tab as Space, Enter and Tab.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="layout">The layout whose keys type it.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="layout"/> is null.</exception>
    /// <exception cref="ArgumentException">A character cannot be typed in the layout without Caps Lock or a dead key; nothing is added.</exception>
    public KeystrokeScript Type(string text, LayoutInfo layout)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(layout);

        Dictionary<char, LayoutMapEntry> keys = KeysOf(layout.Map);
        var steps = new List<ScriptStep>(4 * text.Length);
        ModifierState held = ModifierState.None;
        for (int i = 0; i < text.Length; i++)
        {
            (ScanCode code, KeyKind kind, ModifierState modifiers) = text[i] switch
            {
                ' ' => (CodeOf(KeyKind.Space), KeyKind.Space, ModifierState.None),
                '\n' => (CodeOf(KeyKind.Enter), KeyKind.Enter, ModifierState.None),
                '\t' => (CodeOf(KeyKind.Tab), KeyKind.Tab, ModifierState.None),
                char character when keys.TryGetValue(character, out LayoutMapEntry entry) => (entry.Code, KeyKind.Printable, entry.Modifiers),
                char character => throw new ArgumentException(
                    $"The character U+{(int)character:X4} at {i} cannot be typed in layout {layout.Id} without Caps Lock or a dead key.",
                    nameof(text)),
            };

            held = Hold(steps, held, modifiers);
            steps.Add(Key(code, kind, held, KeyDirection.Down));
            steps.Add(Key(code, kind, held, KeyDirection.Up));
        }

        Hold(steps, held, ModifierState.None);
        _steps.AddRange(steps);
        return this;
    }

    /// <summary>Presses and releases a key that types no text by itself, with modifiers held around it.</summary>
    /// <param name="key">The key: a boundary, Backspace, a navigation or other key, or a modifier key pressed alone.</param>
    /// <param name="modifiers">The modifiers held while it is pressed: Shift, Ctrl, Alt, AltGr or Win.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="key"/> is <see cref="KeyKind.Printable"/> (type text with <see cref="Type"/>) or Caps Lock, or
    /// <paramref name="modifiers"/> holds Caps Lock or an undefined flag.
    /// </exception>
    public KeystrokeScript Press(KeyKind key, ModifierState modifiers = ModifierState.None)
    {
        if (key is KeyKind.Printable or KeyKind.CapsLock || !Enum.IsDefined(key))
        {
            throw new ArgumentException($"Press presses a key that types no text by itself, not {key}; type text with Type.", nameof(key));
        }

        if ((modifiers & ~HeldModifiers) != 0)
        {
            throw new ArgumentException($"A script holds only {HeldModifiers}, not {modifiers}.", nameof(modifiers));
        }

        var steps = new List<ScriptStep>();
        ModifierState held = Hold(steps, ModifierState.None, modifiers);
        steps.Add(Key(CodeOf(key), key, held, KeyDirection.Down));
        steps.Add(Key(CodeOf(key), key, held | ModifierOf(key), KeyDirection.Up));
        Hold(steps, held, ModifierState.None);
        _steps.AddRange(steps);
        return this;
    }

    /// <summary>
    /// Holds Backspace down and releases it (ticket 105): the press, then the key-downs Windows' auto-repeat sends, then one
    /// key-up.
    /// </summary>
    /// <param name="repeats">How many auto-repeated key-downs follow the press.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="repeats"/> is negative.</exception>
    public KeystrokeScript HoldBackspace(int repeats)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(repeats);
        KeyStep down = Key(CodeOf(KeyKind.Backspace), KeyKind.Backspace, ModifierState.None, KeyDirection.Down);
        _steps.AddRange(Enumerable.Repeat<ScriptStep>(down, repeats + 1));
        _steps.Add(Key(CodeOf(KeyKind.Backspace), KeyKind.Backspace, ModifierState.None, KeyDirection.Up));
        return this;
    }

    /// <summary>
    /// Presses a key of the alphanumeric block as a shortcut (ticket 034), Ctrl+V say: it types nothing, and what the
    /// application does with it is not modelled (<see cref="SurfaceSelects"/> stands for a selection it makes).
    /// </summary>
    /// <param name="character">The character the key types alone in <paramref name="layout"/>.</param>
    /// <param name="layout">The layout that names the key.</param>
    /// <param name="modifiers">The modifiers held: Ctrl, Alt or Win, with or without Shift.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="layout"/> is null.</exception>
    /// <exception cref="ArgumentException">No key types the character alone, or the modifiers make no shortcut.</exception>
    public KeystrokeScript Shortcut(char character, LayoutInfo layout, ModifierState modifiers = ModifierState.Ctrl)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!KeysOf(layout.Map).TryGetValue(character, out LayoutMapEntry entry) || entry.Modifiers != ModifierState.None)
        {
            throw new ArgumentException($"No key of layout {layout.Id} types U+{(int)character:X4} alone.", nameof(character));
        }

        if ((modifiers & ~HeldModifiers) != 0 || (modifiers & (ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win)) == 0)
        {
            throw new ArgumentException($"{modifiers} makes no shortcut.", nameof(modifiers));
        }

        ModifierState held = Hold(_steps, ModifierState.None, modifiers);
        _steps.Add(Key(entry.Code, KeyKind.Printable, held, KeyDirection.Down));
        _steps.Add(Key(entry.Code, KeyKind.Printable, held, KeyDirection.Up));
        Hold(_steps, held, ModifierState.None);
        return this;
    }

    /// <summary>The mouse button goes down (a buffer reset trigger) and up; the caret stays where it is.</summary>
    /// <returns>This script.</returns>
    public KeystrokeScript Click() => MouseDown().MouseUp();

    /// <summary>The mouse button goes down (a buffer reset trigger) and stays down, as while the user drags (ticket 034).</summary>
    /// <returns>This script.</returns>
    public KeystrokeScript MouseDown()
    {
        _steps.Add(new MouseDownStep());
        return this;
    }

    /// <summary>The mouse button goes up (ticket 034).</summary>
    /// <returns>This script.</returns>
    public KeystrokeScript MouseUp()
    {
        _steps.Add(new MouseUpStep());
        return this;
    }

    /// <summary>
    /// The user selects a range of the surface's text with the mouse (ticket 029): a mouse button goes down (a buffer reset
    /// trigger), the surface selects the range, the caret at its end, and the button goes up.
    /// </summary>
    /// <param name="start">Where the selection starts, in UTF-16 units.</param>
    /// <param name="length">How many UTF-16 units; 0 just moves the caret.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> or <paramref name="length"/> is negative.</exception>
    /// <remarks>A range outside the surface's text when the step plays throws <see cref="ArgumentOutOfRangeException"/> then.</remarks>
    public KeystrokeScript Select(int start, int length) => MouseDown().SurfaceSelects(start, length).MouseUp();

    /// <summary>
    /// The surface selects a range of its text, the caret at its end, for the input before this step (ticket 034): the
    /// navigation key or the shortcut pressed, or the mouse while its button is down. Nothing is reported.
    /// </summary>
    /// <param name="start">Where the selection starts, in UTF-16 units.</param>
    /// <param name="length">How many UTF-16 units; 0 just moves the caret.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> or <paramref name="length"/> is negative.</exception>
    /// <remarks>A range outside the surface's text when the step plays throws <see cref="ArgumentOutOfRangeException"/> then.</remarks>
    public KeystrokeScript SurfaceSelects(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        _steps.Add(new SelectStep(start, length));
        return this;
    }

    /// <summary>The user waits: fake time runs on, a millisecond at a time.</summary>
    /// <param name="milliseconds">How long.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="milliseconds"/> is negative.</exception>
    public KeystrokeScript Wait(int milliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        _steps.Add(new PauseStep(milliseconds));
        return this;
    }

    /// <summary>
    /// The user switches the layout by themselves (a buffer reset trigger): at once, or, while the gate holds keys, when it
    /// replays the switch in its place among them, as it does the switch hotkey's keys on Windows (ticket 057).
    /// </summary>
    /// <param name="layout">The layout switched to.</param>
    /// <returns>This script.</returns>
    /// <exception cref="ArgumentException"><paramref name="layout"/> is the default value.</exception>
    public KeystrokeScript SwitchLayout(LayoutId layout)
    {
        if (layout == default)
        {
            throw new ArgumentException("A layout switch names the layout switched to.", nameof(layout));
        }

        _steps.Add(new LayoutSwitchStep(layout));
        return this;
    }

    /// <summary>
    /// Another program injects input, a text expander say (foreign input, a buffer reset trigger): the keyboard source
    /// reports it and starts its count again, as the hook does (ticket 021). What the program types is not modelled: the
    /// surface gets nothing.
    /// </summary>
    /// <returns>This script.</returns>
    public KeystrokeScript ForeignInput()
    {
        _steps.Add(new ForeignInputStep());
        return this;
    }

    /// <summary>
    /// The user presses and releases the chord assigned to a hotkey (ADR-0040): the keyboard source swallows it and reports
    /// <see cref="HotkeyPressed"/>; nothing reaches the surface, the count and undo pending stay. The chord must be assigned
    /// (<see cref="FakeKeyboardSource.SetHotkeys"/>) and its condition, if any, active: an ordinary chord is not modelled.
    /// </summary>
    /// <param name="hotkey">The hotkey.</param>
    /// <returns>This script.</returns>
    public KeystrokeScript PressHotkey(Hotkey hotkey)
    {
        _steps.Add(new HotkeyStep(hotkey));
        return this;
    }

    /// <summary>
    /// The platform publishes a focus snapshot: the focus moved, or its classification finished (ticket 021). The keyboard
    /// source publishes it through the fake focus provider; its count goes on, since the hook does not see the focus. The
    /// surface stays the same: the fake platform has one text input.
    /// </summary>
    /// <param name="snapshot">The snapshot; the default one for a focus that is not classified.</param>
    /// <returns>This script.</returns>
    public KeystrokeScript Focus(FocusSnapshot snapshot)
    {
        _steps.Add(new FocusStep(snapshot));
        return this;
    }

    /// <summary>The inverse map: for each character, the key that types it with the fewest modifiers, without Caps Lock or a dead key.</summary>
    private static Dictionary<char, LayoutMapEntry> KeysOf(LayoutMap map)
    {
        var keys = new Dictionary<char, LayoutMapEntry>();

        // The entries come ordered by scan code: of two keys with as few modifiers, the lower scan code wins.
        foreach (LayoutMapEntry entry in map.Entries)
        {
            if (entry.IsDeadKey || entry.Text.Length != 1 || (entry.Modifiers & ModifierState.CapsLock) != 0)
            {
                continue;
            }

            if (!keys.TryGetValue(entry.Text[0], out LayoutMapEntry best) || Rank(entry.Modifiers) < Rank(best.Modifiers))
            {
                keys[entry.Text[0]] = entry;
            }
        }

        return keys;
    }

    /// <summary>How many modifiers a key needs: none, Shift, AltGr, then both.</summary>
    private static int Rank(ModifierState modifiers) => modifiers switch
    {
        ModifierState.None => 0,
        ModifierState.Shift => 1,
        ModifierState.AltGr => 2,
        _ => 3,
    };

    /// <summary>Releases the modifier keys held but not wanted, then presses the ones wanted but not held.</summary>
    /// <returns>The modifiers held afterwards: <paramref name="wanted"/>.</returns>
    private static ModifierState Hold(List<ScriptStep> steps, ModifierState held, ModifierState wanted)
    {
        for (int i = _pressOrder.Length - 1; i >= 0; i--)
        {
            ModifierState modifier = _pressOrder[i];
            if ((held & modifier) != 0 && (wanted & modifier) == 0)
            {
                // A key-up carries the modifiers held before it, its own included.
                steps.Add(Key(CodeOf(KeyOf(modifier)), KeyOf(modifier), held, KeyDirection.Up));
                held &= ~modifier;
            }
        }

        foreach (ModifierState modifier in _pressOrder)
        {
            if ((wanted & modifier) != 0 && (held & modifier) == 0)
            {
                steps.Add(Key(CodeOf(KeyOf(modifier)), KeyOf(modifier), held, KeyDirection.Down));
                held |= modifier;
            }
        }

        return held;
    }

    /// <summary>A keystroke step; the keyboard source stamps the time when it plays it.</summary>
    private static KeyStep Key(ScanCode code, KeyKind kind, ModifierState modifiers, KeyDirection direction) =>
        new(new Keystroke(code, kind, modifiers, direction, TimestampMs: 0));

    /// <summary>The key a script presses to hold a modifier.</summary>
    private static KeyKind KeyOf(ModifierState modifier) => modifier switch
    {
        ModifierState.Shift => KeyKind.LeftShift,
        ModifierState.Ctrl => KeyKind.LeftCtrl,
        ModifierState.Alt => KeyKind.LeftAlt,
        ModifierState.Win => KeyKind.LeftWin,
        ModifierState.AltGr => KeyKind.RightAlt,
        _ => throw new UnreachableException($"No key holds {modifier}."),
    };

    /// <summary>The modifier a modifier key holds while it is down (Right Alt acts as AltGr); none for other keys.</summary>
    private static ModifierState ModifierOf(KeyKind key) => key switch
    {
        KeyKind.LeftShift or KeyKind.RightShift => ModifierState.Shift,
        KeyKind.LeftCtrl or KeyKind.RightCtrl => ModifierState.Ctrl,
        KeyKind.LeftAlt => ModifierState.Alt,
        KeyKind.RightAlt => ModifierState.AltGr,
        KeyKind.LeftWin or KeyKind.RightWin => ModifierState.Win,
        _ => ModifierState.None,
    };

    /// <summary>The key of each kind that types no text, where a US keyboard has it.</summary>
    private static ScanCode CodeOf(KeyKind kind) => ScanCode.FromValue(kind switch
    {
        KeyKind.Space => 0x0039,
        KeyKind.Enter => 0x001C,
        KeyKind.Tab => 0x000F,
        KeyKind.Backspace => 0x000E,
        KeyKind.Navigation => 0xE04B, // Left arrow
        KeyKind.Delete => 0xE053,
        KeyKind.Escape => 0x0001,
        KeyKind.Function => 0x003B, // F1
        KeyKind.Other => 0xE052, // Insert
        KeyKind.LeftShift => 0x002A,
        KeyKind.RightShift => 0x0036,
        KeyKind.LeftCtrl => 0x001D,
        KeyKind.RightCtrl => 0xE01D,
        KeyKind.LeftAlt => 0x0038,
        KeyKind.RightAlt => 0xE038,
        KeyKind.LeftWin => 0xE05B,
        KeyKind.RightWin => 0xE05C,
        _ => throw new UnreachableException($"A {kind} key types text or toggles; it has no fixed key here."),
    });
}
