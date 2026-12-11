namespace LangSwitcher.Platform.Windows;

/// <summary>What a change of the layout of the input with the keyboard focus was (ticket 073).</summary>
internal enum LayoutChangeKind
{
    /// <summary>No change.</summary>
    None,

    /// <summary>The user switched the layout (a buffer reset trigger, the last manual layout of its script).</summary>
    UserInitiated,

    /// <summary>The layout service's own switch, or the focus moving to an input with another layout.</summary>
    NotUserInitiated,
}

/// <summary>
/// Tells the user's own layout switches from the others (ticket 073; decisions of 2026-12-11). Windows notifies no other
/// process of a switch, and the user's switch hotkey sends no request (spike 017): it changes the layout of the thread
/// with the keyboard focus. So the tracker is shown that thread and its layout, and calls a change on the same thread the
/// user's, unless the layout service asked for that layout (<see cref="ExpectOwnSwitch"/>) or the focus has just moved
/// to the thread. The focus moving to a thread with another layout is a change too, not the user's: with "a different
/// input method for each app window" on, each application keeps its own (ticket 013).
/// </summary>
/// <remarks><see cref="Observe"/> is called by one thread at a time; <see cref="ExpectOwnSwitch"/> by any thread.</remarks>
internal sealed class LayoutChangeTracker(TimeProvider time)
{
    /// <summary>
    /// How long after its request a switch to the layout asked for is the service's own: past the 50 ms the service waits
    /// for it, an application may still switch late (017: the slowest confirmed switch took 28.7 ms).
    /// </summary>
    internal static readonly TimeSpan OwnSwitchWindow = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long after the focus moved to a thread a change of that thread's layout is the focus change's: with the per-app
    /// setting off, a thread that becomes active takes the session's layout (ticket 013), which Windows may apply after
    /// the focus moved.
    /// </summary>
    internal static readonly TimeSpan FocusSettling = TimeSpan.FromMilliseconds(100);

    private readonly Lock _expecting = new();
    private readonly List<(Hkl Target, long Since)> _ownSwitches = [];

    private uint _thread;
    private Hkl? _layout;

    /// <summary>When the focus moved to <see cref="_thread"/>; <see langword="null"/> for the first thread observed.</summary>
    private long? _focusSince;

    /// <summary>The layout service is about to ask for <paramref name="target"/>: a switch to it is not the user's.</summary>
    internal void ExpectOwnSwitch(Hkl target)
    {
        long now = time.GetTimestamp();
        lock (_expecting)
        {
            _ownSwitches.Add((target, now));
        }
    }

    /// <summary>
    /// Takes the thread with the keyboard focus and its layout as they are now, and tells what changed since the last
    /// observation. A thread without a layout (none, or a console whose thread is not known yet) is no observation.
    /// </summary>
    internal LayoutChangeKind Observe(uint thread, Hkl? layout)
    {
        if (thread == 0 || layout is not Hkl now)
        {
            return LayoutChangeKind.None;
        }

        long timestamp = time.GetTimestamp();
        if (_layout is not Hkl before)
        {
            // Not known to have just moved: a switch right after the first observation is the user's.
            (_thread, _layout, _focusSince) = (thread, now, null);
            return LayoutChangeKind.None;
        }

        if (thread != _thread)
        {
            (_thread, _layout, _focusSince) = (thread, now, timestamp);
            return now == before ? LayoutChangeKind.None : LayoutChangeKind.NotUserInitiated;
        }

        if (now == before)
        {
            return LayoutChangeKind.None;
        }

        _layout = now;
        return TakeOwnSwitch(now, timestamp) || (_focusSince is long since && time.GetElapsedTime(since, timestamp) < FocusSettling)
            ? LayoutChangeKind.NotUserInitiated
            : LayoutChangeKind.UserInitiated;
    }

    /// <summary>Whether the service asked for <paramref name="layout"/> within its window; the request is used up.</summary>
    private bool TakeOwnSwitch(Hkl layout, long now)
    {
        lock (_expecting)
        {
            _ = _ownSwitches.RemoveAll(own => time.GetElapsedTime(own.Since, now) > OwnSwitchWindow);
            int index = _ownSwitches.FindIndex(own => own.Target == layout);
            if (index < 0)
            {
                return false;
            }

            _ownSwitches.RemoveAt(index);
            return true;
        }
    }
}
