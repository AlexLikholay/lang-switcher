using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.Core;

namespace LangSwitcher.App.Journal;

/// <summary>
/// A row of the correction journal's window (ticket 092): one entry for as long as it is shown, so that a press on its
/// buttons always means the entry the user saw, whatever rows came above it meanwhile. Holds typed content.
/// </summary>
internal sealed class JournalRow : ObservableObject
{
    private readonly IJournalHost _host;
    private readonly UiTexts _texts;
    private readonly TimeProvider _time;

    /// <summary>Shows an entry.</summary>
    /// <param name="item">The entry.</param>
    /// <param name="host">What its buttons ask.</param>
    /// <param name="texts">The UI's texts.</param>
    /// <param name="time">The user's clock and time zone.</param>
    internal JournalRow(JournalItem item, IJournalHost host, UiTexts texts, TimeProvider time)
    {
        _host = host;
        _texts = texts;
        _time = time;
        Item = item;
        UndoCommand = new RelayCommand(() => _host.Undo(Item), () => Item.CanUndo);
        NeverLikeThisCommand = new RelayCommand(() => _host.NeverLikeThis(Item), () => Item.CanForbid && !Item.IsForbidden);
        Time = TimeOf(item);
        string direction = item.FromLanguage == item.ToLanguage ? LabelOf(item.FromLanguage) : $"{LabelOf(item.FromLanguage)} → {LabelOf(item.ToLanguage)}";
        Details = item.IsUndo ? $"{direction} · {texts[TextKey.JournalIsUndo]}"
            : item.IsManual ? $"{direction} · {texts[TextKey.JournalManual]}"
            : direction;
    }

    /// <summary>The entry, as published last.</summary>
    internal JournalItem Item { get; private set; }

    /// <summary>When it happened, in the user's time zone: the time, and the day before it once that is not today.</summary>
    public string Time { get; private set => SetProperty(ref field, value); }

    /// <summary>The text replaced and the text in its place.</summary>
    public string Change => $"{Item.AsTyped} → {Item.Text}";

    /// <summary>The languages, and whether it is an undo or the user's own conversion.</summary>
    public string Details { get; }

    /// <summary>The caption of <see cref="UndoCommand"/>.</summary>
    public string UndoText => _texts[TextKey.JournalUndo];

    /// <summary>The caption of <see cref="NeverLikeThisCommand"/>.</summary>
    public string NeverLikeThisText => _texts[Item.IsForbidden ? TextKey.JournalForbidden : TextKey.JournalNeverLikeThis];

    /// <summary>Whether the entry may ever be undone: an undo has no buttons.</summary>
    public bool HasUndo => !Item.IsUndo;

    /// <summary>Whether there is anything to forbid.</summary>
    public bool HasNeverLikeThis => Item.CanForbid;

    /// <summary>Undoes the entry; enabled while its text is right before the caret (ADR-0028).</summary>
    public IRelayCommand UndoCommand { get; }

    /// <summary>Forbids the correction; disabled once the exceptions have it.</summary>
    public IRelayCommand NeverLikeThisCommand { get; }

    /// <summary>The same entry, published anew.</summary>
    internal void Update(JournalItem item)
    {
        Item = item;
        Time = TimeOf(item);
        OnPropertyChanged(nameof(NeverLikeThisText));
        UndoCommand.NotifyCanExecuteChanged();
        NeverLikeThisCommand.NotifyCanExecuteChanged();
    }

    private string TimeOf(JournalItem item)
    {
        DateTimeOffset at = TimeZoneInfo.ConvertTime(item.At, _time.LocalTimeZone);
        string time = at.ToString("T", _texts.Culture);
        return at.Date == _time.GetLocalNow().Date ? time : $"{at.ToString("M", _texts.Culture)}, {time}";
    }

    /// <summary>A language's code in capitals, as on the tray's icon; <c>?</c> for a text of several languages.</summary>
    private static string LabelOf(string? language) => language is null or "und" ? "?" : language.ToUpperInvariant();
}
