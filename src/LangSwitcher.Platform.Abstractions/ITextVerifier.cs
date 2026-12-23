namespace LangSwitcher.Platform.Abstractions;

/// <summary>Reads the text before the caret to confirm a correction is safe (verification, ADR-0008).</summary>
public interface ITextVerifier
{
    /// <summary>Whether the text immediately before the caret ends with the expected text. Never throws for platform failures.</summary>
    /// <param name="expected">The text an undo or a manual conversion is about to replace.</param>
    /// <param name="timeout">How long to wait for the answer (ARCHITECTURE §11.2: 30 ms).</param>
    /// <returns><see cref="VerifyResult.Unavailable"/> on timeout or without text access.</returns>
    Task<VerifyResult> TextBeforeCaretEndsWithAsync(string expected, TimeSpan timeout);

    /// <summary>
    /// Whether the expected text stands alone immediately before the caret (ADR-0043, ADR-0045): the text ends with it, and
    /// white space or the start of the text is right before it. Asked before every automatic conversion: the proof that the
    /// token is a word of its own, joined to no other text. Never throws for platform failures.
    /// </summary>
    /// <param name="expected">The as-typed text of the token; not empty.</param>
    /// <param name="timeout">How long to wait for the answer (ARCHITECTURE §11.2: 30 ms).</param>
    /// <returns>
    /// <see cref="VerifyResult.Mismatch"/> where other text is right before it too;
    /// <see cref="VerifyResult.Unavailable"/> on timeout or without text access.
    /// </returns>
    Task<VerifyResult> WordBeforeCaretIsAsync(string expected, TimeSpan timeout);

    /// <summary>
    /// Whether the expected text is all the text before the caret (ADR-0056): nothing is before it, so that it is the first
    /// word of its field. Asked before a conversion that is right only at a sentence start. Never throws for platform failures.
    /// </summary>
    /// <param name="expected">The as-typed text of the token, or of a retroactive pair; not empty.</param>
    /// <param name="timeout">How long to wait for the answer (ARCHITECTURE §11.2: 30 ms).</param>
    /// <returns>
    /// <see cref="VerifyResult.Mismatch"/> where any other text is before it too, white space included;
    /// <see cref="VerifyResult.Unavailable"/> on timeout or without text access.
    /// </returns>
    Task<VerifyResult> TextBeforeCaretIsAsync(string expected, TimeSpan timeout);
}
