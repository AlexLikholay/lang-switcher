using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class FocusSnapshotTests
{
    private static readonly FocusContextId _id = new("w1/e7");

    [Fact]
    public void Default_IsTheMostRestrictiveSnapshot()
    {
        FocusSnapshot snapshot = default;

        Assert.Equal(PasswordStatus.Unknown, snapshot.PasswordStatus);
        Assert.False(snapshot.CanReadText);
        Assert.False(snapshot.CanReadSelection);
        Assert.Equal(default, snapshot.Id);
        Assert.Equal(string.Empty, snapshot.ProcessName);
    }

    [Fact]
    public void PasswordStatus_DefaultIsUnknown() => Assert.Equal(PasswordStatus.Unknown, default);

    [Fact]
    public void Constructor_KeepsItsValues()
    {
        var snapshot = new FocusSnapshot(_id, "notepad.exe", PasswordStatus.NotPassword, IsElevated: false, CanReadText: true, CanReadSelection: true);

        Assert.Equal(_id, snapshot.Id);
        Assert.Equal("notepad.exe", snapshot.ProcessName);
        Assert.Equal(PasswordStatus.NotPassword, snapshot.PasswordStatus);
        Assert.False(snapshot.IsElevated);
        Assert.True(snapshot.CanReadText);
        Assert.True(snapshot.CanReadSelection);
    }

    [Fact]
    public void Snapshots_HaveValueEquality()
    {
        var first = new FocusSnapshot(_id, "notepad.exe", PasswordStatus.Password, IsElevated: false, CanReadText: false, CanReadSelection: false);
        var same = new FocusSnapshot(_id, "notepad.exe", PasswordStatus.Password, IsElevated: false, CanReadText: false, CanReadSelection: false);
        var other = new FocusSnapshot(_id, "notepad.exe", PasswordStatus.Unknown, IsElevated: false, CanReadText: false, CanReadSelection: false);

        Assert.Equal(first, same);
        Assert.NotEqual(first, other);
        Assert.NotEqual(default, first);
    }

    [Fact]
    public void Constructor_RejectsTheDefaultId() =>
        Assert.Throws<ArgumentException>(() => new FocusSnapshot(default, "notepad.exe", PasswordStatus.Unknown, false, false, false));

    [Fact]
    public void Constructor_AcceptsAnEmptyProcessNameButNotNull()
    {
        // The name of an elevated process may be unreadable; the snapshot still reports the focus.
        Assert.Equal(string.Empty, new FocusSnapshot(_id, string.Empty, PasswordStatus.Unknown, true, false, false).ProcessName);
        Assert.Throws<ArgumentNullException>(() => new FocusSnapshot(_id, null!, PasswordStatus.Unknown, true, false, false));
    }

    [Fact]
    public void Constructor_RejectsAnUndefinedPasswordStatus() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FocusSnapshot(_id, "notepad.exe", (PasswordStatus)7, false, false, false));
}
