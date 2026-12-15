namespace LangSwitcher.Core;

/// <summary>What typo correction showed at a boundary, counted content-free (ARCHITECTURE §5.7, ticket 082).</summary>
public enum TypoDiagnostic
{
    /// <summary>A typo hint: the best typo candidate met <c>typo.hint</c> and was not applied.</summary>
    Hint = 0,
}
