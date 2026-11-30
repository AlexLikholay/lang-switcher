using LangSwitcher.App.Tracer;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>The tracer host's process allowlist (ticket 015, tracer-only): image file names, compared ignoring case.</summary>
public sealed class TracerAllowlistTests
{
    [Theory]
    [InlineData("notepad.exe")]
    [InlineData("Notepad.exe")]
    [InlineData("NOTEPAD.EXE")]
    public void Notepad_AllowsNotepad(string processName) => Assert.True(TracerAllowlist.Notepad.Allows(processName));

    [Theory]
    [InlineData("notepad")]
    [InlineData("notepad.exe ")]
    [InlineData("notepad++.exe")]
    [InlineData("wordpad.exe")]
    [InlineData("WINWORD.EXE")]
    [InlineData("")]
    [InlineData(null)]
    public void Notepad_AllowsNothingElse(string? processName) => Assert.False(TracerAllowlist.Notepad.Allows(processName));

    [Fact]
    public void AnAllowlist_AllowsTheProcessesItWasGiven()
    {
        var allowlist = new TracerAllowlist("LangSwitcher.E2E.Tests.exe", "dotnet.exe");

        Assert.True(allowlist.Allows("langswitcher.e2e.tests.exe"));
        Assert.True(allowlist.Allows("dotnet.exe"));
        Assert.False(allowlist.Allows("notepad.exe"));
    }

    [Fact]
    public void AnEmptyAllowlist_AllowsNothing() => Assert.False(new TracerAllowlist().Allows("notepad.exe"));
}
