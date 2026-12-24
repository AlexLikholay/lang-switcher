namespace LangSwitcher.Platform.Windows;

/// <summary>Reads the focus from Win32 (ticket 070); called on the provider's event thread, never blocks on a window.</summary>
internal interface IWin32FocusReader
{
    /// <summary>The focus now.</summary>
    Win32Focus Read();

    /// <summary>The foreground window and the window with the keyboard focus now, and nothing else: what the poll compares.</summary>
    (nint ForegroundWindow, nint FocusWindow) ReadWindows();
}

/// <summary>
/// Reads the focused UI Automation element (ticket 070). Created, used and disposed on the provider's UIA thread (MTA);
/// a call may take as long as UIA's timeouts allow.
/// </summary>
internal interface IFocusElementReader : IDisposable
{
    /// <summary>The focused element's properties.</summary>
    FocusRead Read();

    /// <summary>
    /// Reads at most <paramref name="length"/> characters before the caret of the focused element, found anew, when it is
    /// <paramref name="element"/> (the same runtime id), through its text pattern (ticket 071): the caret range where it
    /// has one, else the first range of the selection. A line break of two characters may count as one, so the text may be longer.
    /// Where the element has no caret range, a line break before its own text is left out (ADR-0065). A kept element or pattern can answer with text the application has
    /// since changed (UIA's proxy of a Win32 Edit control), so nothing is kept between reads. The text is for an
    /// in-memory comparison only (ADR-0011).
    /// </summary>
    CaretText ReadBeforeCaret(FocusedElement element, int length);

    /// <summary>
    /// Reads at most <paramref name="length"/> characters of the selection of the focused element, found anew, when it is
    /// <paramref name="element"/> (the same runtime id), through its text pattern's <c>GetSelection</c> (ticket 072). As
    /// for <see cref="ReadBeforeCaret"/>, nothing is kept between reads. The text is typed content: never logged.
    /// </summary>
    SelectionText ReadSelection(FocusedElement element, int length);
}

/// <summary>How a read of the selection ended (ticket 072).</summary>
internal enum SelectionTextStatus
{
    /// <summary>The selected text was read.</summary>
    Read,

    /// <summary>A call failed, UIA's timeout included: nothing is known.</summary>
    Failed,

    /// <summary>The calls succeeded but gave no range: nothing is known.</summary>
    NoRange,

    /// <summary>Nothing is selected: the selection is one empty range at the caret.</summary>
    Empty,

    /// <summary>The selection is more than one range: no one text is the selection.</summary>
    MultipleRanges,

    /// <summary>The focused element is no longer the one the snapshot was classified from: the focus moved on.</summary>
    OtherElement,
}

/// <summary>The selection, as read for a selection's conversion (ticket 072); never logged, never kept.</summary>
/// <param name="Status">How the read ended.</param>
/// <param name="Text">The text read; empty unless <see cref="SelectionTextStatus.Read"/>.</param>
internal readonly record struct SelectionText(SelectionTextStatus Status, string Text)
{
    /// <summary>A read that failed.</summary>
    internal static SelectionText Failed => new(SelectionTextStatus.Failed, string.Empty);

    /// <summary>A read that gave no range.</summary>
    internal static SelectionText NoRange => new(SelectionTextStatus.NoRange, string.Empty);

    /// <summary>Nothing selected.</summary>
    internal static SelectionText Empty => new(SelectionTextStatus.Empty, string.Empty);

    /// <summary>A selection of more than one range.</summary>
    internal static SelectionText MultipleRanges => new(SelectionTextStatus.MultipleRanges, string.Empty);

    /// <summary>Another element has the focus.</summary>
    internal static SelectionText OtherElement => new(SelectionTextStatus.OtherElement, string.Empty);

    /// <summary>Text that was read.</summary>
    internal static SelectionText Of(string text) => new(SelectionTextStatus.Read, text);

    /// <inheritdoc/>
    /// <remarks>Content-free: the length only (ADR-0011).</remarks>
    public override string ToString() => $"SelectionText {{ Status = {Status}, Length = {Text.Length} }}";
}

/// <summary>How a read of the text before the caret ended (ticket 071).</summary>
internal enum CaretTextStatus
{
    /// <summary>The text was read.</summary>
    Read,

    /// <summary>A call failed, UIA's timeout included: nothing is known.</summary>
    Failed,

    /// <summary>The calls succeeded but gave no range (Firefox's page document, spike 016): nothing is known.</summary>
    NoRange,

    /// <summary>The selection is not empty, so where the caret is in it is unknown: the text before the caret is not the token.</summary>
    SelectionNotEmpty,

    /// <summary>The focused element is no longer the one the snapshot was classified from: the focus moved on.</summary>
    OtherElement,
}

/// <summary>The text before the caret, as read for a verification (ticket 071); never logged, never kept.</summary>
/// <param name="Status">How the read ended.</param>
/// <param name="Text">The text read; empty unless <see cref="CaretTextStatus.Read"/>.</param>
internal readonly record struct CaretText(CaretTextStatus Status, string Text)
{
    /// <summary>A read that failed.</summary>
    internal static CaretText Failed => new(CaretTextStatus.Failed, string.Empty);

    /// <summary>A read that gave no range.</summary>
    internal static CaretText NoRange => new(CaretTextStatus.NoRange, string.Empty);

    /// <summary>A selection that is not empty.</summary>
    internal static CaretText SelectionNotEmpty => new(CaretTextStatus.SelectionNotEmpty, string.Empty);

    /// <summary>Another element has the focus.</summary>
    internal static CaretText OtherElement => new(CaretTextStatus.OtherElement, string.Empty);

    /// <summary>Text that was read.</summary>
    internal static CaretText Of(string text) => new(CaretTextStatus.Read, text);

    /// <inheritdoc/>
    /// <remarks>Content-free: the length only (ADR-0011).</remarks>
    public override string ToString() => $"CaretText {{ Status = {Status}, Length = {Text.Length} }}";
}

/// <summary>The provider's times (ticket 070).</summary>
/// <param name="Deadline">
/// How long after a focus change the provider waits for UIA before it publishes the snapshot from Win32 alone: its own
/// deadline, as UIA's timeouts cannot be shorter than 50 ms and return after 51–116 ms (ADR-0032).
/// </param>
/// <param name="RetryInterval">The pause before the focused element is read again when the read failed or the element did not have the keyboard focus.</param>
/// <param name="RetryFor">
/// How long after the focus change a failed read or an element without the keyboard focus is read again: Chromium and
/// Electron answer the first query with their window's pane and give the field 61–135 ms later, and UIA's first query
/// to an application takes 14–72 ms against its 50 ms timeouts (spike 016).
/// </param>
/// <param name="PollInterval">
/// How often the event thread reads the foreground and focus windows again, for a change no WinEvent reported: Windows
/// raises no foreground event when the foreground moves between threads that share their input state (ticket 070).
/// </param>
/// <param name="ReadAgainInterval">
/// The pause before the text before the caret is read again when it lacks the token's last keys: an application can show
/// the last key through UIA up to 79 ms after it was typed (spike 016), so the verifier reads again until its deadline
/// (ticket 071, decision of 2026-12-10).
/// </param>
internal readonly record struct FocusTimings(
    TimeSpan Deadline, TimeSpan RetryInterval, TimeSpan RetryFor, TimeSpan PollInterval, TimeSpan ReadAgainInterval)
{
    /// <summary>The product's times: 50 ms (ADR-0032), 25 ms, 500 ms, 100 ms, 2 ms.</summary>
    internal static FocusTimings Default => new(
        TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(25), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(2));
}
