namespace LangSwitcher.UserData;

/// <summary>The languages user data names: BCP-47 primary subtags in lower case (settings, ticket 061; user-data files, ticket 062).</summary>
internal static class LanguageSubtags
{
    /// <summary>Whether a text is a BCP-47 primary subtag in lower case: 2–3 lower-case ASCII letters.</summary>
    internal static bool IsPrimarySubtag(string text) => text.Length is >= 2 and <= 3 && text.All(char.IsAsciiLetterLower);
}
