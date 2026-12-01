using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>The fake focus provider (ticket 020): the unclassified snapshot until a test publishes one.</summary>
public sealed class FakeFocusContextProviderTests
{
    [Fact]
    public void Current_IsTheUnclassifiedSnapshot_UntilOneIsPublished() =>
        Assert.Equal(default, new FakeFocusContextProvider().Current);

    [Fact]
    public void Publish_MakesTheSnapshotCurrent_AndReportsIt()
    {
        var focus = new FakeFocusContextProvider();
        var reported = new List<FocusSnapshot>();
        focus.Changed += (_, snapshot) => reported.Add(snapshot);
        var notepad = new FocusSnapshot(new FocusContextId("notepad/edit"), "notepad.exe", PasswordStatus.NotPassword, false, true, true);

        focus.Publish(notepad);

        Assert.Equal(notepad, focus.Current);
        Assert.Equal([notepad], reported);
    }
}
