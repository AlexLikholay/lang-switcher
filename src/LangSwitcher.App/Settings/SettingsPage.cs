using CommunityToolkit.Mvvm.ComponentModel;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// A page of the settings window (ticket 093): its title in the navigation and its controls, each bound to one setting. The
/// pages of ticket 096 join the window's list as further pages.
/// </summary>
internal abstract class SettingsPage(SettingsContext context) : ObservableObject
{
    /// <summary>The page's title in the navigation.</summary>
    public string Title => Texts[TitleKey];

    /// <summary>The key of <see cref="Title"/>.</summary>
    private protected abstract TextKey TitleKey { get; }

    private protected SettingsContext Context => context;

    private protected UserSettings Settings => context.Settings;

    private protected UiTexts Texts => context.Texts;

    /// <summary>The settings, the layouts or the UI language changed: every control reads its setting anew.</summary>
    internal virtual void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>The page is shown: it was chosen, or the window got the focus again.</summary>
    internal virtual void Enter()
    {
    }

    /// <summary>The page is shown no more: another page is, or the window lost the focus or closed.</summary>
    internal virtual void Leave()
    {
    }

    /// <summary>Saves a change, then shows the settings as the store holds them: a refused one shows what was.</summary>
    private protected void Save(Func<UserSettings, UserSettings> change, string property)
    {
        context.Save(change);
        OnPropertyChanged(property);
    }
}
