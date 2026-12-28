using LangSwitcher.App.Localization;
using LangSwitcher.Core;

namespace LangSwitcher.App.Hints;

/// <summary>What the tray's tooltip and the hint popup say of a typo hint (ADR-0035, ADR-0077).</summary>
internal static class HintTexts
{
    /// <summary>The most of each of a hint's two words that is shown: Windows cuts a tooltip at 127 characters.</summary>
    private const int MaxWordLength = 40;

    /// <summary>The words as typed and suggested, or only that there may be a typo.</summary>
    /// <param name="texts">The UI's texts.</param>
    /// <param name="hint">The hint; typed content.</param>
    /// <param name="hidesWords">Whether the words are not to be shown.</param>
    internal static string Of(UiTexts texts, TypoHint hint, bool hidesWords) => hidesWords
        ? texts[TextKey.TooltipTypoHintWithoutWords]
        : texts.Format(TextKey.TooltipTypoHint, Shorten(hint.AsTyped), Shorten(hint.Suggestion));

    private static string Shorten(string word) => word.Length <= MaxWordLength ? word : $"{word[..(MaxWordLength - 1)]}…";
}
