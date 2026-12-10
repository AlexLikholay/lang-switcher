namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Content-free events of the clipboard bridge (ticket 072), counted through its diagnostics sink: why no selection was
/// copied, and what happened to the user's clipboard. The clipboard's content is never reported (ADR-0011).
/// </summary>
public enum ClipboardDiagnostic
{
    /// <summary>The bridge was still at work on an earlier copy (or watching for a late one): nothing copied.</summary>
    Busy,

    /// <summary>
    /// A console has the focus (a classic console window or Windows Terminal): Ctrl+C would interrupt the running program
    /// when nothing is selected, and typed text goes to the input line, not over the selection (decision of 2026-12-10).
    /// Nothing copied.
    /// </summary>
    Console,

    /// <summary>Ctrl, Alt, Shift or Win was down: the copy command would be another shortcut. Nothing copied.</summary>
    ModifierDown,

    /// <summary>Another window kept the clipboard open until the deadline: nothing copied, the clipboard untouched.</summary>
    Locked,

    /// <summary>The clipboard's owner does not answer: reading a format it renders late could hang. Nothing copied.</summary>
    OwnerHung,

    /// <summary>
    /// The clipboard holds a format that cannot be saved byte for byte (a private or GDI handle, owner-displayed data, data
    /// that could not be read): it could not be restored, so nothing is copied (decision of 2026-12-10).
    /// </summary>
    NotRestorable,

    /// <summary>Saving the clipboard took until the deadline: nothing copied.</summary>
    SnapshotTooSlow,

    /// <summary>Windows did not insert the copy command: nothing copied.</summary>
    CopyNotSent,

    /// <summary>The clipboard did not change by the deadline: nothing was copied (no selection), or the copy came late.</summary>
    NothingCopied,

    /// <summary>The application copied something without text: no selection to convert; the clipboard was restored.</summary>
    NoText,

    /// <summary>
    /// A copy came after the deadline, within the late watch: the clipboard was restored, and nothing converted
    /// (decision of 2026-12-10).
    /// </summary>
    LateCopyRestored,

    /// <summary>The clipboard could not be opened, or not every format written, to restore it: the user's clipboard is lost.</summary>
    RestoreFailed,
}

/// <summary>Durations the clipboard bridge records (ticket 072).</summary>
public enum ClipboardMetric
{
    /// <summary>From the copy command sent to the clipboard changed: what the engine's 100 ms budget must cover.</summary>
    Copy,
}
