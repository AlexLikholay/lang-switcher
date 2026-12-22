namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// What the engine allows the input gate to hold (gate arming, ADR-0021). The default value holds nothing: every
/// boundary and Backspace passes through untouched.
/// </summary>
/// <param name="IsArmed">
/// The engine is <c>Active</c>, the focus is classified and is no password field: the gate may hold a boundary key,
/// once at least 3 printable keys were typed since the last reset (the hook counts them).
/// </param>
/// <param name="IsUndoPending">
/// An undo window is open (ADR-0025) and its first Backspace, which deleted the correction's Space, was released (ADR-0050),
/// or the undo's Backspace was released and the next one deletes the undone text (ADR-0051): the gate holds the next Backspace and reports it as <see cref="UndoRequested"/>.
/// Independent of <paramref name="IsArmed"/>.
/// </param>
public readonly record struct GateArming(bool IsArmed, bool IsUndoPending);
