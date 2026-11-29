using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A replacement plan as the input events the injector sends (ticket 013): Backspaces, then the text as Unicode, then
/// the boundary as a real key, every event marked as a correction.
/// </summary>
public sealed class CorrectionEventsTests
{
    [Fact]
    public void Of_SendsTheBackspacesThenTheTextAsUnicodeThenTheBoundary()
    {
        NativeMethods.Input[] events = CorrectionEvents.Of(new ReplacementPlan(2, "пр", BoundaryKind.Space, targetLayout: null, "gh"));

        Assert.Equal(
            [
                "vk 08 sc 0E down", "vk 08 sc 0E up", "vk 08 sc 0E down", "vk 08 sc 0E up",
                "U+043F down", "U+043F up", "U+0440 down", "U+0440 up",
                "vk 20 sc 39 down", "vk 20 sc 39 up",
            ],
            events.Select(Summary));
    }

    [Theory]
    [InlineData(BoundaryKind.Space, "vk 20 sc 39")]
    [InlineData(BoundaryKind.Enter, "vk 0D sc 1C")]
    [InlineData(BoundaryKind.Tab, "vk 09 sc 0F")]
    public void Of_ReEmitsTheBoundaryAsARealKey(BoundaryKind boundary, string key)
    {
        NativeMethods.Input[] events = CorrectionEvents.Of(new ReplacementPlan(1, "x", boundary, targetLayout: null, "y"));

        Assert.Equal([$"{key} down", $"{key} up"], events[^2..].Select(Summary));
    }

    [Fact]
    public void Of_WithoutABoundary_EndsWithTheText()
    {
        NativeMethods.Input[] events = CorrectionEvents.Of(new ReplacementPlan(1, "ж", BoundaryKind.None, targetLayout: null, ";"));

        Assert.Equal(["vk 08 sc 0E down", "vk 08 sc 0E up", "U+0436 down", "U+0436 up"], events.Select(Summary));
    }

    [Fact]
    public void Of_SendsEachUtf16UnitOfACharacterOutsideTheBmp_AsAKeyOfItsOwn()
    {
        // Modifier letter apostrophe, yi, ghe with upturn, and U+1F994 (hedgehog), whose UTF-16 is D83E DD94.
        NativeMethods.Input[] events = CorrectionEvents.Of(new ReplacementPlan(0, "ʼїґ\U0001F994", BoundaryKind.None, targetLayout: null, string.Empty));

        Assert.Equal(
            [
                "U+02BC down", "U+02BC up", "U+0457 down", "U+0457 up", "U+0491 down", "U+0491 up",
                "U+D83E down", "U+D83E up", "U+DD94 down", "U+DD94 up",
            ],
            events.Select(Summary));
    }

    [Fact]
    public void Of_OnlyDeletes_WhenThePlanTypesNothing()
    {
        NativeMethods.Input[] events = CorrectionEvents.Of(new ReplacementPlan(3, string.Empty, BoundaryKind.None, targetLayout: null, "abc"));

        Assert.Equal(6, events.Length);
        Assert.All(events, e => Assert.StartsWith("vk 08 sc 0E", Summary(e), StringComparison.Ordinal));
    }

    [Fact]
    public void Of_MarksEveryEventAsAKeyboardEventOfACorrection()
    {
        NativeMethods.Input[] events = CorrectionEvents.Of(new ReplacementPlan(6, "привет", BoundaryKind.Enter, new LayoutId("00000419"), "ghbdtn"));

        Assert.Equal(26, events.Length);
        Assert.All(events, e => Assert.Equal(
            (NativeMethods.InputKeyboard, InputMarkers.Correction, 0u),
            (e.Type, (ulong)e.Keyboard.ExtraInfo, e.Keyboard.Time)));
    }

    /// <summary>
    /// An event as "vk XX sc YY down|up" for a key sent by virtual key and scan code, "U+XXXX down|up" for a UTF-16 unit
    /// sent as Unicode, and with its flags for anything else.
    /// </summary>
    private static string Summary(NativeMethods.Input input)
    {
        NativeMethods.KeyboardInput key = input.Keyboard;
        string direction = (key.Flags & NativeMethods.KeyEventKeyUp) != 0 ? "up" : "down";
        return (key.Flags & ~NativeMethods.KeyEventKeyUp) switch
        {
            0 => $"vk {key.VirtualKey:X2} sc {key.ScanCode:X2} {direction}",
            NativeMethods.KeyEventUnicode when key.VirtualKey == 0 => $"U+{key.ScanCode:X4} {direction}",
            _ => $"flags {key.Flags:X} vk {key.VirtualKey:X2} sc {key.ScanCode:X4} {direction}",
        };
    }
}
