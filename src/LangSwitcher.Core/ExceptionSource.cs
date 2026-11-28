namespace LangSwitcher.Core;

/// <summary>How an exception came to exist (ADR-0013).</summary>
public enum ExceptionSource
{
    /// <summary>The user created it (settings, or "never like this" in the correction journal).</summary>
    Manual = 0,

    /// <summary>An undo of an automatic correction created it.</summary>
    Undo,
}
