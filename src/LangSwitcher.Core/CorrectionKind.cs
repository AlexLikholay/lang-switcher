namespace LangSwitcher.Core;

/// <summary>The kind of an automatic correction (ADR-0035, ticket 082), which the correction journal keeps with it.</summary>
public enum CorrectionKind
{
    /// <summary>A layout conversion (ARCHITECTURE §5.4).</summary>
    Layout = 0,

    /// <summary>A typo correction (§5.7); a combined correction (ticket 083) is one too.</summary>
    Typo,
}
