namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// What the engine allows the input gate to hold (gate arming, ADR-0021). The default value holds nothing: every
/// boundary and Backspace passes through untouched.
/// </summary>
/// <param name="IsArmed">
/// The engine is <c>Active</c>, the focus is classified and is no password field: the gate may hold a boundary key,
/// once at least 2 printable keys were typed since the last reset (the hook counts them; ADR-0049), or one of <see cref="OneKeyWords"/>.
/// </param>
/// <param name="IsUndoPending">
/// An undo window is open (ADR-0025) and its first Backspace, which deleted the correction's Space, was released (ADR-0050),
/// or the undo's Backspace was released and the next one deletes the undone text (ADR-0051): the gate holds the next Backspace and reports it as <see cref="UndoRequested"/>.
/// Independent of <paramref name="IsArmed"/>.
/// </param>
public readonly record struct GateArming(bool IsArmed, bool IsUndoPending)
{
    /// <summary>
    /// The keys that type a word by themselves which may be corrected at once in the current layout (ADR-0081, ticket 140): an armed gate holds the boundary after one of them alone too.
    /// <see langword="null"/>, the default, for none. Never changed once published: the hook reads it from its own thread.
    /// </summary>
    public IReadOnlyList<ScanCode>? OneKeyWords { get; init; }
}
