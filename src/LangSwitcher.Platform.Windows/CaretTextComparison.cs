using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>How the text before the caret compares with the token a correction would replace (ticket 071).</summary>
internal enum CaretTextMatch
{
    /// <summary>It ends with the token: <c>Ok</c>.</summary>
    EndsWithToken,

    /// <summary>
    /// It ends with the token without its last keys (one or more, not all): the application may not have shown them
    /// through UIA yet (spike 016), so it is read again until the deadline.
    /// </summary>
    LastKeysMissing,

    /// <summary>Anything else: <c>Mismatch</c>.</summary>
    Differs,
}

/// <summary>What must be right before the token the text before the caret ends with.</summary>
internal enum CaretTextRule
{
    /// <summary>Anything.</summary>
    EndsWith,

    /// <summary>White space or the text's start (ADR-0043).</summary>
    StandsAlone,

    /// <summary>A line break or the text's start (ADR-0064).</summary>
    StartsALine,
}

/// <summary>Compares the text read before the caret with the expected text (ticket 071), as <see cref="ITextVerifier.EndsWith"/> does (ADR-0071).</summary>
internal static class CaretTextComparison
{
    /// <summary>Compares the text before the caret with the token.</summary>
    /// <param name="textBeforeCaret">The text read; one character more than the token, two where that is a line break of two, fewer at the text's start.</param>
    /// <param name="expected">The token.</param>
    /// <param name="rule">What must be right before the token.</param>
    /// <returns>How they compare.</returns>
    internal static CaretTextMatch Compare(string textBeforeCaret, string expected, CaretTextRule rule = CaretTextRule.EndsWith)
    {
        if (ITextVerifier.EndsWith(textBeforeCaret, expected))
        {
            bool allowed = textBeforeCaret.Length == expected.Length || rule switch
            {
                CaretTextRule.StandsAlone => char.IsWhiteSpace(textBeforeCaret[^(expected.Length + 1)]),
                CaretTextRule.StartsALine => ITextVerifier.IsLineBreak(textBeforeCaret[^(expected.Length + 1)]),
                _ => true,
            };
            return allowed ? CaretTextMatch.EndsWithToken : CaretTextMatch.Differs;
        }

        for (int shown = expected.Length - 1; shown > 0; shown--)
        {
            if (ITextVerifier.EndsWith(textBeforeCaret, expected.AsSpan(0, shown)))
            {
                return CaretTextMatch.LastKeysMissing;
            }
        }

        return CaretTextMatch.Differs;
    }

    /// <summary>
    /// The text read before the caret without what lies before the field (ADR-0065): Chromium moves a range past its element's start
    /// into the page, whose line break before the field would hide that a message starts here. Asked only where a line break is right
    /// before the token, so that leaving the page out never makes a token stand alone that did not.
    /// </summary>
    /// <param name="read">The text read before the caret.</param>
    /// <param name="length">How many characters were asked for: one more than the token has.</param>
    /// <param name="startsBeforeField">Whether what was read starts before the field; <see langword="false"/> where that cannot be told.</param>
    /// <param name="readFromFieldStart">Reads the text from the field's start to the caret; <see langword="null"/> where that failed.</param>
    /// <returns>The field's own text before the caret, or <paramref name="read"/>.</returns>
    internal static string WithinField(string read, int length, Func<bool> startsBeforeField, Func<string?> readFromFieldStart) =>
        read.Length >= length && ITextVerifier.IsLineBreak(read[^length]) && startsBeforeField()
            ? readFromFieldStart() ?? read
            : read;

    /// <summary>Where a text starts (ADR-0064), by the answer to <see cref="CaretTextRule.StartsALine"/>.</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="isAllTheText">Whether nothing was before the text in the read that answered <see cref="VerifyResult.Ok"/>; asked after it.</param>
    /// <returns>The place.</returns>
    internal static async Task<TextPlace> PlaceOfAsync(Task<VerifyResult> answer, Func<bool> isAllTheText) =>
        await answer.ConfigureAwait(false) switch
        {
            VerifyResult.Ok => isAllTheText() ? TextPlace.TextStart : TextPlace.LineStart,
            VerifyResult.Mismatch => TextPlace.Elsewhere,
            _ => TextPlace.Unknown,
        };
}
