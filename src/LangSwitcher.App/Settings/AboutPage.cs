using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's page about the app (ADR-0018, ticket 096): its version and licence, every pack's sources and licences
/// (CONTEXT: pack attribution), and the third-party software. The licences and notices are in English, as they were given; their
/// whole texts are files next to the app.
/// </summary>
internal sealed class AboutPage : SettingsPage
{
    private readonly Func<IUserFiles> _files;
    private string? _notOpened;

    /// <summary>Creates the page.</summary>
    /// <param name="context">What the pages share.</param>
    /// <param name="files">The files of the window the page is in.</param>
    internal AboutPage(SettingsContext context, Func<IUserFiles> files)
        : base(context)
    {
        _files = files;
        OpenLicenceCommand = new AsyncRelayCommand(() => ShowAsync(LicenceFiles.Licence));
        OpenNoticesCommand = new AsyncRelayCommand(() => ShowAsync(LicenceFiles.Notices));
    }

    /// <summary>The app's name.</summary>
    public string NameText => Texts[TextKey.AppName];

    /// <summary>The app's version.</summary>
    public string VersionText => Texts.Format(TextKey.AboutVersion, AppVersion.Informational);

    /// <summary>The app's licence.</summary>
    public string LicenceText => Texts[TextKey.AboutLicence];

    /// <summary>The caption of <see cref="OpenLicenceCommand"/>.</summary>
    public string OpenLicenceText => Texts[TextKey.AboutOpenLicence];

    /// <summary>Opens the text of the app's licence.</summary>
    public IAsyncRelayCommand OpenLicenceCommand { get; }

    /// <summary>The header of <see cref="Packs"/>.</summary>
    public string PacksText => Texts[TextKey.AboutPacks];

    /// <summary>What the packs' licences are.</summary>
    public string PacksNote => Texts[TextKey.AboutPacksNote];

    /// <summary>The packs, whether their languages are enabled or not.</summary>
    public IReadOnlyList<PackRow> Packs =>
        [.. Context.Host.Packs.Select(pack => new PackRow(GeneralPage.OwnName(pack.Language), pack.Attribution ?? Texts[TextKey.AboutPackFailed]))];

    /// <summary>The header of <see cref="ComponentsText"/>.</summary>
    public string NoticesText => Texts[TextKey.AboutNotices];

    /// <summary>The third-party software in the app, with its licences.</summary>
    public string ComponentsText { get; } = LicenceFiles.ReadComponents();

    /// <summary>The caption of <see cref="OpenNoticesCommand"/>.</summary>
    public string OpenNoticesText => Texts[TextKey.AboutOpenNotices];

    /// <summary>Opens the texts of the third-party software's licences.</summary>
    public IAsyncRelayCommand OpenNoticesCommand { get; }

    /// <summary>The file that could not be opened; empty where none.</summary>
    public string Message => _notOpened is null ? string.Empty : Texts.Format(TextKey.AboutOpenFailed, _notOpened);

    private protected override TextKey TitleKey => TextKey.SettingsPageAbout;

    private async Task ShowAsync(string path)
    {
        _notOpened = File.Exists(path) && await _files().ShowAsync(path) ? null : path;
        OnPropertyChanged(nameof(Message));
    }
}

/// <summary>A pack as the page lists it.</summary>
/// <param name="Name">Its language's own name.</param>
/// <param name="Text">Its sources and their licences, or that it could not be loaded.</param>
internal sealed record PackRow(string Name, string Text);
