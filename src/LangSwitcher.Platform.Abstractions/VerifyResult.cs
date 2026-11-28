namespace LangSwitcher.Platform.Abstractions;

/// <summary>The outcome of verifying the text before the caret (ADR-0008).</summary>
public enum VerifyResult
{
    /// <summary>
    /// Could not be verified: no text access, or no answer within the timeout. The correction continues only on the
    /// stricter unverified threshold set. Also the default value.
    /// </summary>
    Unavailable = 0,

    /// <summary>The text before the caret ends with the expected text.</summary>
    Ok,

    /// <summary>The text before the caret does not end with the expected text: the correction is aborted.</summary>
    Mismatch,
}
