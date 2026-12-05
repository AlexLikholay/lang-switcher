namespace LangSwitcher.Core;

/// <summary>
/// The engine settings (CONTEXT): the user's settings the engine reads when it is created, besides the enabled languages
/// (ticket 030). The settings UI (ticket 093) writes them; until then the composition root passes the defaults.
/// </summary>
public sealed record EngineSettings
{
    /// <summary>The defaults: every optional rule off.</summary>
    public static EngineSettings Default { get; } = new();

    /// <summary>
    /// Whether the retroactive pair correction is on (ADR-0006, ARCHITECTURE §5.4 step 9): when a token is converted, the
    /// short word right before it may be converted with it. Off by default.
    /// </summary>
    public bool RetroactivePairCorrection { get; init; }

    /// <summary>
    /// The app profiles (ticket 031): the built-in ones with the user's overrides on top
    /// (<see cref="AppProfiles.WithUserOverrides"/>); the built-in ones alone by default.
    /// </summary>
    public AppProfiles Profiles { get; init; } = AppProfiles.BuiltIn;

    /// <summary>
    /// Sees every decision of the policy with the terms of its scores (ticket 052): EvalHarness's calibration, in process;
    /// none by default.
    /// </summary>
    internal IDecisionObserver? Observer { get; init; }
}
