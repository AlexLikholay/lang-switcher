namespace LangSwitcher.Core;

/// <summary>What became of a word addition (CONTEXT, ADR-0073, ticket 115); counted content-free.</summary>
public enum WordAdditionOutcome
{
    /// <summary>The word joined the user lexicon.</summary>
    Added,

    /// <summary>Several enabled languages have every letter of the word: the user is asked which it is of; nothing is added yet.</summary>
    LanguageNeeded,

    /// <summary>The user lexicon has the word already.</summary>
    AlreadyAdded,

    /// <summary>No selected text was found.</summary>
    NothingSelected,

    /// <summary>The selection has several words.</summary>
    SeveralWords,

    /// <summary>
    /// The selection is no word of an enabled language, or the last word none of its own: no letters, a digit, or a character
    /// the language has in no word.
    /// </summary>
    NoWord,

    /// <summary>There is no last word: nothing was typed yet, or it was deleted.</summary>
    NoLastWord,

    /// <summary>The focus is a password field, or of an excluded application or an elevated window: nothing was read.</summary>
    NotAllowedHere,

    /// <summary>The selection cannot be read: from the tray, the focus did not return in time to a field whose selection can be.</summary>
    NotReadable,
}
