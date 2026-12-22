namespace LangSwitcher.Core;

/// <summary>
/// What became of a conversion the engine went on to inject (ARCHITECTURE §5.5, ticket 026): content-free events counted
/// through <c>IDiagnosticsSink</c> beside the <see cref="NoActionReason"/>s, never typed content (ADR-0011).
/// </summary>
internal enum CorrectionOutcome
{
    /// <summary>The platform applied the whole plan: a correction.</summary>
    Applied,

    /// <summary>
    /// The platform inserted nothing: the OS blocked the input, or the platform refused a plan it could not apply safely
    /// (ticket 013). The text is as typed and the closing key is replayed.
    /// </summary>
    NotInserted,

    /// <summary>
    /// The platform inserted part of the plan: the text before the caret is unknown, so nothing is recorded, the layout is
    /// kept and the token buffer forgets its previous token (decision of 2026-12-04).
    /// </summary>
    Partial,

    /// <summary>
    /// The layout switch after a correction was not confirmed within 50 ms (ADR-0009): the text stays corrected and the
    /// held keys are replayed under the layout the target has.
    /// </summary>
    SwitchUnconfirmed,

    /// <summary>
    /// The user undid a correction (ticket 027): the platform applied the undo's plan, which restored the as-typed text
    /// and its Space; the layout switch back is counted as <see cref="SwitchUnconfirmed"/> where it was not confirmed.
    /// </summary>
    Undone,

    /// <summary>
    /// The user's next Backspace after an undo deleted the undone text (ADR-0051, ticket 109): the platform applied the plan,
    /// which types nothing and keeps the layout.
    /// </summary>
    UndoneTextDeleted,

    /// <summary>
    /// The platform applied a plan of a manual conversion (ticket 028): one press of double Right Ctrl typed the next text of
    /// its conversion cycle; a switch that was not confirmed is counted as <see cref="SwitchUnconfirmed"/>.
    /// </summary>
    ManuallyConverted,
}
