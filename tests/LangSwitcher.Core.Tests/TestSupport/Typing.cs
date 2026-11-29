using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// Keystrokes described by what they type: the keys of a text are found through the layout's map, so
/// <c>Keys(Layouts.Us, "ghbdtn")</c> are the keys that render <c>привет</c> in Russian. Replayed streams are
/// synthesized from text this way, never recorded from real typing (ARCHITECTURE §11.3).
/// </summary>
internal static class Typing
{
    private static long _timestamp;

    /// <summary>The key-downs that type a text in a layout: the key sequence of a token.</summary>
    /// <param name="layout">The layout the text is typed in.</param>
    /// <param name="text">The text; every character must be typeable in the layout without a dead key.</param>
    internal static Keystroke[] Keys(LayoutInfo layout, string text) =>
        [.. text.Select(character => Stroke(KeyFor(layout, character), KeyKind.Printable, KeyDirection.Down))];

    /// <summary>The input events of typing a text in a layout: each key pressed, then released.</summary>
    /// <param name="layout">The layout the text is typed in.</param>
    /// <param name="text">The text.</param>
    internal static InputEvent[] Stream(LayoutInfo layout, string text) =>
        [.. Keys(layout, text).SelectMany(down => new InputEvent[] { new KeystrokeEvent(down), new KeystrokeEvent(Released(down)) })];

    /// <summary>A key-down of a key that is not printable.</summary>
    /// <param name="kind">Space, Enter, Tab or Backspace.</param>
    /// <param name="modifiers">The modifiers held.</param>
    internal static Keystroke Press(KeyKind kind, ModifierState modifiers = ModifierState.None) =>
        new(CodeOf(kind), kind, modifiers, KeyDirection.Down, Interlocked.Increment(ref _timestamp));

    /// <summary>A key that is not printable, pressed and released.</summary>
    /// <param name="kind">Space, Enter, Tab or Backspace.</param>
    internal static InputEvent[] Tap(KeyKind kind)
    {
        Keystroke down = Press(kind);
        return [new KeystrokeEvent(down), new KeystrokeEvent(Released(down))];
    }

    /// <summary>A boundary key-down that the gate holds (<see cref="BoundaryHeld"/>).</summary>
    /// <param name="boundary">Space, Enter or Tab.</param>
    /// <param name="epoch">The closing the boundary starts.</param>
    internal static BoundaryHeld Held(KeyKind boundary, long epoch) => new(Press(boundary), new GateEpoch(epoch));

    private static Keystroke Released(Keystroke down) =>
        down with { Direction = KeyDirection.Up, TimestampMs = Interlocked.Increment(ref _timestamp) };

    private static Keystroke Stroke(LayoutMapEntry key, KeyKind kind, KeyDirection direction) =>
        new(key.Code, kind, key.Modifiers, direction, Interlocked.Increment(ref _timestamp));

    /// <summary>The key that types a character with the fewest modifiers (no modifier, Shift, AltGr; Caps Lock last).</summary>
    private static LayoutMapEntry KeyFor(LayoutInfo layout, char character) =>
        layout.Map.Entries
            .Where(entry => entry.Text == character.ToString() && !entry.IsDeadKey)
            .OrderBy(entry => Rank(entry.Modifiers))
            .ThenBy(entry => entry.Code.Value)
            .Select(entry => (LayoutMapEntry?)entry)
            .FirstOrDefault()
        ?? throw new ArgumentException($"'{character}' cannot be typed in layout {layout.Id}.", nameof(character));

    private static int Rank(ModifierState modifiers) => modifiers switch
    {
        ModifierState.None => 0,
        ModifierState.Shift => 1,
        ModifierState.AltGr => 2,
        ModifierState.Shift | ModifierState.AltGr => 3,
        _ => 4,
    };

    /// <summary>The key of each kind as a US keyboard has it.</summary>
    private static ScanCode CodeOf(KeyKind kind) => ScanCode.FromValue(kind switch
    {
        KeyKind.Space => 0x0039,
        KeyKind.Enter => 0x001C,
        KeyKind.Tab => 0x000F,
        KeyKind.Backspace => 0x000E,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Type printable keys with Keys or Stream."),
    });
}
