namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Telling the user's own layout switches from the others (ticket 073; decisions of 2026-12-11): a change of the layout
/// of the thread with the keyboard focus is the user's, unless the layout service asked for it or the focus has just
/// moved to that thread; the focus moving to an input with another layout is a change that is not the user's.
/// </summary>
public sealed class LayoutChangeTrackerTests
{
    private const uint Notepad = 10;
    private const uint Word = 20;

    private static readonly Hkl _us = new(0x04090409);
    private static readonly Hkl _russian = new(0x04190419);
    private static readonly Hkl _ukrainian = new(0x04220422);

    private readonly ManualTimeProvider _time = new();

    [Fact]
    public void TheFirstObservation_IsNoChange()
    {
        var tracker = new LayoutChangeTracker(_time);

        Assert.Equal(LayoutChangeKind.None, tracker.Observe(Notepad, _us));
    }

    [Fact]
    public void ASwitchRightAfterTheFirstObservation_IsTheUsers()
    {
        // The keyboard source starts while the user types: the first thread is not known to have just got the focus.
        var tracker = new LayoutChangeTracker(_time);
        _ = tracker.Observe(Notepad, _us);

        _time.Advance(TimeSpan.FromMilliseconds(5));

        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void TheSameLayoutOnTheSameThread_IsNoChange()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        Assert.Equal(LayoutChangeKind.None, tracker.Observe(Notepad, _us));
    }

    [Fact]
    public void AnotherLayoutOnTheSameThread_IsTheUsersSwitch()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Notepad, _russian));
        Assert.Equal(LayoutChangeKind.None, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void TheLayoutTheServiceAskedFor_IsNotTheUsersSwitch()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        tracker.ExpectOwnSwitch(_russian);
        _time.Advance(TimeSpan.FromMilliseconds(3));

        Assert.Equal(LayoutChangeKind.NotUserInitiated, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void AnOwnSwitch_IsExpectedOnce()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);
        tracker.ExpectOwnSwitch(_russian);
        _ = tracker.Observe(Notepad, _russian);

        // The user switches back and then to Russian again.
        _ = tracker.Observe(Notepad, _us);

        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void AnOwnSwitchToAnotherLayout_LeavesTheUsersSwitchTheUsers()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        tracker.ExpectOwnSwitch(_ukrainian);

        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void AnOwnSwitchThatCameTooLate_IsTheUsers()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        tracker.ExpectOwnSwitch(_russian);
        _time.Advance(LayoutChangeTracker.OwnSwitchWindow + TimeSpan.FromMilliseconds(1));

        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void AnOwnSwitchConfirmedLate_WithinItsWindow_IsStillOurs()
    {
        // 017: the slowest confirmed switch took 28.7 ms; one past the 50 ms budget is ours too.
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        tracker.ExpectOwnSwitch(_russian);
        _time.Advance(TimeSpan.FromMilliseconds(400));

        Assert.Equal(LayoutChangeKind.NotUserInitiated, tracker.Observe(Notepad, _russian));
    }

    [Fact]
    public void TheFocusMovingToAThreadWithAnotherLayout_IsAChangeThatIsNotTheUsers()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        Assert.Equal(LayoutChangeKind.NotUserInitiated, tracker.Observe(Word, _russian));
    }

    [Fact]
    public void TheFocusMovingToAThreadWithTheSameLayout_IsNoChange()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        Assert.Equal(LayoutChangeKind.None, tracker.Observe(Word, _us));
    }

    [Fact]
    public void ALayoutTheNewFocusThreadTakesWhileTheFocusSettles_IsNotTheUsers()
    {
        // With the per-app setting off, a thread that becomes active takes the session's layout (ticket 013): Windows may
        // apply it after the focus moved.
        LayoutChangeTracker tracker = Settled(Notepad, _us);
        _ = tracker.Observe(Word, _us);

        _time.Advance(LayoutChangeTracker.FocusSettling - TimeSpan.FromMilliseconds(1));

        Assert.Equal(LayoutChangeKind.NotUserInitiated, tracker.Observe(Word, _russian));
    }

    [Fact]
    public void ASwitchOnTheNewFocusThreadOnceTheFocusSettled_IsTheUsers()
    {
        LayoutChangeTracker tracker = Settled(Notepad, _us);
        _ = tracker.Observe(Word, _us);

        _time.Advance(LayoutChangeTracker.FocusSettling);

        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Word, _russian));
    }

    [Fact]
    public void NoLayout_IsNoObservation()
    {
        // No foreground window, or a console whose thread is not known yet.
        LayoutChangeTracker tracker = Settled(Notepad, _us);

        Assert.Equal(LayoutChangeKind.None, tracker.Observe(0, null));
        Assert.Equal(LayoutChangeKind.None, tracker.Observe(Word, null));
        Assert.Equal(LayoutChangeKind.UserInitiated, tracker.Observe(Notepad, _russian));
    }

    /// <summary>A tracker that has seen <paramref name="layout"/> on <paramref name="thread"/> long enough for the focus to settle.</summary>
    private LayoutChangeTracker Settled(uint thread, Hkl layout)
    {
        var tracker = new LayoutChangeTracker(_time);
        _ = tracker.Observe(thread, layout);
        _time.Advance(TimeSpan.FromSeconds(5));
        return tracker;
    }
}
