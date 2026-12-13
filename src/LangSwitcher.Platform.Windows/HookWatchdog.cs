namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The hook watchdog's comparison (ARCHITECTURE §4.1, ADR-0016, ticket 075): Windows removes a low-level hook silently,
/// so the hook thread compares, at each tick, Windows' last input time (<c>GetLastInputInfo</c>) with the time its hooks
/// last saw an event. Input they have not seen is suspected first, since its hook call may still be on its way to the
/// hook thread; it is missed when the hooks still have not seen it at the next check. Times are tick counts in
/// milliseconds (<c>GetTickCount</c>), compared across their wrap. Used on the hook thread only.
/// </summary>
internal sealed class HookWatchdog
{
    private uint _lastHookEvent;
    private uint _suspected;
    private bool _isSuspecting;

    /// <param name="started">The tick count when the hooks were installed: input before it is not theirs to see.</param>
    internal HookWatchdog(uint started) => _lastHookEvent = started;

    /// <summary>The hooks saw an event at <paramref name="time"/> (the tick count in the callback).</summary>
    internal void HookEventSeen(uint time)
    {
        if (IsLater(time, _lastHookEvent))
        {
            _lastHookEvent = time;
        }
    }

    /// <summary>
    /// Compares Windows' last input time with the last event the hooks saw. Returns <see langword="true"/> once for input
    /// suspected at the previous check that the hooks still have not seen; the watchdog then starts over from
    /// <paramref name="lastInput"/>, so the input up to it is reported once.
    /// </summary>
    /// <param name="lastInput">Windows' last input time (<c>LASTINPUTINFO.dwTime</c>).</param>
    internal bool Check(uint lastInput)
    {
        if (_isSuspecting)
        {
            _isSuspecting = false;
            if (IsLater(_suspected, _lastHookEvent))
            {
                _lastHookEvent = IsLater(lastInput, _lastHookEvent) ? lastInput : _lastHookEvent;
                return true;
            }
        }

        if (IsLater(lastInput, _lastHookEvent))
        {
            _suspected = lastInput;
            _isSuspecting = true;
        }

        return false;
    }

    /// <summary>Whether tick count <paramref name="time"/> is later than <paramref name="than"/>, across the wrap.</summary>
    private static bool IsLater(uint time, uint than) => unchecked((int)(time - than)) > 0;
}
