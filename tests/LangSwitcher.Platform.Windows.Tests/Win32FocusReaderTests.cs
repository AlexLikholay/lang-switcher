namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The focus as Win32 reports it (ticket 070): the window kinds by class name, the integrity comparison behind
/// <c>IsElevated</c> (ADR-0010; a level that cannot be read counts as above ours), and what it reads of test windows.
/// </summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class Win32FocusReaderTests
{
    /// <summary>The image file name of the test process, which owns every test window.</summary>
    private static readonly string _testProcess = Path.GetFileName(Environment.ProcessPath!);

    [Theory]
    [InlineData("Edit", "Edit")]
    [InlineData("EDIT", "Edit")]
    [InlineData("RichEdit20W", "RichEdit")]
    [InlineData("RICHEDIT50W", "RichEdit")]
    [InlineData("RichEditD2DPT", "RichEdit")]
    [InlineData("ConsoleWindowClass", "Console")]
    [InlineData("Chrome_RenderWidgetHostHWND", "Other")]
    [InlineData("WindowsForms10.EDIT.app.0.141b42a_r6_ad1", "Other")]
    [InlineData("", "Other")]
    public void KindOf_TheClassName(string className, string kind)
    {
        Assert.Equal(Enum.Parse<FocusWindowKind>(kind), Win32FocusReader.KindOf(className));
    }

    [Theory]
    [InlineData(0x3000u, 0x2000u, true)]
    [InlineData(0x4000u, 0x2000u, true)]
    [InlineData(0x2000u, 0x2000u, false)]
    [InlineData(0x1000u, 0x2000u, false)]
    [InlineData(0x2100u, 0x2000u, true)]
    public void IsAbove_ComparesIntegrityLevels(uint theirs, uint ours, bool above)
    {
        Assert.Equal(above, Win32FocusReader.IsAbove(theirs, ours));
    }

    [Fact]
    public void IsAbove_ALevelThatCannotBeRead_CountsAsAbove()
    {
        Assert.True(Win32FocusReader.IsAbove(null, 0x2000));
    }

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public void Read_AnEditInTheForeground_IsItsFocusWindow_OfThisProcess_NotElevated()
    {
        using TestWindow window = TestWindow.Open(TestEdit.Password);

        Win32Focus focus = new Win32FocusReader().Read();

        Assert.Equal(window.Handle, focus.ForegroundWindow);
        Assert.Equal(window.EditHandle, focus.FocusWindow);
        Assert.Equal(FocusWindowKind.Edit, focus.Kind);
        Assert.True(focus.HasPasswordStyle);
        Assert.Equal(_testProcess, focus.ProcessName, ignoreCase: true);
        Assert.False(focus.IsElevated);
        Assert.Equal((window.Handle, window.EditHandle), new Win32FocusReader().ReadWindows());
    }

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public void Read_AWindowWithoutControls_IsItsOwnFocusWindow()
    {
        using TestWindow window = TestWindow.Open();

        Win32Focus focus = new Win32FocusReader().Read();

        Assert.Equal(window.Handle, focus.FocusWindow);
        Assert.Equal(FocusWindowKind.Other, focus.Kind);
        Assert.False(focus.HasPasswordStyle);
    }
}
