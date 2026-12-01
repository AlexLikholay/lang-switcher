using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Tests.Shared;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The fake gate's printable-key count gives every row of the spec table the hook's counter and the token buffer share
/// (ticket 012), so the fake holds a boundary exactly where the hook would.
/// </summary>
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

    /// <summary>
    /// What the fake keyboard source does with each event of the stream: its keystrokes, held boundaries and undo requests
    /// are counted; a mouse button down and the user's layout switch reset the count (foreign input is not scripted on
    /// the fake platform, but resets it as the hook does).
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
