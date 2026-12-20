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

/// <summary>Compares the text read before the caret with the expected text, ordinally (ticket 071).</summary>
internal static class CaretTextComparison
{
    /// <summary>Compares the text before the caret with the token.</summary>
    /// <param name="textBeforeCaret">The text read; one character more than the token, fewer at the text's start.</param>
    /// <param name="expected">The token.</param>
    /// <param name="standsAlone">Whether white space or the text's start must be right before the token (ADR-0043).</param>
    /// <returns>How they compare.</returns>
    internal static CaretTextMatch Compare(string textBeforeCaret, string expected, bool standsAlone = false)
    {
        if (textBeforeCaret.EndsWith(expected, StringComparison.Ordinal))
        {
            return standsAlone && textBeforeCaret.Length > expected.Length && !char.IsWhiteSpace(textBeforeCaret[^(expected.Length + 1)])
                ? CaretTextMatch.Differs
                : CaretTextMatch.EndsWithToken;
        }

        for (int shown = expected.Length - 1; shown > 0; shown--)
        {
            if (textBeforeCaret.AsSpan().EndsWith(expected.AsSpan(0, shown), StringComparison.Ordinal))
            {
                return CaretTextMatch.LastKeysMissing;
            }
        }

        return CaretTextMatch.Differs;
    }
}
