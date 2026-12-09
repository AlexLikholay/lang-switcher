using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.UserData.Tests.TestSupport;

/// <summary>Key sequences of the US layout's letter keys, by scan code; enough for exceptions.</summary>
internal static class Keys
{
    private static readonly Dictionary<char, byte> _scanCodes = new()
    {
        ['q'] = 0x10, ['w'] = 0x11, ['e'] = 0x12, ['r'] = 0x13, ['t'] = 0x14, ['y'] = 0x15, ['u'] = 0x16, ['i'] = 0x17,
        ['o'] = 0x18, ['p'] = 0x19, ['a'] = 0x1E, ['s'] = 0x1F, ['d'] = 0x20, ['f'] = 0x21, ['g'] = 0x22, ['h'] = 0x23,
        ['j'] = 0x24, ['k'] = 0x25, ['l'] = 0x26, ['z'] = 0x2C, ['x'] = 0x2D, ['c'] = 0x2E, ['v'] = 0x2F, ['b'] = 0x30,
        ['n'] = 0x31, ['m'] = 0x32,
    };

    /// <summary>The keys that type a text of Latin letters: capital letters with Shift.</summary>
    internal static Keystroke[] Typing(string text, ModifierState extra = ModifierState.None) =>
        [.. text.Select((character, i) => new Keystroke(
            new ScanCode(_scanCodes[char.ToLowerInvariant(character)], IsExtended: false),
            KeyKind.Printable,
            (char.IsUpper(character) ? ModifierState.Shift : ModifierState.None) | extra,
            KeyDirection.Down,
            TimestampMs: i))];
}
