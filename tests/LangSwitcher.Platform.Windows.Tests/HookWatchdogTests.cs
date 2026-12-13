namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The hook watchdog's comparison (ticket 075, ADR-0016): at each tick it compares Windows' last input time with the
/// time the hooks last saw an event. Input the hooks have not seen is only suspected at first, as its hook call may
/// still be on its way to the hook thread; it is missed when the hooks still have not seen it at the next tick.
/// </summary>
public sealed class HookWatchdogTests
{
    [Fact]
    public void InputTheHooksSaw_IsNeverMissed()
    {
        var watchdog = new HookWatchdog(started: 1_000);

        watchdog.HookEventSeen(1_100);
        bool first = watchdog.Check(lastInput: 1_100);
        bool second = watchdog.Check(lastInput: 1_100);

        Assert.False(first);
        Assert.False(second);
    }

    [Fact]
    public void InputBeforeTheStart_IsNotMissed()
    {
        var watchdog = new HookWatchdog(started: 1_000);

        bool first = watchdog.Check(lastInput: 990);
        bool second = watchdog.Check(lastInput: 990);

        Assert.False(first);
        Assert.False(second);
    }

    [Fact]
    public void InputTheHooksHaveNotSeen_IsMissedAtTheNextCheck()
    {
        var watchdog = new HookWatchdog(started: 1_000);
        watchdog.HookEventSeen(1_100);

        bool suspected = watchdog.Check(lastInput: 1_200);
        bool missed = watchdog.Check(lastInput: 1_200);

        Assert.False(suspected);
        Assert.True(missed);
    }

    [Fact]
    public void InputTheHooksSeeBeforeTheNextCheck_IsNotMissed()
    {
        // Its hook call was still on its way to the hook thread at the first check.
        var watchdog = new HookWatchdog(started: 1_000);

        bool suspected = watchdog.Check(lastInput: 1_200);
        watchdog.HookEventSeen(1_201);
        bool second = watchdog.Check(lastInput: 1_200);

        Assert.False(suspected);
        Assert.False(second);
    }

    [Fact]
    public void InputSeenAfterTheSuspectedInput_ButNewerInputUnseen_IsMissedOnlyAtTheCheckAfter()
    {
        var watchdog = new HookWatchdog(started: 1_000);

        _ = watchdog.Check(lastInput: 1_200);
        watchdog.HookEventSeen(1_201);
        bool newerSuspected = watchdog.Check(lastInput: 1_300);
        bool newerMissed = watchdog.Check(lastInput: 1_300);

        Assert.False(newerSuspected);
        Assert.True(newerMissed);
    }

    [Fact]
    public void AMiss_IsReportedOnce_AndTheWatchdogStartsOverFromThatInput()
    {
        var watchdog = new HookWatchdog(started: 1_000);
        _ = watchdog.Check(lastInput: 1_200);
        Assert.True(watchdog.Check(lastInput: 1_250));

        bool third = watchdog.Check(lastInput: 1_250);
        bool fourth = watchdog.Check(lastInput: 1_250);

        Assert.False(third);
        Assert.False(fourth);
    }

    [Fact]
    public void Times_AreComparedAcrossTheTickCountWrap()
    {
        // GetTickCount wraps after 49.7 days.
        var watchdog = new HookWatchdog(started: uint.MaxValue - 100);
        watchdog.HookEventSeen(uint.MaxValue - 50);

        bool seenBeforeWrap = watchdog.Check(lastInput: uint.MaxValue - 60);
        bool unseenAfterWrap = watchdog.Check(lastInput: 20);
        bool missed = watchdog.Check(lastInput: 20);

        Assert.False(seenBeforeWrap);
        Assert.False(unseenAfterWrap);
        Assert.True(missed);
    }

    [Fact]
    public void AnOlderHookEventTime_DoesNotTakeBackANewerOne()
    {
        var watchdog = new HookWatchdog(started: 1_000);
        watchdog.HookEventSeen(1_300);

        watchdog.HookEventSeen(1_100);
        bool first = watchdog.Check(lastInput: 1_200);
        bool second = watchdog.Check(lastInput: 1_200);

        Assert.False(first);
        Assert.False(second);
    }
}
