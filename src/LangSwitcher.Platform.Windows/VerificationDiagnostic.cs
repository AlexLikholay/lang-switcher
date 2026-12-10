namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Content-free events of the text verifier (ticket 071), counted through the focus context provider's diagnostics sink.
/// The engine counts the results themselves (<c>VerifyMismatch</c>, <c>VerifyUnavailable</c>); these tell why.
/// </summary>
public enum VerificationDiagnostic
{
    /// <summary>
    /// The provider's UIA thread was inside a call, or another verification was still running: <c>Unavailable</c> at
    /// once, without waiting behind it (ADR-0032).
    /// </summary>
    Busy,

    /// <summary>
    /// The current focus snapshot cannot be read: not classified yet, without the text pattern, or not readable
    /// (<c>CanReadText</c> false). <c>Unavailable</c>.
    /// </summary>
    NotReadable,

    /// <summary>
    /// The focus moved on while the verification read, or UIA's focused element is no longer the one the snapshot was
    /// classified from: the text before the caret of the token's field can no longer be confirmed, and the correction must
    /// not reach another field. <c>Mismatch</c>.
    /// </summary>
    FocusMovedOn,

    /// <summary>A call failed, UIA's timeout included: <c>Unavailable</c>.</summary>
    ReadFailed,

    /// <summary>The calls succeeded but gave no range (Firefox's page document, spike 016): <c>Unavailable</c>.</summary>
    NoCaretRange,

    /// <summary>The selection was not empty, so the text before the caret is not the token: <c>Mismatch</c>.</summary>
    SelectionNotEmpty,

    /// <summary>
    /// The text before the caret ended with the token without its last keys, which the application had not shown yet:
    /// read again until the deadline (decision of 2026-12-10). Counted for each read again.
    /// </summary>
    ReadAgain,

    /// <summary>
    /// The verifier's deadline ended the verification (ADR-0032): <c>Mismatch</c> when the last keys never came,
    /// <c>Unavailable</c> when no read had ended.
    /// </summary>
    DeadlinePassed,
}
