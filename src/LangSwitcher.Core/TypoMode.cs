namespace LangSwitcher.Core;

/// <summary>
/// What typo correction does at a word boundary (ARCHITECTURE §5.7 step 5, ADR-0035, ticket 082): a setting, <see cref="Hint"/>
/// by default.
/// </summary>
public enum TypoMode
{
    /// <summary>Nothing: no hint, no correction; the conversion cycle has no typo texts (ticket 085).</summary>
    Off = 0,

    /// <summary>Nothing at the boundary; the conversion cycle starts with the typo texts (ticket 085).</summary>
    Hotkey,

    /// <summary>A typo hint where the best typo candidate meets <c>typo.hint</c>; never a correction.</summary>
    Hint,

    /// <summary>A typo correction where the best typo candidate meets its auto set, else a hint where it meets <c>typo.hint</c>.</summary>
    Auto,
}
