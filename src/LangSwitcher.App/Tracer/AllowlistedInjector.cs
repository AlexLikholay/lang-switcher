using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 removes it): applies a correction only while the foreground window's process is
/// on the allowlist, read again when the correction is applied. The gate's arming follows the foreground a moment late
/// (a WinEvent); this keeps a boundary held just after the foreground left the allowlist from changing anything. The
/// Windows injector then refuses the plan, too, if the foreground window is not the one the closing key was typed in.
/// </summary>
/// <param name="injector">The injector that applies allowed corrections.</param>
/// <param name="allowlist">The tracer's allowlist.</param>
/// <param name="foregroundProcessName">Reads the image file name of the foreground window's process.</param>
internal sealed class AllowlistedInjector(ITextInjector injector, TracerAllowlist allowlist, Func<string?> foregroundProcessName) : ITextInjector
{
    /// <inheritdoc/>
    public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (allowlist.Allows(foregroundProcessName()))
        {
            return injector.ApplyAsync(plan, heldGate);
        }

        // Nothing sent, so the closing key is still the gate's to replay. The Windows injector would have sent a press and
        // a release for every Backspace, every UTF-16 unit of the text and the boundary key (ticket 013).
        int events = 2 * (plan.Backspaces + plan.Text.Length + (plan.Boundary == BoundaryKind.None ? 0 : 1));
        return Task.FromResult(new InjectionResult(InjectionStatus.NotInserted, events, 0));
    }
}
