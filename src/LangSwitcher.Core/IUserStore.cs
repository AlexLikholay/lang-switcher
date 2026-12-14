using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The user's own data: user lexicon, exceptions and typo exceptions (ADR-0013, ADR-0027, ADR-0035). Implemented by UserData. Reads are
/// synchronous, in memory and never block, so the decision path never waits on storage. Writes are asynchronous: they
/// update the in-memory view at once (later reads see them) and are persisted in the background; they never block
/// the caller. Learning counters are not stored here; they live in Core's memory only.
/// </summary>
public interface IUserStore
{
    /// <summary>
    /// Whether the user lexicon of a language contains a word, in any case (ticket 041): the word and the entries are
    /// compared lower-cased, apostrophes unified (<see cref="LexiconForms.Lowered"/>), so an entry learned as
    /// <c>Привет</c> at the start of a sentence also counts for <c>привет</c>.
    /// </summary>
    /// <param name="language">A BCP-47 language, e.g. <c>en</c>.</param>
    /// <param name="word">The word, as rendered.</param>
    /// <returns><see langword="true"/> if a manual or learned entry exists.</returns>
    bool ContainsWord(string language, ReadOnlySpan<char> word);

    /// <summary>Whether an exception forbids converting a key sequence in a conversion direction.</summary>
    /// <param name="keySequence">The token core's key sequence; matched ignoring Shift and Caps Lock (ADR-0025).</param>
    /// <param name="fromLanguage">The source language of the conversion direction.</param>
    /// <param name="toLanguage">The target language of the conversion direction.</param>
    /// <returns><see langword="true"/> if the conversion is forbidden.</returns>
    bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage);

    /// <summary>
    /// Adds a word to the user lexicon of a language, kept as given; adding a word that matches an entry
    /// (<see cref="ContainsWord"/>) changes nothing.
    /// </summary>
    /// <param name="language">A BCP-47 language, e.g. <c>en</c>.</param>
    /// <param name="word">The word, as rendered.</param>
    /// <param name="source">Whether the user added it or implicit learning did.</param>
    void AddWord(string language, string word, UserLexiconSource source);

    /// <summary>Records an exception: never convert the key sequence in the conversion direction.</summary>
    /// <param name="keySequence">The token core's key sequence; stored with Shift and Caps Lock normalised.</param>
    /// <param name="fromLanguage">The source language of the conversion direction.</param>
    /// <param name="toLanguage">The target language of the conversion direction.</param>
    /// <param name="source">Whether the user created it or an undo did.</param>
    void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage, ExceptionSource source);

    /// <summary>
    /// Whether a typo exception forbids correcting a word of a language as a typo (ADR-0035, ticket 081): the word and the
    /// entries are compared in their lower-cased lookup form (<see cref="LexiconForms.Lowered"/>), so <c>Пирвет</c> and
    /// <c>пирвет</c> are one. A typo exception never blocks layout conversion.
    /// </summary>
    /// <param name="language">A BCP-47 language, e.g. <c>ru</c>.</param>
    /// <param name="word">The as-typed word, as rendered.</param>
    /// <returns><see langword="true"/> if a typo exception of any source exists.</returns>
    bool HasTypoException(string language, ReadOnlySpan<char> word);

    /// <summary>
    /// Records a typo exception: never correct the word of the language as a typo (ADR-0035). Adding a word that matches an
    /// existing one (<see cref="HasTypoException"/>) changes nothing.
    /// </summary>
    /// <param name="language">A BCP-47 language, e.g. <c>ru</c>.</param>
    /// <param name="word">The as-typed word, as rendered.</param>
    /// <param name="source">Whether the user created it, an undo did, or three ignored typo hints did.</param>
    void AddTypoException(string language, string word, TypoExceptionSource source);
}
