using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LangSwitcher.App.Localization;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The view model of the settings window (ARCHITECTURE §10, ticket 093): its pages in the navigation, the one selected, and
/// the window's title. The app's changes come on their own threads and are only posted to the UI thread, where every page
/// reads the settings anew; each control saves its change through the settings store at once, which applies it live.
/// </summary>
internal sealed class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsHost _host;
    private readonly Action<Action> _post;
    private readonly SettingsContext _context;
    private bool _disposed;
    private bool _isWriting;

    /// <summary>Creates the view model on the UI thread; it follows the app until it is disposed.</summary>
    /// <param name="host">The running app.</param>
    /// <param name="post">Runs work on the UI thread, later; called from any thread.</param>
    /// <param name="systemCulture">The system's UI language.</param>
    internal SettingsViewModel(ISettingsHost host, Action<Action> post, CultureInfo systemCulture)
    {
        _host = host;
        _post = post;
        _context = new SettingsContext(host, post, systemCulture);
        Pages =
        [
            new GeneralPage(_context), new LanguagesPage(_context), new CorrectionPage(_context), new FeedbackPage(_context),
            new HotkeysPage(_context), new ProfilesPage(_context), new DictionaryPage(_context), new ExceptionsPage(_context),
            new DataPage(_context, () => Files), new AboutPage(_context, () => Files),
        ];
        SelectedPage = Pages[0];
        _context.Refused += OnRefused;
        _host.Changed += OnChanged;
    }

    /// <summary>The pages, in the navigation's order.</summary>
    public IReadOnlyList<SettingsPage> Pages { get; }

    /// <summary>The page shown.</summary>
    public SettingsPage SelectedPage
    {
        get;
        set
        {
            SettingsPage left = field;
            if (SetProperty(ref field, value ?? field))
            {
                left?.Leave();
                field.Enter();
            }
        }
    }

    /// <summary>The files the user picks and opens, through the window's dialogs (ticket 096); the window gives them.</summary>
    internal IUserFiles Files { get; set; } = null!;

    /// <summary>The window's title.</summary>
    public string TitleText => _context.Texts[TextKey.SettingsTitle];

    /// <summary>The window got the focus: what the page shows of the running applications may have changed (ticket 095).</summary>
    internal void Enter() => SelectedPage.Enter();

    /// <summary>
    /// The window lost the focus: a key capture must not take the keys typed elsewhere (ticket 094), and what is typed there is
    /// corrected again (ticket 096).
    /// </summary>
    internal void Leave()
    {
        FollowWriting(false);
        SelectedPage.Leave();
    }

    /// <summary>Whether the user writes a word for one of the lists: the engine is paused meanwhile (ticket 096).</summary>
    internal void FollowWriting(bool isWriting)
    {
        if (isWriting != _isWriting)
        {
            _isWriting = isWriting;
            _host.PauseForWriting(isWriting);
        }
    }

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        Leave();
        _disposed = true;
        _host.Changed -= OnChanged;
        _context.Refused -= OnRefused;
    }

    private void OnChanged(object? sender, EventArgs e) => _post(Refresh);

    private void OnRefused(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        foreach (SettingsPage page in Pages)
        {
            page.Refresh();
        }

        OnPropertyChanged(nameof(TitleText));
    }
}
