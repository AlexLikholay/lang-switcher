using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Journal;

/// <summary>
/// The running app as the correction journal's window sees it (ticket 092): the engine's journal, changed on the engine
/// thread, and the settings, changed on the saving thread, as one <see cref="Changed"/>. One is made for each window.
/// </summary>
internal sealed class AppJournalHost : IJournalHost, IDisposable
{
    private readonly AppHost _app;

    /// <summary>Follows an app until it is disposed.</summary>
    internal AppJournalHost(AppHost app)
    {
        _app = app;
        _app.Engine.JournalChanged += OnJournalChanged;
        _app.Settings.Changed += OnSettingsChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<JournalItem> Items => _app.Engine.JournalItems;

    /// <inheritdoc/>
    public UserSettings Settings => _app.Settings.Current;

    /// <inheritdoc/>
    public void Follow(bool follow) => _app.Engine.FollowJournal(follow);

    /// <inheritdoc/>
    public void Undo(JournalItem item) => _app.Engine.UndoFromJournal(item);

    /// <inheritdoc/>
    public void NeverLikeThis(JournalItem item) => _app.Engine.NeverLikeThis(item);

    /// <inheritdoc/>
    public void Clear() => _app.Engine.ClearJournal();

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        _app.Engine.JournalChanged -= OnJournalChanged;
        _app.Settings.Changed -= OnSettingsChanged;
    }

    private void OnJournalChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
