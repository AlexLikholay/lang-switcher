using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The test window's filter of the keys a test sent (<see cref="TestWindow.KeysSent"/>). Where the session's default
/// layout has AltGr (Ukrainian (Enhanced)), the window's thread starts in it and Windows sends AltGr's synthetic Left
/// Ctrl key-up when the window takes the foreground (ticket 011): a Left Ctrl up the window never got the down of.
/// </summary>
public sealed class TestWindowKeyFilterTests
{
    private static readonly ScanCode _leftCtrl = new(0x1D, IsExtended: false);
    private static readonly ScanCode _rightCtrl = new(0x1D, IsExtended: true);
    private static readonly ScanCode _a = new(0x1E, IsExtended: false);
    private static readonly ScanCode _b = new(0x30, IsExtended: false);

    [Fact]
    public void ALeftCtrlUpWithoutItsDown_IsLeftOut()
    {
        ReceivedKey[] received = [Up(_leftCtrl), Down(_leftCtrl), Down(_a), Up(_a), Up(_leftCtrl)];

        IReadOnlyList<ReceivedKey> kept = TestWindow.KeysSent(received, [_leftCtrl, _a]);

        Assert.Equal([Down(_leftCtrl), Down(_a), Up(_a), Up(_leftCtrl)], kept);
    }

    [Fact]
    public void ALeftCtrlUpAfterItsDown_IsKept_AndAnotherOrphanUpTooAfterwards()
    {
        ReceivedKey[] received = [Down(_leftCtrl), Down(_leftCtrl), Up(_leftCtrl), Up(_leftCtrl)];

        IReadOnlyList<ReceivedKey> kept = TestWindow.KeysSent(received, [_leftCtrl]);

        Assert.Equal([Down(_leftCtrl), Down(_leftCtrl), Up(_leftCtrl)], kept);
    }

    [Fact]
    public void AnOrphanUpOfAnyOtherKey_IsKept_SoThatALeakedKeyUpStillFailsATest()
    {
        ReceivedKey[] received = [Up(_a), Up(_rightCtrl), Down(_b), Up(_b)];

        IReadOnlyList<ReceivedKey> kept = TestWindow.KeysSent(received, [_a, _rightCtrl, _b]);

        Assert.Equal(received, kept);
    }

    [Fact]
    public void KeysTheTestDidNotSend_AreLeftOut()
    {
        ReceivedKey[] received = [Down(_b), Down(_a), Up(_a), Up(_b)];

        IReadOnlyList<ReceivedKey> kept = TestWindow.KeysSent(received, [_a]);

        Assert.Equal([Down(_a), Up(_a)], kept);
    }

    private static ReceivedKey Down(ScanCode code) => new(code, KeyDirection.Down);

    private static ReceivedKey Up(ScanCode code) => new(code, KeyDirection.Up);
}
