using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Tests.Shared;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>The hook's printable-key count (ticket 012) against the spec table it shares with the token buffer (021).</summary>
public sealed class PrintableKeyCounterTests
{
    public static TheoryData<string> Rows => PrintableKeyCountSpec.Names;

    [Theory]
    [MemberData(nameof(Rows))]
    public void Count_FollowsTheSpecTable(string row)
    {
        PrintableKeyCountRow spec = PrintableKeyCountSpec.Row(row);
        var counter = new PrintableKeyCounter();

        foreach (InputEvent inputEvent in spec.Events)
        {
            Apply(counter, inputEvent);
        }

        Assert.Equal(spec.Count, counter.Count);
    }

    [Fact]
    public void Count_StartsAtZero() => Assert.Equal(0, new PrintableKeyCounter().Count);

    [Fact]
    public void TheFirstKey_IsTheOneTheTokenBeganWith_AndUnknownOnceAnUndoPutKeysBefore()
    {
        // ADR-0081: the gate holds a boundary after one key for some keys only.
        var counter = new PrintableKeyCounter();
        ScanCode s = new(0x1F, IsExtended: false);

        counter.Observe(new Keystroke(s, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 1));
        counter.Observe(new Keystroke(new ScanCode(0x1E, IsExtended: false), KeyKind.Printable, ModifierState.None, KeyDirection.Down, 2));
        Assert.Equal(s, counter.First);

        counter.Reset();
        counter.UndoRequested();
        counter.PutBack(1);
        Assert.Equal((1, null), (counter.Count, counter.First));
    }

    /// <summary>
    /// What the hook does with each event of the stream: its keystrokes, held boundaries and undo requests are observed;
    /// foreign input (ticket 012), a mouse button down and the user's layout switch (ticket 073) reset the count, as the
    /// gate does (<c>InputGateResetTests</c>).
    /// </summary>
    private static void Apply(PrintableKeyCounter counter, InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent keystroke:
                counter.Observe(keystroke.Keystroke);
                break;
            case BoundaryHeld boundary:
                counter.Observe(boundary.Keystroke);
                break;
            case UndoRequested undo:
                counter.Observe(undo.Keystroke);
                break;
            case ForeignInput or MouseDown or LayoutChanged { IsUserInitiated: true }:
                counter.Reset();
                break;
            case LayoutChanged or GateForceOpened:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(inputEvent), inputEvent, "An input event the spec table does not know.");
        }
    }
}
