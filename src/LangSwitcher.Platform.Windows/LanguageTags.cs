namespace LangSwitcher.Platform.Windows;

/// <summary>From a Windows language id to the language of a layout (ARCHITECTURE §5.2: HKL → LANGID → BCP-47).</summary>
internal static class LanguageTags
{
    /// <summary>BCP-47 for "undetermined": the language of a layout Windows cannot name. No language pack has it.</summary>
    internal const string Undetermined = "und";

    /// <summary>
    /// The language a language pack names for a Windows language id: the primary language subtag of its locale name
    /// (<c>ru-UA</c> → <c>ru</c>), or <see cref="Undetermined"/>. Transient ids (<c>0x2000</c> and up, given to
    /// locales such as ru-UA that have no id of their own) resolve through the user's language list.
    /// </summary>
    internal static string PackLanguageOf(ushort languageId)
    {
        Span<char> name = stackalloc char[NativeMethods.LocaleNameMaxLength];
        int length = NativeMethods.LCIDToLocaleName(languageId, name, name.Length, NativeMethods.LocaleAllowNeutralNames);

        // The length counts the terminating null: 0 is a failure, 1 the nameless invariant locale.
        if (length <= 1)
        {
            return Undetermined;
        }

        // Windows writes the language subtag in lower case, as BCP-47 recommends.
        ReadOnlySpan<char> tag = name[..(length - 1)];
        int separator = tag.IndexOf('-');
        return new string(separator < 0 ? tag : tag[..separator]);
    }
}
