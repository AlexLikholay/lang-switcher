using System.Globalization;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// What every page of the settings window shares (ticket 093): the app, the texts in the UI language of the settings, and the
/// one way a page changes a setting. A page reads its settings from the store each time, so it always shows what the store
/// holds, and saves each change at once (061: synchronous; the store applies it live).
/// </summary>
/// <param name="host">The running app.</param>
/// <param name="post">Runs work on the UI thread, later; called from any thread.</param>
/// <param name="systemCulture">The system's UI language.</param>
internal sealed class SettingsContext(ISettingsHost host, Action<Action> post, CultureInfo systemCulture)
{
    private UiTexts? _texts;

    /// <summary>The running app.</summary>
    internal ISettingsHost Host => host;

    /// <summary>Runs work on the UI thread, later; called from any thread.</summary>
    internal void Post(Action action) => post(action);

    /// <summary>The settings as the store holds them now.</summary>
    internal UserSettings Settings => host.Settings;

    /// <summary>The texts in the UI language of the settings.</summary>
    internal UiTexts Texts
    {
        get
        {
            UiTexts texts = UiTexts.For(host.Settings.UiLanguage, systemCulture);
            if (_texts is null || _texts.Culture.Name != texts.Culture.Name)
            {
                _texts = texts;
            }

            return _texts;
        }
    }

    /// <summary>The store refused a change: the pages show the settings as they are.</summary>
    internal event EventHandler? Refused;

    /// <summary>Saves a change of the settings as the store holds them now.</summary>
    /// <param name="change">The change.</param>
    internal void Save(Func<UserSettings, UserSettings> change)
    {
        try
        {
            host.Save(change(host.Settings));
        }
        catch (ArgumentException)
        {
            // The pages make no settings the store refuses (061); should it refuse one, they show what it holds.
            Refused?.Invoke(this, EventArgs.Empty);
        }
    }
}
