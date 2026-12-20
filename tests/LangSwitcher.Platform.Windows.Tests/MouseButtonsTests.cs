namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Which mouse messages mean that a button went down, and that none is down any more (ticket 034).</summary>
public sealed class MouseButtonsTests
{
    private const uint Move = 0x0200;
    private const uint LeftDown = 0x0201;
    private const uint LeftUp = 0x0202;
    private const uint RightDown = 0x0204;
    private const uint RightUp = 0x0205;
    private const uint MiddleDown = 0x0207;
    private const uint MiddleUp = 0x0208;
    private const uint Wheel = 0x020A;
    private const uint ExtraDown = 0x020B;
    private const uint ExtraUp = 0x020C;

    [Theory]
    [InlineData(LeftDown, LeftUp)]
    [InlineData(RightDown, RightUp)]
    [InlineData(MiddleDown, MiddleUp)]
    [InlineData(ExtraDown, ExtraUp)]
    public void AClick_IsADownAndAnUp_AndMovesBetweenThemAreNothing(uint down, uint up) =>
        Assert.Equal(
            [MouseButtonChange.None, MouseButtonChange.Down, MouseButtonChange.None, MouseButtonChange.None, MouseButtonChange.AllUp],
            Follow(Move, down, Move, Wheel, up));

    [Fact]
    public void AButtonReleasedWhileAnotherIsDown_LeavesTheSelectionOpen() =>
        Assert.Equal(
            [MouseButtonChange.Down, MouseButtonChange.Down, MouseButtonChange.None, MouseButtonChange.AllUp],
            Follow(LeftDown, RightDown, RightUp, LeftUp));

    [Fact]
    public void AMissedRelease_IsMadeGoodByTheNextOne() =>
        Assert.Equal(
            [MouseButtonChange.Down, MouseButtonChange.Down, MouseButtonChange.AllUp, MouseButtonChange.AllUp],
            Follow(LeftDown, LeftDown, LeftUp, LeftUp));

    private static MouseButtonChange[] Follow(params uint[] messages)
    {
        var buttons = new MouseButtons();
        var changes = new MouseButtonChange[messages.Length];
        for (int i = 0; i < messages.Length; i++)
        {
            changes[i] = buttons.Follow(messages[i]);
        }

        return changes;
    }
}
