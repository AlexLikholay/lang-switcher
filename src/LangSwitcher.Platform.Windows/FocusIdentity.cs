namespace LangSwitcher.Platform.Windows;

/// <summary>A WinEvent the provider follows (ticket 070).</summary>
/// <param name="Window">The window of a focus event (<c>EVENT_OBJECT_FOCUS</c>); 0 for the foreground event.</param>
/// <param name="ObjectId">The focus event's object id.</param>
/// <param name="ChildId">The focus event's child id.</param>
/// <param name="Root">The root window of the focus event's window (<c>GetAncestor(GA_ROOT)</c>); 0 when unknown.</param>
internal readonly record struct FocusEvent(nint Window, int ObjectId, int ChildId, nint Root)
{
    /// <summary><c>EVENT_SYSTEM_FOREGROUND</c>, or a change the provider learns of otherwise.</summary>
    internal static FocusEvent Foreground => default;

    /// <summary><c>EVENT_OBJECT_FOCUS</c> for an object of a window.</summary>
    internal static FocusEvent Focus(nint window, int objectId, int childId, nint root = 0) => new(window, objectId, childId, root);

    internal bool IsFocus => Window != 0;
}

/// <summary>
/// What the provider classified last: the foreground and focus window, and the object of the focus event that named it
/// (its window, object id and child id).
/// </summary>
internal readonly record struct FocusIdentity(nint ForegroundWindow, nint FocusWindow, bool KnowsObject, nint ObjectWindow, int ObjectId, int ChildId)
{
    /// <summary>Nothing followed yet.</summary>
    internal static FocusIdentity None => new(-1, -1, KnowsObject: false, 0, 0, 0);

    /// <summary>
    /// The identity after an event, read with the focus as Win32 reports it then. A change is another foreground or focus
    /// window, or a focus event for another object than one a focus event named before, where the event is the focus
    /// window's or that of a window inside the foreground window: Chromium raises its focus events on its render widget,
    /// a child of the window Win32 names as the focus window. The foreground event and the focus event of one activation,
    /// in either order, and a repeated event are none; a focus event of a window outside the foreground window is none.
    /// </summary>
    internal FocusIdentity Follow(Win32Focus focus, FocusEvent winEvent, out bool changed)
    {
        bool forTheFocus = winEvent.IsFocus
            && (winEvent.Window == focus.FocusWindow || (winEvent.Root != 0 && winEvent.Root == focus.ForegroundWindow));
        if (focus.ForegroundWindow != ForegroundWindow || focus.FocusWindow != FocusWindow)
        {
            changed = true;
            return forTheFocus
                ? new(focus.ForegroundWindow, focus.FocusWindow, KnowsObject: true, winEvent.Window, winEvent.ObjectId, winEvent.ChildId)
                : new(focus.ForegroundWindow, focus.FocusWindow, KnowsObject: false, 0, 0, 0);
        }

        if (!forTheFocus)
        {
            changed = false;
            return this;
        }

        changed = KnowsObject && (winEvent.Window != ObjectWindow || winEvent.ObjectId != ObjectId || winEvent.ChildId != ChildId);
        return this with { KnowsObject = true, ObjectWindow = winEvent.Window, ObjectId = winEvent.ObjectId, ChildId = winEvent.ChildId };
    }
}
