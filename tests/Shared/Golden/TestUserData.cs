using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// An in-test <see cref="IUserStore"/> (ticket 023): user-lexicon words and exceptions authored in the test, held in
/// memory. Words are matched as the contract requires, in any case, apostrophes unified (ticket 041); exceptions are
/// matched as the contract requires, by their key-sequence form, Shift and Caps Lock ignored (ADR-0025, ticket 060); typo exceptions in their lower-cased lookup form (ticket 081). Writes update what later reads see.
/// </summary>
internal sealed class TestUserData : IUserStore
{
    private readonly HashSet<(string Language, string Word)> _words = [];
    /// <summary>The exceptions added, in order, each with its source (ticket 027).</summary>
    internal List<(Keystroke[] Keys, string From, string To, ExceptionSource Source)> Exceptions { get; } = [];

    /// <summary>The typo exceptions added, in order, each as given with its source (ticket 081).</summary>
    internal List<(string Language, string Word, TypoExceptionSource Source)> TypoExceptions { get; } = [];

    /// <summary>Every word added to the user lexicon, in order, with its source; the words a test gave it included.</summary>
    internal List<(string Language, string Word, UserLexiconSource Source)> AddedWords { get; } = [];

    /// <summary>Adds a word to the user lexicon of a language, as the user would.</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <param name="word">The word, as rendered.</param>
    /// <returns>This store.</returns>
    internal TestUserData WithWord(string language, string word)
    {
        AddWord(language, word, UserLexiconSource.Manual);
        return this;
    }

    /// <summary>Adds an exception, as the user would.</summary>
    /// <param name="keys">The core's key sequence.</param>
    /// <param name="from">The source language.</param>
    /// <param name="to">The target language.</param>
    /// <returns>This store.</returns>
    internal TestUserData WithException(Keystroke[] keys, string from, string to)
    {
        AddException(keys, from, to, ExceptionSource.Manual);
        return this;
    }

    /// <summary>Adds a typo exception, as the user would (ticket 081).</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <param name="word">The word, as rendered.</param>
    /// <returns>This store.</returns>
    internal TestUserData WithTypoException(string language, string word)
    {
        AddTypoException(language, word, TypoExceptionSource.Manual);
        return this;
    }

    public bool ContainsWord(string language, ReadOnlySpan<char> word) => _words.Contains((language, Lowered(word)));

    public bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage)
    {
        foreach ((Keystroke[] keys, string from, string to, _) in Exceptions)
        {
            if (from == fromLanguage && to == toLanguage && KeySequenceForms.Of(keys) == KeySequenceForms.Of(keySequence))
            {
                return true;
            }
        }

        return false;
    }

    public void AddWord(string language, string word, UserLexiconSource source)
    {
        _words.Add((language, Lowered(word)));
        AddedWords.Add((language, word, source));
    }

    public void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage, ExceptionSource source) =>
        Exceptions.Add((keySequence.ToArray(), fromLanguage, toLanguage, source));

    public bool HasTypoException(string language, ReadOnlySpan<char> word)
    {
        string lowered = Lowered(word);
        return TypoExceptions.Exists(exception => exception.Language == language && Lowered(exception.Word) == lowered);
    }

    public void AddTypoException(string language, string word, TypoExceptionSource source) => TypoExceptions.Add((language, word, source));

    /// <summary>The form a word is matched in: every character <see cref="LexiconForms.Lowered"/>.</summary>
    private static string Lowered(ReadOnlySpan<char> word)
    {
        char[] lowered = new char[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            lowered[i] = LexiconForms.Lowered(word[i]);
        }

        return new string(lowered);
    }
}
