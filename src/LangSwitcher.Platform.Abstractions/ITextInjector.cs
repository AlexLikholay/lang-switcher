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
    /// is held (manual conversion). The plan is sent only while that closing is the first one the gate holds; if it was
    /// force-opened in the meantime, nothing is sent. Once any of the plan's events reached the target, the plan takes the
    /// place of the closing key: no opening of that closing replays the key, whatever <see cref="GateRelease.ReplayClosingKey"/>
    /// says, nor does the watchdog (ticket 013).
    /// </param>
    /// <returns>
    /// What reached the target; <see cref="InjectionStatus.GateTimeout"/> for a stale <paramref name="heldGate"/>;
    /// <see cref="InjectionStatus.NotInserted"/> when the platform refuses a plan it cannot apply safely (e.g. input the
    /// engine did not see reached the target during the hold), so the closing key is still the gate's to replay.
    /// </returns>
    Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate);
}
