namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Reads the text before the caret to confirm a correction is safe (verification, ADR-0008). Every question compares it with the
/// expected text as <see cref="EndsWith"/> does: what an application changes by itself does not count (ADR-0071).
/// </summary>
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
    /// Where the expected text starts, if the text before the caret ends with it (ADR-0056, ADR-0062, ADR-0064): at the start of the
    /// text, right after a line break, or elsewhere. Asked for the first words the engine saw typed, before a conversion that is
    /// right only at a sentence start and to find the start of a message. Never throws for platform failures.
    /// </summary>
    /// <param name="expected">The as-typed text of the token, with the words before it; not empty.</param>
    /// <param name="timeout">How long to wait for the answer (ARCHITECTURE §11.2: 30 ms).</param>
    /// <returns><see cref="TextPlace.Unknown"/> on timeout or without text access.</returns>
    Task<TextPlace> PlaceBeforeCaretAsync(string expected, TimeSpan timeout);

    /// <summary>Whether a character ends a line: LF, CR, the vertical tab of Word's manual line break, FF, NEL and Unicode's two separators.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Whether it does.</returns>
    static bool IsLineBreak(char character) => character is '\n' or '\r' or '\v' or '\f' or '\u0085' or '\u2028' or '\u2029';

    /// <summary>
    /// Whether a text ends with the expected one, but for what an application changes by itself (ADR-0071): the case of the expected
    /// text's first letter, and which apostrophe it has (<c>'</c>, <c>’</c>, <c>ʼ</c> or <c>‘</c>). Each is one character for one, so
    /// that the lengths are the same.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The expected text.</param>
    /// <returns>Whether it does.</returns>
    static bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> expected)
    {
        if (text.Length < expected.Length)
        {
            return false;
        }

        ReadOnlySpan<char> end = text[^expected.Length..];
        bool isBeforeFirstLetter = true;
        for (int i = 0; i < expected.Length; i++)
        {
            (char shown, char wanted) = (end[i], expected[i]);
            if (IsApostrophe(wanted))
            {
                // U+02BC is a letter to Unicode: it is no first letter.
                if (!IsApostrophe(shown))
                {
                    return false;
                }

                continue;
            }

            bool isFirstLetter = isBeforeFirstLetter && char.IsLetter(wanted);
            isBeforeFirstLetter &= !isFirstLetter;
            if (shown != wanted && !(isFirstLetter && char.ToLowerInvariant(shown) == char.ToLowerInvariant(wanted)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsApostrophe(char character) => character is '\'' or '\u2019' or '\u02BC' or '\u2018';
}
