namespace LangSwitcher.Platform.Abstractions;

/// <summary>Which word boundary ended a token, or which boundary key a replacement plan re-emits.</summary>
public enum BoundaryKind
{
    /// <summary>No boundary (e.g. manual conversion of the current token). Also the default value.</summary>
    None = 0,

    /// <summary>Space. Only a Space boundary opens the undo window (ADR-0025).</summary>
    Space,

    /// <summary>Enter.</summary>
    Enter,

    /// <summary>Tab.</summary>
    Tab,
}
