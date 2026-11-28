namespace LangSwitcher.Platform.Abstractions;

/// <summary>Reads the text before the caret to confirm a correction is safe (verification, ADR-0008).</summary>
public interface ITextVerifier
{
    /// <summary>Whether the text immediately before the caret ends with the expected text. Never throws for platform failures.</summary>
    /// <param name="expected">The as-typed text the correction is about to replace.</param>
    /// <param name="timeout">How long to wait for the answer (ARCHITECTURE §11.2: 30 ms).</param>
    /// <returns><see cref="VerifyResult.Unavailable"/> on timeout or without text access.</returns>
    Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout);
}
