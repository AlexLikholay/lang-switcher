using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Journal;

/// <summary>What the correction journal's window shows of the running app and asks of it (ticket 092); the app is behind <see cref="AppJournalHost"/>.</summary>
internal interface IJournalHost
{
    /// <summary>The journal's entries, newest first, from any thread. Typed content: never log them.</summary>
    IReadOnlyList<JournalItem> Items { get; }

    /// <summary>The user's settings.</summary>
    UserSettings Settings { get; }

    /// <summary>The entries or the settings changed; raised on any thread, read them anew.</summary>
    event EventHandler? Changed;

    /// <summary>Tells the engine whether the window is open: only then it reads what can be undone.</summary>
    void Follow(bool follow);

    /// <summary>Undoes an entry, where its text is still right before the caret.</summary>
    void Undo(JournalItem item);

    /// <summary>Forbids an entry's correction for good.</summary>
    void NeverLikeThis(JournalItem item);

    /// <summary>Empties the journal, for good.</summary>
    void Clear();
}
