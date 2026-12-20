using System.Globalization;
using System.Resources;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Localization;

/// <summary>The UI's texts in one language (ticket 091): English, Russian or Ukrainian, from the app's resource files.</summary>
internal sealed class UiTexts
{
    private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en");

    /// <summary>The languages the UI has; English is the one for every other system language.</summary>
    internal static IReadOnlyList<CultureInfo> Cultures { get; } = [_english, CultureInfo.GetCultureInfo("ru"), CultureInfo.GetCultureInfo("uk")];

    /// <summary>The resource files, all languages.</summary>
    internal static ResourceManager Resources { get; } = new("LangSwitcher.App.Resources.Strings", typeof(UiTexts).Assembly);

    private UiTexts(CultureInfo culture) => Culture = culture;

    /// <summary>The language of the texts.</summary>
    internal CultureInfo Culture { get; }

    /// <summary>A text.</summary>
    internal string this[TextKey key] => Resources.GetString(key.ToString(), Culture) ?? key.ToString();

    /// <summary>The texts in the language of the setting.</summary>
    /// <param name="language">The setting.</param>
    /// <param name="system">The system's UI language, for <see cref="UiLanguage.System"/>: English where the UI lacks it.</param>
    internal static UiTexts For(UiLanguage language, CultureInfo system)
    {
        string name = language switch
        {
            UiLanguage.English => "en",
            UiLanguage.Russian => "ru",
            UiLanguage.Ukrainian => "uk",
            _ => system.TwoLetterISOLanguageName,
        };
        return new UiTexts(Cultures.FirstOrDefault(culture => culture.Name == name) ?? _english);
    }

    /// <summary>A text with its placeholders filled.</summary>
    internal string Format(TextKey key, params ReadOnlySpan<object?> arguments) => string.Format(Culture, this[key], arguments);
}
