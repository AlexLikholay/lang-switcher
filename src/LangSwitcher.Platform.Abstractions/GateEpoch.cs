namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Identifier of one closing of the input gate (ADR-0021). The keyboard source issues it with the closing key
/// (<see cref="BoundaryHeld"/>, <see cref="UndoRequested"/>); the engine hands it back to open the gate
/// (<see cref="GateRelease"/>) and to inject under it (<see cref="ITextInjector"/>). Once the gate watchdog has
/// force-opened that closing, the epoch is stale.
/// </summary>
/// <param name="Value">The keyboard source's number for the closing; only compared for equality.</param>
public readonly record struct GateEpoch(long Value);
