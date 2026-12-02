namespace LangSwitcher.Core;

/// <summary>
/// Why the decision policy left a token as it is (ARCHITECTURE §5.4): content-free, so that reasons can be counted for
/// diagnostics and EvalHarness (ADR-0011, ADR-0023).
/// </summary>
internal enum NoActionReason
{
    /// <summary>
    /// A no action of ticket 014's tracer rule, which ticket 023 replaces with the steps that give each one its reason
    /// (short word, veto, not eligible and the others).
    /// </summary>
    Unspecified = 0,

    /// <summary>The token filter blocked every candidate (step 3, ADR-0022, ticket 022).</summary>
    Filtered,
}
