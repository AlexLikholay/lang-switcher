using LangSwitcher.App.Journal;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Journal;

/// <summary>An app whose journal the test writes: raises what the running one would, and records what the window asks.</summary>
internal sealed class FakeJournalHost : IJournalHost
{
    internal static readonly DateTimeOffset Start = new(2026, 12, 20, 9, 5, 7, TimeSpan.Zero);

    public IReadOnlyList<JournalItem> Items { get; private set; } = [];

    public UserSettings Settings { get; private set; } = UserSettings.Default with { UiLanguage = UiLanguage.English };

    public event EventHandler? Changed;

    /// <summary>Each time the window said whether it is open.</summary>
    internal List<bool> Followed { get; } = [];

    /// <summary>What the window's buttons asked.</summary>
    internal List<(string What, JournalItem Item)> Asked { get; } = [];

    internal bool HasSubscribers => Changed is not null;

    public void Follow(bool follow) => Followed.Add(follow);

    public void Undo(JournalItem item) => Asked.Add(("undo", item));

    public void NeverLikeThis(JournalItem item) => Asked.Add(("never", item));

    /// <summary>How often the window asked to clear the journal.</summary>
    internal int Cleared { get; private set; }

    public void Clear() => Cleared++;

    /// <summary>Publishes the journal, newest first.</summary>
    internal void Publish(params JournalItem[] items)
    {
        Items = items;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Save(UserSettings settings)
    {
        Settings = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A correction made <paramref name="second"/> seconds after <see cref="Start"/>: ghbdtn to привет, or пирвет to привет for a typo.</summary>
    internal static CorrectionJournalEntry Entry(
        int second, CorrectionKind kind = CorrectionKind.Layout, bool isUndo = false, bool isManual = false, string? text = null, string? to = "ru")
    {
        bool typo = kind == CorrectionKind.Typo;
        return new CorrectionJournalEntry(
            Start.AddSeconds(second),
            new FocusContextId("editor"),
            new LayoutId("00000409"),
            typo ? "ru" : "en",
            to,
            new LayoutId("00000419"),
            LayoutSwitched: true,
            typo ? "пирвет" : "ghbdtn",
            text ?? "привет",
            BoundaryKind.Space,
            typo || isUndo || isManual ? [] : [new UndoException([], "en", "ru")],
            isUndo,
            isManual,
            kind,
            typo && !isUndo ? new TypoWord("ru", "пирвет") : null);
    }

    internal static JournalItem Item(CorrectionJournalEntry entry, bool canUndo = false, bool isForbidden = false) => new(entry, canUndo, isForbidden);
}
