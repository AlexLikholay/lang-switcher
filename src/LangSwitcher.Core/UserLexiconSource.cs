namespace LangSwitcher.Core;

/// <summary>How a user-lexicon entry came to exist (ADR-0013).</summary>
public enum UserLexiconSource
{
    /// <summary>The user added it (settings, journal, "add last word to dictionary").</summary>
    Manual = 0,

    /// <summary>Implicit learning added it after two manual conversions of the same key sequence to the same language.</summary>
    Learned,
}
