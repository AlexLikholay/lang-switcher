namespace LangSwitcher.Core;

/// <summary>How a typo exception came to exist (ADR-0035).</summary>
public enum TypoExceptionSource
{
    /// <summary>The user created it (settings, or "never like this" on a typo entry of the correction journal).</summary>
    Manual = 0,

    /// <summary>An undo of an automatic typo correction created it.</summary>
    Undo,

    /// <summary>Three ignored typo hints for the word created it.</summary>
    Ignored,
}
