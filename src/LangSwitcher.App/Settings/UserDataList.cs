using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LangSwitcher.App.Settings;

/// <summary>A list of the user's records on a page (ticket 096), the last added first. An unchanged list keeps its rows, so that the window does not jump.</summary>
/// <param name="read">The rows of the records as the store has them now, in the order added.</param>
/// <param name="emptyText">What stands in place of the rows while there are none, in the UI language.</param>
internal sealed class UserDataList(Func<IEnumerable<UserDataRow>> read, Func<string> emptyText) : ObservableObject
{
    /// <summary>The rows.</summary>
    public IReadOnlyList<UserDataRow> Rows { get; private set; } = [.. read().Reverse()];

    /// <summary>In place of the rows while there are none; else empty.</summary>
    public string EmptyText => Rows.Count == 0 ? emptyText() : string.Empty;

    /// <summary>Reads the store anew.</summary>
    internal void Refresh()
    {
        UserDataRow[] rows = [.. read().Reverse()];
        if (rows.Length == Rows.Count && rows.Zip(Rows).All(pair => pair.First.IsSameAs(pair.Second)))
        {
            OnPropertyChanged(nameof(EmptyText));
            return;
        }

        Rows = rows;
        OnPropertyChanged(string.Empty);
    }
}

/// <summary>A record of the user's as its list shows it (ticket 096).</summary>
/// <param name="record">The store's record.</param>
/// <param name="text">The word, or what an exception's keys type.</param>
/// <param name="details">Its language or direction, and where it comes from.</param>
/// <param name="removeText">The caption of <see cref="RemoveCommand"/>.</param>
/// <param name="remove">Removes the record.</param>
/// <param name="addText">The caption of <see cref="AddCommand"/>; null where the row offers none.</param>
/// <param name="add">Adds the record's word to the user lexicon.</param>
internal sealed class UserDataRow(object record, string text, string details, string removeText, Action remove, string? addText = null, Action? add = null)
{
    private readonly object _record = record;

    /// <summary>The word, or what an exception's keys type.</summary>
    public string Text { get; } = text;

    /// <summary>Its language or direction, and where it comes from.</summary>
    public string Details { get; } = details;

    /// <summary>The caption of <see cref="RemoveCommand"/>.</summary>
    public string RemoveText { get; } = removeText;

    /// <summary>Removes the record.</summary>
    public IRelayCommand RemoveCommand { get; } = new RelayCommand(remove);

    /// <summary>Whether the row offers <see cref="AddCommand"/>.</summary>
    public bool HasAdd => add is not null;

    /// <summary>The caption of <see cref="AddCommand"/>.</summary>
    public string AddText { get; } = addText ?? string.Empty;

    /// <summary>Adds the record's word to the user lexicon.</summary>
    public IRelayCommand AddCommand { get; } = new RelayCommand(() => add?.Invoke());

    /// <summary>Whether another row shows the same record alike.</summary>
    internal bool IsSameAs(UserDataRow other) =>
        ReferenceEquals(_record, other._record) && Text == other.Text && Details == other.Details && RemoveText == other.RemoveText && AddText == other.AddText;
}
