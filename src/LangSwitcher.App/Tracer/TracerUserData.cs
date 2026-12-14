using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 023; ticket 090 replaces it with UserData's store): the user data of the tracer host, which has
/// none. Its user lexicons are empty and it has no exceptions nor typo exceptions; what is added is dropped, so the tracer keeps nothing the
/// user typed (ADR-0027).
/// </summary>
internal sealed class TracerUserData : IUserStore
{
    private TracerUserData()
    {
    }

    /// <summary>The tracer's user data.</summary>
    internal static TracerUserData Instance { get; } = new();

    /// <inheritdoc/>
    public bool ContainsWord(string language, ReadOnlySpan<char> word) => false;

    /// <inheritdoc/>
    public bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage) => false;

    /// <inheritdoc/>
    public void AddWord(string language, string word, UserLexiconSource source)
    {
    }

    /// <inheritdoc/>
    public void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage, ExceptionSource source)
    {
    }

    /// <inheritdoc/>
    public bool HasTypoException(string language, ReadOnlySpan<char> word) => false;

    /// <inheritdoc/>
    public void AddTypoException(string language, string word, TypoExceptionSource source)
    {
    }
}
