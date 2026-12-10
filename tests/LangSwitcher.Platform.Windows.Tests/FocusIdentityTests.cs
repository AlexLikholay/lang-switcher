namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Which WinEvents are a focus change (ticket 070): another foreground or focus window, or a focus event for another
/// object of the same focus window (fields of a browser page share one window). The foreground event and the focus
/// event of one activation are one change, in either order, and so is a repeated event: each change costs the word
/// being typed.
/// </summary>
public sealed class FocusIdentityTests
{
    private const int Client = -4;
    private static readonly Win32Focus _a = new(0x100, 0x101, FocusWindowKind.Other, HasPasswordStyle: false, "a.exe", IsElevated: false);
    private static readonly Win32Focus _b = new(0x200, 0x201, FocusWindowKind.Other, HasPasswordStyle: false, "b.exe", IsElevated: false);

    [Fact]
    public void AnotherFocusWindow_IsAChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Foreground, out bool firstChanged);

        _ = first.Follow(_b, FocusEvent.Foreground, out bool changed);

        Assert.True(firstChanged);
        Assert.True(changed);
    }

    [Fact]
    public void AnotherFocusWindowOfTheSameForegroundWindow_IsAChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Foreground, out _);

        _ = first.Follow(_a with { FocusWindow = 0x102 }, FocusEvent.Focus(0x102, Client, 0), out bool changed);

        Assert.True(changed);
    }

    [Fact]
    public void TheForegroundEvent_ThenTheFocusEventOfItsWindow_IsOneChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Foreground, out _);

        _ = first.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, 0), out bool changed);

        Assert.False(changed);
    }

    [Fact]
    public void TheFocusEvent_ThenTheForegroundEvent_IsOneChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, 0), out _);

        _ = first.Follow(_a, FocusEvent.Foreground, out bool changed);

        Assert.False(changed);
    }

    [Fact]
    public void AFocusEventForAnotherObjectOfTheSameWindow_IsAChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, -10), out _);

        _ = first.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, -11), out bool changed);

        Assert.True(changed);
    }

    [Fact]
    public void AFocusEventOfAWindowInsideTheForegroundWindow_ForAnotherObject_IsAChange()
    {
        // Chromium raises its focus events on its render widget, a child of the top-level window Win32 names as the
        // focus window (manual check of ticket 070): each field of a page is an object of the render widget.
        const nint renderWidget = 0x105;
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Focus(renderWidget, Client, -1067, root: _a.ForegroundWindow), out _);

        FocusIdentity second = first.Follow(_a, FocusEvent.Focus(renderWidget, Client, -1071, root: _a.ForegroundWindow), out bool changed);
        _ = second.Follow(_a, FocusEvent.Focus(renderWidget, Client, -1071, root: _a.ForegroundWindow), out bool again);

        Assert.True(changed);
        Assert.False(again);
    }

    [Fact]
    public void AFocusEventOfAnotherWindowInsideTheForegroundWindow_IsAChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, 0), out _);

        _ = first.Follow(_a, FocusEvent.Focus(0x105, Client, 0, root: _a.ForegroundWindow), out bool changed);

        Assert.True(changed);
    }

    [Fact]
    public void TheForegroundEvent_ThenAFocusEventInsideTheForegroundWindow_IsOneChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Foreground, out _);

        _ = first.Follow(_a, FocusEvent.Focus(0x105, Client, -1071, root: _a.ForegroundWindow), out bool changed);

        Assert.False(changed);
    }

    [Fact]
    public void TheSameFocusEventAgain_IsNoChange()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, -10), out _);

        _ = first.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, -10), out bool changed);

        Assert.False(changed);
    }

    [Fact]
    public void AFocusEventOfAnotherWindow_ThatLeavesTheFocusWhereItWas_IsNoChange()
    {
        // A window in the background moved the focus among its own controls.
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Focus(_a.FocusWindow, Client, -10), out _);

        _ = first.Follow(_a, FocusEvent.Focus(0x999, Client, 0), out bool changed);

        Assert.False(changed);
    }

    [Fact]
    public void NoForegroundWindow_IsAChange_AndTheFocusComingBackIsOneToo()
    {
        FocusIdentity first = FocusIdentity.None.Follow(_a, FocusEvent.Foreground, out _);

        FocusIdentity none = first.Follow(Win32Focus.None, FocusEvent.Foreground, out bool gone);
        _ = none.Follow(_a, FocusEvent.Foreground, out bool back);

        Assert.True(gone);
        Assert.True(back);
    }
}
