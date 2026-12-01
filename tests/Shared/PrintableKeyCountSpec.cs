using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// The spec table of the printable-key count (CONTEXT; ADR-0021, ticket 012): streams of input events and the count
/// after them. The hook's counter (Platform.Windows.Tests, ticket 012), the token buffer (Core.Tests, ticket 014) and
/// the fake platform's gate (Platform.Fake.Tests, ticket 020) all give every row's count, so that the hook holds a
/// boundary only when the engine's token has 3 or more printable keys as far as the events show. Shared as source:
/// link this file into the test project that needs it.
/// </summary>
internal static class PrintableKeyCountSpec
{
    private static long _timestamp;

    /// <summary>The rows, each named by the rule it shows.</summary>
    internal static IReadOnlyList<PrintableKeyCountRow> Rows { get; } =
    [
        new("printable key-downs count", [Key(), Key(), Key()], 3),
        new("key-ups count nothing", [Key(), Up(), Key(), Up()], 2),
        new("every auto-repeated key-down counts", [Key(), Key(), Key(), Up()], 3),
        new("Shift, AltGr and Caps Lock make no shortcut", [Key(ModifierState.Shift), Key(ModifierState.AltGr), Key(ModifierState.CapsLock)], 3),
        new("Backspace takes one key back", [Key(), Key(), Key(), Key(), Down(KeyKind.Backspace)], 3),
        new("Backspace never goes below zero", [Key(), Down(KeyKind.Backspace), Down(KeyKind.Backspace), Key()], 1),
        new("Backspace with Shift takes one key back", [Key(), Key(), Down(KeyKind.Backspace, ModifierState.Shift)], 1),
        new(
            "modifier-only presses change nothing",
            [
                Key(),
                .. Tap(KeyKind.LeftShift), .. Tap(KeyKind.RightShift), .. Tap(KeyKind.LeftCtrl), .. Tap(KeyKind.RightCtrl),
                .. Tap(KeyKind.LeftAlt), .. Tap(KeyKind.RightAlt), .. Tap(KeyKind.LeftWin), .. Tap(KeyKind.RightWin),
                .. Tap(KeyKind.CapsLock),
                Key(),
            ],
            2),
        new("a printable key with Ctrl is a shortcut and resets", [Key(), Key(), Key(), Key(ModifierState.Ctrl)], 0),
        new("a printable key with Alt is a shortcut and resets", [Key(), Key(), Key(), Key(ModifierState.Alt)], 0),
        new("a printable key with Win is a shortcut and resets", [Key(), Key(), Key(), Key(ModifierState.Win)], 0),
        new("Backspace with Ctrl is a shortcut and resets", [Key(), Key(), Key(), Key(), Down(KeyKind.Backspace, ModifierState.Ctrl)], 0),
        new("Space with Ctrl is a shortcut and resets", [Key(), Key(), Key(), Down(KeyKind.Space, ModifierState.Ctrl), Key()], 1),
        new("Space ends the token", [Key(), Key(), Key(), Down(KeyKind.Space), Key()], 1),
        new("Enter ends the token", [Key(), Key(), Key(), Down(KeyKind.Enter)], 0),
        new("Tab ends the token", [Key(), Key(), Key(), Down(KeyKind.Tab)], 0),
        new("a held boundary ends the token", [Key(), Key(), Key(), new BoundaryHeld(Stroke(KeyKind.Space), new GateEpoch(1)), Key(), Key()], 2),
        new("an undo request takes one key back", [Key(), Key(), new UndoRequested(Stroke(KeyKind.Backspace), new GateEpoch(1))], 1),
        new("navigation keys reset", [Key(), Key(), Key(), Down(KeyKind.Navigation), Key()], 1),
        new("Delete resets", [Key(), Key(), Key(), Down(KeyKind.Delete)], 0),
        new("Escape resets", [Key(), Key(), Key(), Down(KeyKind.Escape)], 0),
        new("function keys reset", [Key(), Key(), Key(), Down(KeyKind.Function)], 0),
        new("other keys reset (Insert, the numpad with Num Lock on, Pause, ...)", [Key(), Key(), Key(), Down(KeyKind.Other)], 0),
        new("foreign input resets", [Key(), Key(), Key(), new ForeignInput(), Key()], 1),
        new("a mouse button down resets", [Key(), Key(), Key(), new MouseDown()], 0),
        new("the user's layout switch resets", [Key(), Key(), Key(), new LayoutChanged(new LayoutId("00000419"), IsUserInitiated: true)], 0),
        new("the engine's layout switch changes nothing", [Key(), Key(), Key(), new LayoutChanged(new LayoutId("00000419"), IsUserInitiated: false)], 3),
        new("a forced gate opening changes nothing", [Key(), Key(), Key(), new GateForceOpened(new GateEpoch(1))], 3),
        new("counting starts again after a reset", [Key(), Down(KeyKind.Navigation), Key(), Key(), Key(), Key()], 4),
        new("the key-up of a key that resets changes nothing", [Key(), Key(), Up(KeyKind.Navigation), Key()], 3),
        new("no events count zero", [], 0),
    ];

    /// <summary>The names of the rows, for a theory.</summary>
    internal static TheoryData<string> Names => [.. Rows.Select(row => row.Name)];

    /// <summary>The row of a name.</summary>
    internal static PrintableKeyCountRow Row(string name) => Rows.Single(row => row.Name == name);

    /// <summary>A printable key-down.</summary>
    private static KeystrokeEvent Key(ModifierState modifiers = ModifierState.None) => Down(KeyKind.Printable, modifiers);

    private static KeystrokeEvent Down(KeyKind kind, ModifierState modifiers = ModifierState.None) =>
        new(Stroke(kind, modifiers, KeyDirection.Down));

    private static KeystrokeEvent Up(KeyKind kind = KeyKind.Printable) => new(Stroke(kind, ModifierState.None, KeyDirection.Up));

    private static KeystrokeEvent[] Tap(KeyKind kind) => [Down(kind), Up(kind)];

    private static Keystroke Stroke(KeyKind kind, ModifierState modifiers = ModifierState.None, KeyDirection direction = KeyDirection.Down) =>
        new(CodeOf(kind), kind, modifiers, direction, ++_timestamp);

    /// <summary>A key of each kind as a US keyboard has it.</summary>
    private static ScanCode CodeOf(KeyKind kind) => ScanCode.FromValue(kind switch
    {
        KeyKind.Printable => 0x001E, // A
        KeyKind.Space => 0x0039,
        KeyKind.Enter => 0x001C,
        KeyKind.Tab => 0x000F,
        KeyKind.Backspace => 0x000E,
        KeyKind.Navigation => 0xE04B, // Left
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
        KeyKind.CapsLock => 0x003A,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No key of this kind in the table."),
    });
}

/// <summary>One row of <see cref="PrintableKeyCountSpec"/>.</summary>
/// <param name="Name">The rule the row shows.</param>
/// <param name="Events">The input events, in order, from a count of 0.</param>
/// <param name="Count">The printable-key count after them.</param>
internal sealed record PrintableKeyCountRow(string Name, IReadOnlyList<InputEvent> Events, int Count)
{
    /// <summary>The name, as a theory shows it.</summary>
    public override string ToString() => Name;
}
