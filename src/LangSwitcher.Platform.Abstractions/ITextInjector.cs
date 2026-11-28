namespace LangSwitcher.Platform.Abstractions;

/// <summary>Applies replacement plans to the target (ADR-0002, ADR-0021).</summary>
public interface ITextInjector
{
    /// <summary>
    /// Sends the plan's backspaces, text and boundary key as one atomic batch, marked as our own input. Does not
    /// switch the layout (<see cref="ILayoutService.SwitchToAsync"/> does). Never throws for platform failures.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="heldGate">
    /// The closing the plan is applied under (a held boundary or undo request), or <see langword="null"/> when no gate
    /// is held (manual conversion). If that closing was force-opened in the meantime, nothing is sent.
    /// </param>
    /// <returns>What reached the target; <see cref="InjectionStatus.GateTimeout"/> for a stale <paramref name="heldGate"/>.</returns>
    Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate);
}
