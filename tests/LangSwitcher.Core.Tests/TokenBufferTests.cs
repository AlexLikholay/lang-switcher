using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Tests.Shared;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The token buffer of ticket 014: printable keys append, Backspace pops, any other key resets; modifier-only presses
/// change nothing (ADR-0021), and shortcuts and the other buffer reset triggers reset (CONTEXT). It gives every row's
/// count of the spec table it shares with the hook's counter (ticket 012), so the hook holds a boundary only when the
/// engine's token has 3 or more printable keys.
/// </summary>
public sealed class TokenBufferTests
{
    public static TheoryData<string> Rows => PrintableKeyCountSpec.Names;

    [Theory]
    [MemberData(nameof(Rows))]
    public void Count_FollowsTheSpecTable(string row)
    {
        PrintableKeyCountRow spec = PrintableKeyCountSpec.Row(row);
        var buffer = new TokenBuffer();

        foreach (InputEvent inputEvent in spec.Events)
        {
            buffer.Apply(inputEvent);
        }

        Assert.Equal(spec.Count, buffer.Keys.Length);
    }

    [Fact]
    public void Keys_AreEmptyAtFirst() => Assert.True(new TokenBuffer().Keys.IsEmpty);

    [Fact]
    public void Apply_KeepsThePrintableKeyDownsInOrder_WithTheirModifiers()
    {
        var buffer = new TokenBuffer();

        Apply(buffer, Typing.Stream(Layouts.Us, "Ghbdtn"));

        Assert.Equal(Typing.Keys(Layouts.Us, "Ghbdtn").Select(KeyOf), buffer.Keys.ToArray().Select(KeyOf));
        Assert.Equal(ModifierState.Shift, buffer.Keys[0].Modifiers);
    }

    [Fact]
    public void Apply_BackspaceTakesTheLastKeyBack()
    {
        var buffer = new TokenBuffer();

        Apply(buffer, [.. Typing.Stream(Layouts.Us, "ghx"), .. Typing.Tap(KeyKind.Backspace), .. Typing.Stream(Layouts.Us, "b")]);

        Assert.Equal(Typing.Keys(Layouts.Us, "ghb").Select(KeyOf), buffer.Keys.ToArray().Select(KeyOf));
    }

    private static void Apply(TokenBuffer buffer, IEnumerable<InputEvent> events)
    {
        foreach (InputEvent inputEvent in events)
        {
            buffer.Apply(inputEvent);
        }
    }

    /// <summary>What a key types: its position and modifiers, not when it was pressed.</summary>
    private static (ScanCode Code, ModifierState Modifiers) KeyOf(Keystroke keystroke) => (keystroke.Code, keystroke.Modifiers);
}
