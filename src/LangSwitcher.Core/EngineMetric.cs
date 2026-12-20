namespace LangSwitcher.Core;

/// <summary>
/// Content-free durations the engine records through <c>IDiagnosticsSink</c> (ADR-0011, ticket 015), each timed on the
/// engine's clock over its own span.
/// </summary>
public enum EngineMetric
{
    /// <summary>
    /// Deciding on a token at a held boundary: from taking the boundary to the decision, the read of the current layout
    /// included (ARCHITECTURE §11.2: under 5 ms at p99).
    /// </summary>
    Decision,

    /// <summary>
    /// Verifying the text before the caret before a correction: <c>ITextVerifier.TextBeforeCaretEndsWithAsync</c>, from the
    /// call to its result on the engine thread (ARCHITECTURE §11.2: at most 30 ms; ticket 026).
    /// </summary>
    Verification,

    /// <summary>Applying a correction's plan: <c>ITextInjector.ApplyAsync</c>, from the call to its result on the engine thread.</summary>
    Injection,

    /// <summary>
    /// Switching the layout after an applied correction: <c>ILayoutService.SwitchToAsync</c>, from the call to its
    /// confirmation or timeout on the engine thread.
    /// </summary>
    LayoutSwitch,

    /// <summary>
    /// Reading the settled selection for the deletion rule (ADR-0043, ticket 034): <c>ISelectionReader.GetSelectionAsync</c>,
    /// from the call to its result on the engine thread (at most 30 ms). Never recorded while the rule is off.
    /// </summary>
    SelectionRead,
}
