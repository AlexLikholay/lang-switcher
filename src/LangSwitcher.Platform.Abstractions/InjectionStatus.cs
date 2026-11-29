namespace LangSwitcher.Platform.Abstractions;

/// <summary>How much of a replacement plan reached the target.</summary>
public enum InjectionStatus
{
    /// <summary>
    /// Nothing was inserted: the OS blocked the input, or the platform refused a plan it could not apply safely (ticket
    /// 013). Also the default value.
    /// </summary>
    NotInserted = 0,

    /// <summary>Every input event of the plan was inserted.</summary>
    Applied,

    /// <summary>Some, but not all, input events were inserted: the text before the caret is in an unknown state.</summary>
    Partial,

    /// <summary>
    /// Nothing was inserted because the gate watchdog had force-opened the closing the plan was meant for (stale
    /// <see cref="GateEpoch"/>); the engine reports <c>NoAction(GateTimeout)</c> (ADR-0021).
    /// </summary>
    GateTimeout,
}
