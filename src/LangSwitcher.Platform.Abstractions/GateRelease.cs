namespace LangSwitcher.Platform.Abstractions;

/// <summary>How the engine opens the input gate after a held key (<see cref="IKeyboardSource.OpenGate"/>).</summary>
/// <param name="Epoch">The closing to open. A stale epoch (the watchdog already opened that closing) releases nothing.</param>
/// <param name="ReplayClosingKey">
/// Whether the closing key (the held boundary, or the Backspace of an undo request) is replayed before the queued
/// keys: <see langword="true"/> when nothing was done with it (no action, or a correction that failed before
/// injecting); <see langword="false"/> when the correction re-emitted the boundary or the undo consumed the Backspace.
/// The closing key's key-up goes with it: replayed, or dropped (ticket 012). Once a plan applied under the closing
/// reached the target, the key is not replayed either way (<see cref="ITextInjector.ApplyAsync"/>, ticket 013).
/// </param>
/// <param name="Layout">
/// The layout the queued keys are meant for: the layout the engine switched the target to (a correction's target, an
/// undo's previous layout), or <see langword="null"/> when it did not switch. Queued keys that type text are replayed as
/// scan codes, which the target interprets under its active layout (ARCHITECTURE §5.5, ADR-0030).
/// </param>
public readonly record struct GateRelease(GateEpoch Epoch, bool ReplayClosingKey, LayoutId? Layout);
