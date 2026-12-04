namespace LangSwitcher.Core;

/// <summary>
/// A conversion extended by the retroactive pair correction (ADR-0006, ARCHITECTURE §5.4 step 9, ticket 030): its plan
/// replaces the short word before the token, their Space and the token; this tells the parts the plan does not.
/// </summary>
/// <param name="TokenText">The text the token itself converts to: the plan's text after the short word's and the Space.</param>
/// <param name="UndoExceptions">
/// The exceptions an undo of the conversion records for the short word, besides the token's: its core keys from the
/// current language to the language of each layout that types its text.
/// </param>
internal sealed record RetroactivePair(string TokenText, IReadOnlyList<UndoException> UndoExceptions);
