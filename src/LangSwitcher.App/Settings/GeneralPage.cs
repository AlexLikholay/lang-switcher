using System.Globalization;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's general page (ticket 093): the UI language, autostart, the update check, off by default (ADR-0017),
/// and the journal's size (ADR-0054).
/// </summary>
internal sealed class GeneralPage(SettingsContext context) : SettingsPage(context)
{
    /// <summary>The UI languages: the system's, then each language of the UI in its own name.</summary>
    public IReadOnlyList<UiLanguageChoice> UiLanguages =>
    [
        new(UiLanguage.System, Texts[TextKey.UiLanguageSystem]),
        new(UiLanguage.English, OwnName("en")),
        new(UiLanguage.Russian, OwnName("ru")),
        new(UiLanguage.Ukrainian, OwnName("uk")),
    ];

    /// <summary>The UI language chosen.</summary>
    public UiLanguageChoice? SelectedUiLanguage
    {
        get => UiLanguages.First(choice => choice.Value == Settings.UiLanguage);
        set
        {
            if (value is not null && value.Value != Settings.UiLanguage)
            {
                Save(settings => settings with { UiLanguage = value.Value }, nameof(SelectedUiLanguage));
            }
        }
    }

    /// <summary>Whether the app starts with Windows.</summary>
    public bool Autostart
    {
        get => Settings.Autostart;
        set => Save(settings => settings with { Autostart = value }, nameof(Autostart));
    }

    /// <summary>Whether the app may check for new versions.</summary>
    public bool UpdateCheck
    {
        get => Settings.UpdateCheck;
        set => Save(settings => settings with { UpdateCheck = value }, nameof(UpdateCheck));
    }

    /// <summary>How many corrections the journal keeps (ADR-0054).</summary>
    public int JournalSize
    {
        get => Settings.JournalSize;
        set => Save(settings => settings with { JournalSize = value }, nameof(JournalSize));
    }

    /// <summary>The sizes of the journal: the list offers no other.</summary>
    public IReadOnlyList<int> JournalSizes => UserSettings.JournalSizes;

    /// <summary>The label of <see cref="JournalSize"/>.</summary>
    public string JournalSizeText => Texts[TextKey.SettingsJournalSize];

    /// <summary>Where the journal is kept, and what a smaller size does.</summary>
    public string JournalSizeNote => Texts[TextKey.SettingsJournalSizeNote];

    /// <summary>The label of <see cref="SelectedUiLanguage"/>.</summary>
    public string UiLanguageText => Texts[TextKey.SettingsUiLanguage];

    /// <summary>The label of <see cref="Autostart"/>.</summary>
    public string AutostartText => Texts[TextKey.SettingsAutostart];

    /// <summary>The label of <see cref="UpdateCheck"/>.</summary>
    public string UpdateCheckText => Texts[TextKey.SettingsUpdateCheck];

    /// <summary>What the update check does and does not.</summary>
    public string UpdateCheckNote => Texts[TextKey.SettingsUpdateCheckNote];

    private protected override TextKey TitleKey => TextKey.SettingsPageGeneral;

    /// <summary>A language's name in that language, capitalised: what a user of it looks for.</summary>
    internal static string OwnName(string language)
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(language);
            string name = culture.NativeName;
            return name.Length == 0 ? language : culture.TextInfo.ToUpper(name[0]) + name[1..];
        }
        catch (CultureNotFoundException)
        {
            return language;
        }
    }
}

/// <summary>A UI language as the list shows it.</summary>
/// <param name="Value">The setting.</param>
/// <param name="Text">Its name.</param>
internal sealed record UiLanguageChoice(UiLanguage Value, string Text);
