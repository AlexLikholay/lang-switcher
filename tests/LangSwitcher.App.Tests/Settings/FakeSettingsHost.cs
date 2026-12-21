using LangSwitcher.App.Settings;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>An app whose settings, layouts and packs the test sets: saves as the store does, and raises what the running one would.</summary>
internal sealed class FakeSettingsHost : ISettingsHost
{
    public UserSettings Settings { get; private set; } = UserSettings.Default with { UiLanguage = UiLanguage.English };

    public IReadOnlyList<string> InstalledLanguages { get; private set; } = ["en", "ru", "uk"];

    public IReadOnlyList<string> PackLanguages { get; init; } = ["en", "ru", "uk"];

    public event EventHandler? Changed;

    /// <summary>Every save, in order.</summary>
    internal List<UserSettings> Saved { get; } = [];

    internal bool HasSubscribers => Changed is not null;

    /// <summary>Saves as the store does: the change is raised on the saving thread, after the write, only when something changed.</summary>
    public void Save(UserSettings settings)
    {
        Saved.Add(settings);
        if (settings != Settings)
        {
            Settings = settings;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The settings change elsewhere: the tray, "delete all my data".</summary>
    internal void Set(UserSettings settings)
    {
        Settings = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The user installs or removes a layout.</summary>
    internal void SetInstalled(params string[] languages)
    {
        InstalledLanguages = languages;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
