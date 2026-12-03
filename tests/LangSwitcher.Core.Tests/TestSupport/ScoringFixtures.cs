namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>The fixture data of the golden scoring cases (tickets 024 and 025), on the committed thresholds.</summary>
internal static class ScoringFixtures
{
    /// <summary>
    /// The fixture data of the golden cases, with the words given: frequent words (classes 15 to 17) that their language's
    /// character model finds likely (−2 per character and word end); the wrong-layout texts typed here are no words, and
    /// their language's model finds them unlikely (−4.5).
    /// </summary>
    /// <param name="words">More words, each with its class and its log-probability per character and word end.</param>
    /// <returns>The lexicons.</returns>
    internal static TestLexicons Golden(params (string Language, string Word, byte Class, double PerSymbol)[] words) =>
        Words(minVetoFreq: 1, [("en", "hello", 17, -2), ("ru", "привет", 16, -2), ("uk", "привіт", 15, -2), .. words])
            .WithLogProb("en", "ghbdtn", LogProb("ghbdtn", -4.5))
            .WithLogProb("en", "ghbdsn", LogProb("ghbdsn", -4.5))
            .WithLogProb("ru", "руддщ", LogProb("руддщ", -4.5));

    /// <summary>The lexicons of the words given, each with its class and its log-probability per character and word end.</summary>
    /// <param name="minVetoFreq">The minimum veto frequency of every pack.</param>
    /// <param name="words">The words.</param>
    /// <returns>The lexicons.</returns>
    internal static TestLexicons Words(byte minVetoFreq, params (string Language, string Word, byte Class, double PerSymbol)[] words)
    {
        var lexicons = new TestLexicons([.. words.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
        {
            MinVetoFreq = minVetoFreq,
        };
        foreach ((string language, string word, byte frequencyClass, double perSymbol) in words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, LogProb(word, perSymbol));
        }

        return lexicons;
    }

    /// <summary>The log-probability of a word whose characters and end each have the log-probability given.</summary>
    private static double LogProb(string word, double perSymbol) => perSymbol * (word.Length + 1);
}
