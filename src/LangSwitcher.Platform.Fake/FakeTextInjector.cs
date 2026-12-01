using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="ITextInjector"/> (ticket 020): applies plans to the text surface through the keyboard source's
/// gate, by the rules of the Windows injector (ticket 013): under the first closing only, nothing under a stale one, and
/// in place of the closing key. It completes at once. Each key of a plan counts as a press and a release, as on Windows.
/// </summary>
/// <param name="keyboard">The keyboard source whose gate and surface the plans go through.</param>
public sealed class FakeTextInjector(FakeKeyboardSource keyboard) : ITextInjector
{
    private readonly FakeKeyboardSource _keyboard = keyboard ?? throw new ArgumentNullException(nameof(keyboard));

    /// <summary>
    /// Whether the platform refuses plans it would otherwise apply (<see cref="InjectionStatus.NotInserted"/>): it stands
    /// for the refusals of ticket 013 (foreign input during the hold, another foreground window, Ctrl, Alt or Win down).
    /// The closing key then stays the gate's to replay.
    /// </summary>
    public bool RefusesPlans { get; set; }

    /// <inheritdoc/>
    public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Task.FromResult(_keyboard.Inject(plan, heldGate, RefusesPlans));
    }
}
