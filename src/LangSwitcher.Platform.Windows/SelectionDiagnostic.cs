namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Content-free events of the selection reader (ticket 072), counted through the focus context provider's diagnostics
/// sink. Each tells why no selection was given; a selection given is not counted.
/// </summary>
public enum SelectionDiagnostic
{
    /// <summary>The provider's UIA thread was inside a call: no selection at once, without waiting behind it (ADR-0032).</summary>
    Busy,

    /// <summary>
    /// The current focus snapshot cannot be read: not classified yet, without the text pattern, or without a readable
    /// selection (<c>CanReadSelection</c> false).
    /// </summary>
    NotReadable,

    /// <summary>The focus moved on while the selection was read, or UIA's focused element is no longer the classified one.</summary>
    FocusMovedOn,

    /// <summary>A call failed, UIA's timeout included.</summary>
    ReadFailed,

    /// <summary>The calls succeeded but gave no range.</summary>
    NoRange,

    /// <summary>Nothing is selected.</summary>
    NothingSelected,

    /// <summary>The selection is more than one range.</summary>
    MultipleRanges,

    /// <summary>
    /// The selection is longer than the reader reads (<see cref="WindowsSelectionReader.MaxLength"/>): the engine converts
    /// far shorter ones only (ticket 029).
    /// </summary>
    TooLong,

    /// <summary>
    /// The two reads of the selection gave different text: in spike 016, 3 runs of 31 read text that was not the selection
    /// (Edge's contenteditable, Discord, Slack), so only two reads that agree are the selection.
    /// </summary>
    ReadsDisagree,

    /// <summary>The reader's deadline passed before two reads ended (ADR-0032).</summary>
    DeadlinePassed,
}
