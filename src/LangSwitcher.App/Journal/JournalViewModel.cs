using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.Core;

namespace LangSwitcher.App.Journal;

/// <summary>
/// The view model of the correction journal's window (ARCHITECTURE §10, ADR-0035, ticket 092): the engine's entries, newest
/// first, layout conversions and typo corrections apart. The app's changes come on their own threads and are only posted to
/// the UI thread, where everything is read anew. It holds typed content only while the window is open.
/// </summary>
internal sealed class JournalViewModel : ObservableObject, IDisposable
{
    private readonly IJournalHost _host;
    private readonly Action<Action> _post;
    private readonly TimeProvider _time;
    private readonly CultureInfo _systemCulture;
    private UiTexts? _texts;
    private bool _disposed;

    /// <summary>Creates the view model on the UI thread; it follows the app until it is disposed.</summary>
    /// <param name="host">The running app.</param>
    /// <param name="post">Runs work on the UI thread, later; called from any thread.</param>
    /// <param name="time">The user's time zone.</param>
    /// <param name="systemCulture">The system's UI language.</param>
    internal JournalViewModel(IJournalHost host, Action<Action> post, TimeProvider time, CultureInfo systemCulture)
    {
        _host = host;
        _post = post;
        _time = time;
        _systemCulture = systemCulture;
        ClearCommand = new RelayCommand(_host.Clear, () => !IsLayoutEmpty || !IsTyposEmpty);
        _host.Changed += OnChanged;
        Refresh();
        _host.Follow(true);
    }

    /// <summary>The layout conversions, newest first.</summary>
    public ObservableCollection<JournalRow> Layout { get; } = [];

    /// <summary>The typo corrections, combined ones included, newest first.</summary>
    public ObservableCollection<JournalRow> Typos { get; } = [];

    /// <summary>Whether there is no layout conversion.</summary>
    public bool IsLayoutEmpty { get; private set => SetProperty(ref field, value); }

    /// <summary>Whether there is no typo correction.</summary>
    public bool IsTyposEmpty { get; private set => SetProperty(ref field, value); }

    /// <summary>The window's title.</summary>
    public string TitleText => Texts[TextKey.MenuJournal];

    /// <summary>The header of <see cref="Layout"/>.</summary>
    public string LayoutText => Texts[TextKey.JournalTabLayout];

    /// <summary>The header of <see cref="Typos"/>.</summary>
    public string TyposText => Texts[TextKey.JournalTabTypos];

    /// <summary>What a tab without rows says.</summary>
    public string EmptyText => Texts[TextKey.JournalEmpty];

    /// <summary>Empties the journal, both tabs, for good and without asking (ADR-0054); disabled while it is empty.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>The caption of <see cref="ClearCommand"/>.</summary>
    public string ClearText => Texts[TextKey.JournalClear];

    /// <summary>When "Undo" works.</summary>
    public string UndoNoteText => Texts[TextKey.JournalUndoNote];

    private UiTexts Texts => _texts ??= UiTexts.For(_host.Settings.UiLanguage, _systemCulture);

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        _disposed = true;
        _host.Changed -= OnChanged;
        _host.Follow(false);
    }

    private void OnChanged(object? sender, EventArgs e) => _post(Refresh);

    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        UiTexts texts = UiTexts.For(_host.Settings.UiLanguage, _systemCulture);
        if (texts.Culture.Name != Texts.Culture.Name)
        {
            // Another UI language: every text is made anew.
            _texts = texts;
            Layout.Clear();
            Typos.Clear();
            OnPropertyChanged(string.Empty);
        }

        IReadOnlyList<JournalItem> items = _host.Items;
        Show(Layout, [.. items.Where(item => item.Kind == CorrectionKind.Layout)]);
        Show(Typos, [.. items.Where(item => item.Kind == CorrectionKind.Typo)]);
        IsLayoutEmpty = Layout.Count == 0;
        IsTyposEmpty = Typos.Count == 0;
        ClearCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Entries come first and go last, so the rows that stay keep their order: each is updated, never replaced.</summary>
    private void Show(ObservableCollection<JournalRow> rows, List<JournalItem> items)
    {
        HashSet<JournalItem> stay = [.. items];
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            if (!stay.Contains(rows[i].Item))
            {
                rows.RemoveAt(i);
            }
        }

        for (int i = 0; i < items.Count; i++)
        {
            if (i < rows.Count && rows[i].Item.Equals(items[i]))
            {
                rows[i].Update(items[i]);
            }
            else
            {
                rows.Insert(i, new JournalRow(items[i], _host, Texts, _time.LocalTimeZone));
            }
        }
    }
}
