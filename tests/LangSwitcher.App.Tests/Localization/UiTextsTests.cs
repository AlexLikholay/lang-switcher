using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Localization;

/// <summary>The UI's texts (ticket 091): complete in English, Russian and Ukrainian, and the language the setting picks.</summary>
public sealed partial class UiTextsTests
{
    public static TheoryData<string> Cultures => [.. UiTexts.Cultures.Select(culture => culture.Name)];

    [Theory]
    [MemberData(nameof(Cultures))]
    public void EveryKey_HasItsTextInEveryLanguage_AndNoTextLacksItsKey(string culture)
    {
        Dictionary<string, string> texts = TextsOf(culture);

        Assert.Equal(Enum.GetNames<TextKey>().Order(StringComparer.Ordinal), texts.Keys.Order(StringComparer.Ordinal));
        Assert.All(texts, text => Assert.False(string.IsNullOrWhiteSpace(text.Value), $"{culture}: {text.Key} is empty."));
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void EveryText_HasThePlaceholdersOfTheEnglishOne(string culture)
    {
        Dictionary<string, string> english = TextsOf("en");

        Assert.All(TextsOf(culture), text => Assert.Equal(Placeholders(english[text.Key]), Placeholders(text.Value)));
    }

    [Theory]
    [InlineData("ru")]
    [InlineData("uk")]
    public void ATranslation_IsNoCopyOfTheEnglishText(string culture)
    {
        Dictionary<string, string> english = TextsOf("en");

        string[] copies = [.. TextsOf(culture).Where(text => text.Value == english[text.Key]).Select(text => text.Key)];

        Assert.Equal([nameof(TextKey.AppName)], copies);
    }

    [Theory]
    [InlineData(UiLanguage.English, "ru-RU", "en")]
    [InlineData(UiLanguage.Russian, "en-US", "ru")]
    [InlineData(UiLanguage.Ukrainian, "en-US", "uk")]
    [InlineData(UiLanguage.System, "en-GB", "en")]
    [InlineData(UiLanguage.System, "ru-UA", "ru")]
    [InlineData(UiLanguage.System, "uk-UA", "uk")]
    [InlineData(UiLanguage.System, "de-DE", "en")]
    public void TheLanguage_IsTheSettings_OrTheSystems_OrEnglish(UiLanguage setting, string system, string expected)
    {
        UiTexts texts = UiTexts.For(setting, CultureInfo.GetCultureInfo(system));

        Assert.Equal(expected, texts.Culture.Name);
        Assert.Equal(TextsOf(expected)[nameof(TextKey.MenuExit)], texts[TextKey.MenuExit]);
    }

    private static Dictionary<string, string> TextsOf(string culture)
    {
        // The neutral resources are the English ones; a translation is read without falling back to them.
        CultureInfo name = culture == "en" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(culture);
        ResourceSet? set = UiTexts.Resources.GetResourceSet(name, createIfNotExists: true, tryParents: false);
        Assert.NotNull(set);
        return set.Cast<System.Collections.DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!, StringComparer.Ordinal);
    }

    private static IEnumerable<string> Placeholders(string text) => PlaceholderPattern().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal);

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex PlaceholderPattern();
}
