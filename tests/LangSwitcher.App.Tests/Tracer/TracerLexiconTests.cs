using LangSwitcher.App.Tracer;
using LangSwitcher.Core;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>The tracer host's hard-coded lexicon (ticket 015, tracer-only): at most 20 words, exact lookups.</summary>
public sealed class TracerLexiconTests
{
    [Fact]
    public void HoldsAtMostTwentyWords()
    {
        int words = TracerLexicon.Words.Values.Sum(list => list.Count);

        Assert.InRange(words, 1, 20);
    }

    [Theory]
    [InlineData("ru", "привет")]
    [InlineData("ru", "как")]
    [InlineData("en", "hello")]
    public void HoldsTheWordsOfTheTracerCases(string language, string word)
    {
        ILexicon lexicon = Assert.IsAssignableFrom<ILexicon>(TracerLexicon.Instance.LexiconFor(language));

        Assert.True(lexicon.TryGetFrequency(word, out byte frequencyClass));
        Assert.True(frequencyClass > 0);
    }

    [Theory]
    [InlineData("ru", "Привет")]
    [InlineData("ru", "привет ")]
    [InlineData("ru", "приве")]
    [InlineData("en", "HELLO")]
    [InlineData("en", "привет")]
    public void LooksUpWordFormsExactly(string language, string word)
    {
        ILexicon lexicon = Assert.IsAssignableFrom<ILexicon>(TracerLexicon.Instance.LexiconFor(language));

        Assert.False(lexicon.TryGetFrequency(word, out byte frequencyClass));
        Assert.Equal(0, frequencyClass);
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("de")]
    [InlineData("")]
    public void ALanguageWithoutWords_HasNoPack(string language)
    {
        Assert.Null(TracerLexicon.Instance.LexiconFor(language));
        Assert.Null(TracerLexicon.Instance.LanguageInfoFor(language));
        Assert.Null(TracerLexicon.Instance.CharModelFor(language));
    }

    [Fact]
    public void EveryLanguageWithWords_HasALexicon_AndNoPackFactsOrCharacterModel()
    {
        // The engine of ticket 014 decides with lexicons only; the tracer has no pack manifest or character model.
        Assert.All(TracerLexicon.Words.Keys, language =>
        {
            Assert.NotNull(TracerLexicon.Instance.LexiconFor(language));
            Assert.Null(TracerLexicon.Instance.LanguageInfoFor(language));
            Assert.Null(TracerLexicon.Instance.CharModelFor(language));
        });
    }
}
