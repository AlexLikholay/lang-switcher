namespace LangSwitcher.Core;

/// <summary>
/// The one word of a selection that a word addition takes (CONTEXT, ADR-0073, ticket 115), as it stands: from its first
/// letter to its last; and of what the user writes to add a word in the settings (ticket 096).
/// </summary>
public static class SelectedWord
{
    /// <summary>The longest word taken, in UTF-16 units: a longer run of letters is no word.</summary>
    public const int MaxLength = 64;

    /// <summary>The word of a selection.</summary>
    /// <param name="selection">The selection as it was read; null for none.</param>
    /// <param name="word">The word; empty where there is none.</param>
    /// <returns>Null with a word, else why there is none.</returns>
    public static WordAdditionOutcome? Find(string? selection, out string word)
    {
        word = string.Empty;
        ReadOnlySpan<char> text = selection.AsSpan().Trim();
        if (text.IsEmpty)
        {
            return WordAdditionOutcome.NothingSelected;
        }

        int first = -1;
        int last = -1;
        bool hasDigit = false;
        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (char.IsWhiteSpace(character))
            {
                return WordAdditionOutcome.SeveralWords;
            }

            hasDigit |= char.IsDigit(character);
            if (char.IsLetter(character))
            {
                first = first < 0 ? i : first;
                last = i;
            }
        }

        // A digit beside the letters is part of a name (mp3): without it the rest would be another word.
        if (hasDigit || first < 0 || last - first >= MaxLength)
        {
            return WordAdditionOutcome.NoWord;
        }

        word = text[first..(last + 1)].ToString();
        return null;
    }

    /// <summary>
    /// Whether a word can be of a language: its alphabet has every letter, and every other character is one of its in-word
    /// characters, the apostrophes being one (<see cref="LexiconForms.Canonical"/>).
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="language">The language's facts.</param>
    /// <returns><see langword="true"/> if it can.</returns>
    public static bool Fits(string word, ILanguageInfo language)
    {
        foreach (char character in word)
        {
            if (!language.Alphabet.Contains(character)
                && !language.InWordChars.Contains(character)
                && !language.InWordChars.Contains(LexiconForms.Canonical(character)))
            {
                return false;
            }
        }

        return true;
    }
}
