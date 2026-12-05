using System.Text;

namespace EvalHarness;

/// <summary>
/// The normalisation of corpus text (ticket 051), so that the harness types what a user types: one line per document,
/// white space of any kind as one space, the text composed (NFC), and characters none of the layouts types replaced by the
/// ones the user types for them where the text keeps its meaning: quotation marks by <c>"</c>, apostrophes and single
/// quotes by <c>'</c>, dashes, the minus and hyphens by <c>-</c>, the ellipsis by three full stops; stress marks (also where composed into a letter: <c>ѐ</c>, <c>ѝ</c>), soft
/// hyphens and zero-width characters go. Anything else stays as it is: a token with a character its layout cannot type
/// (an accented letter, <c>№</c> on US) is skipped by the harness and counted.
/// </summary>
internal static class CorpusText
{
    private static readonly Dictionary<char, string> _replacements = new()
    {
        ['«'] = "\"", ['»'] = "\"", ['„'] = "\"", ['“'] = "\"", ['”'] = "\"", ['‟'] = "\"", ['″'] = "\"",
        ['‘'] = "'", ['’'] = "'", ['‚'] = "'", ['‛'] = "'", ['ʼ'] = "'", ['′'] = "'",
        ['‐'] = "-", ['‑'] = "-", ['‒'] = "-", ['–'] = "-", ['—'] = "-", ['―'] = "-", ['−'] = "-",
        ['…'] = "...",

        // Stress marks that composition (NFC) joins with their letter.
        ['ѐ'] = "е", ['Ѐ'] = "Е", ['ѝ'] = "и", ['Ѝ'] = "И",
    };

    /// <summary>Characters that go: the combining acute and grave (stress marks), the soft hyphen, zero-width characters.</summary>
    private static readonly HashSet<char> _removed = ['́', '̀', '­', '​', '‌', '‍', '⁠', '﻿'];

    /// <summary>A document's text, normalised.</summary>
    /// <param name="text">The text as a source gives it.</param>
    internal static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string composed = text.Normalize(NormalizationForm.FormC);
        var normalized = new StringBuilder(composed.Length);
        bool space = false;
        foreach (char character in composed)
        {
            if (_removed.Contains(character))
            {
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                space = normalized.Length > 0;
                continue;
            }

            if (space)
            {
                normalized.Append(' ');
                space = false;
            }

            if (_replacements.TryGetValue(character, out string? replacement))
            {
                normalized.Append(replacement);
            }
            else
            {
                normalized.Append(character);
            }
        }

        return normalized.ToString();
    }
}
