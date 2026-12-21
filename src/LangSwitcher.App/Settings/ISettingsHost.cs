using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>What the settings window shows of the running app and asks of it (ticket 093); the app is behind <see cref="AppSettingsHost"/>.</summary>
internal interface ISettingsHost
{
    /// <summary>The user's settings, as the settings store holds them now.</summary>
    UserSettings Settings { get; }

    /// <summary>The languages of the installed layouts, each once, in Windows' order.</summary>
    IReadOnlyList<string> InstalledLanguages { get; }

    /// <summary>The languages with a pack loaded whole.</summary>
    IReadOnlyList<string> PackLanguages { get; }

    /// <summary>The settings or the installed layouts changed; raised on any thread, read them anew.</summary>
    event EventHandler? Changed;

    /// <summary>Saves settings through the settings store (ticket 061), which applies them live (ticket 093).</summary>
    /// <exception cref="ArgumentException">The store refuses them: nothing changed.</exception>
    void Save(UserSettings settings);
}
