using LangSwitcher.App.Tracer;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>
/// The tracer host's focus (ticket 021, tracer-only): the focused input of a process on the allowlist is taken to be a
/// classified field that is no password field, for which the engine arms the gate (ticket 026); every other focus is not classified, so
/// the engine buffers nothing for it.
/// </summary>
public sealed class TracerFocusTests
{
    [Fact]
    public void AtFirst_TheFocusIsNotClassified() => Assert.Equal(default, new TracerFocus().Current);

    [Fact]
    public void AProcessOnTheAllowlist_IsAClassifiedFieldThatIsNoPasswordField()
    {
        var focus = new TracerFocus();

        focus.Follow("Notepad.exe", allowed: true);

        Assert.NotEqual(default, focus.Current.Id);
        Assert.Equal("Notepad.exe", focus.Current.ProcessName);
        Assert.Equal(PasswordStatus.NotPassword, focus.Current.PasswordStatus);
        Assert.False(focus.Current.IsElevated);
    }

    [Theory]
    [InlineData("chrome.exe")]
    [InlineData(null)]
    public void AnyOtherProcess_IsNotClassified(string? processName)
    {
        var focus = new TracerFocus();
        focus.Follow("Notepad.exe", allowed: true);

        focus.Follow(processName, allowed: false);

        Assert.Equal(default, focus.Current);
    }

    [Fact]
    public void ASnapshot_IsReportedWhenItChanges_AndOnlyThen()
    {
        var focus = new TracerFocus();
        var reported = new List<FocusSnapshot>();
        focus.Changed += (_, snapshot) => reported.Add(snapshot);

        focus.Follow("Notepad.exe", allowed: true);
        focus.Follow("Notepad.exe", allowed: true);
        focus.Follow("explorer.exe", allowed: false);
        focus.Follow("explorer.exe", allowed: false);

        Assert.Equal(2, reported.Count);
        Assert.Equal("Notepad.exe", reported[0].ProcessName);
        Assert.Equal(default, reported[1]);
    }

    [Fact]
    public void TwoProcessesOnTheAllowlist_AreTwoFocusContexts()
    {
        var focus = new TracerFocus();
        focus.Follow("notepad.exe", allowed: true);
        FocusContextId notepad = focus.Current.Id;

        focus.Follow("test.exe", allowed: true);

        Assert.NotEqual(notepad, focus.Current.Id);
    }
}
