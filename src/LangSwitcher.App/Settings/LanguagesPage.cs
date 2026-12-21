using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using LangSwitcher.App.Localization;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's languages page (ticket 093): a row for each language of an installed layout, of a pack or enabled
/// in the settings. A language can be enabled only where it has both an installed layout and a pack (CONTEXT: candidate set);
/// an enabled one can always be disabled. With none enabled the page warns, and the app keeps the engine paused.
/// </summary>
internal sealed class LanguagesPage : SettingsPage
{
    /// <summary>Creates the page.</summary>
    internal LanguagesPage(SettingsContext context)
        : base(context) => Languages = [.. Codes().Select(code => new LanguageRow(code, this))];

    /// <summary>The languages: those of the installed layouts in Windows' order, then those of the packs, then the other enabled ones.</summary>
    public ObservableCollection<LanguageRow> Languages { get; }

    /// <summary>Whether no language is enabled.</summary>
    public bool IsNoneEnabled => Settings.EnabledLanguages.Count == 0;

    /// <summary>What the page says above the list.</summary>
    public string NoteText => Texts[TextKey.SettingsLanguagesNote];

    /// <summary>The warning while no language is enabled.</summary>
    public string NoneEnabledText => Texts[TextKey.SettingsLanguagesNoneEnabled];

    private protected override TextKey TitleKey => TextKey.SettingsPageLanguages;

    /// <inheritdoc/>
    internal override void Refresh()
    {
        string[] codes = [.. Codes()];
        if (!codes.SequenceEqual(Languages.Select(row => row.Code), StringComparer.Ordinal))
        {
            Languages.Clear();
            foreach (string code in codes)
            {
                Languages.Add(new LanguageRow(code, this));
            }
        }

        foreach (LanguageRow row in Languages)
        {
            row.Refresh();
        }

        base.Refresh();
    }

    /// <summary>Whether a language is enabled.</summary>
    internal bool IsEnabled(string code) => Settings.EnabledLanguages.Contains(code, StringComparer.Ordinal);

    /// <summary>Whether a language has an installed layout.</summary>
    internal bool IsInstalled(string code) => Context.Host.InstalledLanguages.Contains(code, StringComparer.Ordinal);

    /// <summary>Whether a language has a pack.</summary>
    internal bool HasPack(string code) => Context.Host.PackLanguages.Contains(code, StringComparer.Ordinal);

    /// <summary>The note of a language that cannot be enabled; empty for one that can.</summary>
    internal string NoteOf(string code) => (IsInstalled(code), HasPack(code)) switch
    {
        (true, true) => string.Empty,
        (true, false) => Texts[TextKey.LanguageNoDictionary],
        (false, true) => Texts[TextKey.LanguageNoLayout],
        (false, false) => Texts[TextKey.LanguageNoLayoutNoDictionary],
    };

    /// <summary>Enables a language at the end of the user's order, or disables it; refused for one that cannot be enabled.</summary>
    internal void Toggle(string code, bool enable)
    {
        if (enable == IsEnabled(code) || (enable && !(IsInstalled(code) && HasPack(code))))
        {
            return;
        }

        Context.Save(settings => settings with
        {
            EnabledLanguages = enable ? [.. settings.EnabledLanguages, code] : [.. settings.EnabledLanguages.Where(language => language != code)],
        });
        OnPropertyChanged(nameof(IsNoneEnabled));
    }

    private IEnumerable<string> Codes() =>
        Context.Host.InstalledLanguages.Concat(Context.Host.PackLanguages).Concat(Settings.EnabledLanguages).Distinct(StringComparer.Ordinal);
}

/// <summary>A language of the languages page (ticket 093).</summary>
internal sealed class LanguageRow : ObservableObject
{
    private readonly LanguagesPage _page;

    /// <summary>Shows a language.</summary>
    internal LanguageRow(string code, LanguagesPage page)
    {
        Code = code;
        _page = page;
        Name = GeneralPage.OwnName(code);
    }

    /// <summary>The language's code (BCP-47).</summary>
    public string Code { get; }

    /// <summary>The language's name, in that language.</summary>
    public string Name { get; }

    /// <summary>The code in capitals, as on the tray's icon.</summary>
    public string Label => Code.ToUpperInvariant();

    /// <summary>Whether the language is enabled; setting it saves the list, where the language may be enabled.</summary>
    public bool IsEnabled
    {
        get => _page.IsEnabled(Code);
        set
        {
            _page.Toggle(Code, value);
            Refresh();
        }
    }

    /// <summary>Whether the toggle works: an enabled language, or one with an installed layout and a pack.</summary>
    public bool CanToggle => _page.IsEnabled(Code) || (_page.IsInstalled(Code) && _page.HasPack(Code));

    /// <summary>Why the language cannot be enabled; empty where it can.</summary>
    public string Note => _page.NoteOf(Code);

    /// <summary>Reads the row anew.</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
