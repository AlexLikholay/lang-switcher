namespace LangSwitcher.Platform.Abstractions;

/// <summary>Where a text right before the caret starts (ADR-0064), from one read.</summary>
public enum TextPlace
{
    /// <summary>Could not be told: no text access, or no answer within the timeout. Also the default value.</summary>
    Unknown = 0,

    /// <summary>In a line: other text or white space is right before it; or the text before the caret does not end with it.</summary>
    Elsewhere,

    /// <summary>At the start of a line: a line break is right before it.</summary>
    LineStart,

    /// <summary>At the start of the text: nothing is before it.</summary>
    TextStart,
}
