using System.Globalization;
using LangSwitcher.App.Journal;
using LangSwitcher.App.Localization;
using LangSwitcher.Core;
using LangSwitcher.UserData;
using Microsoft.Extensions.Time.Testing;
using static LangSwitcher.App.Tests.Journal.FakeJournalHost;

namespace LangSwitcher.App.Tests.Journal;

/// <summary>The correction journal's view model (ticket 092): its rows, their buttons and its texts, on an app the test writes.</summary>
public sealed class JournalViewModelTests : IDisposable
{
    private readonly FakeJournalHost _host = new();
    private readonly Queue<Action> _posted = new();
    private readonly FakeTimeProvider _time = new();
    private JournalViewModel? _viewModel;

    [Fact]
    public void TheRows_AreTheEnginesEntries_NewestFirst_EachInItsTab()
    {
        _host.Publish([.. Enumerable.Range(0, 20).Select(i => Item(Entry(20 - i, i % 4 == 0 ? CorrectionKind.Typo : CorrectionKind.Layout)))]);

        JournalViewModel viewModel = Create();

        Assert.Equal(_host.Items.Where(item => item.Kind == CorrectionKind.Layout), viewModel.Layout.Select(row => row.Item));
        Assert.Equal(_host.Items.Where(item => item.Kind == CorrectionKind.Typo), viewModel.Typos.Select(row => row.Item));
        Assert.Equal((15, 5), (viewModel.Layout.Count, viewModel.Typos.Count));
        Assert.Equal((false, false), (viewModel.IsLayoutEmpty, viewModel.IsTyposEmpty));
    }

    [Fact]
    public void ARow_ShowsTheTextsTheLanguagesAndTheUsersOwnTime()
    {
        _time.SetUtcNow(Start);
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("two", TimeSpan.FromHours(2), "two", "two"));
        _host.Publish(
            Item(Entry(0)),
            Item(Entry(1, isManual: true)),
            Item(Entry(2, isUndo: true)),
            Item(Entry(3, to: null)),
            Item(Entry(4, CorrectionKind.Typo)));

        JournalViewModel viewModel = Create();

        Assert.Equal(["EN → RU", "EN → RU · by hotkey", "EN → RU · undone", "EN → ?"], viewModel.Layout.Select(row => row.Details));
        Assert.Equal("RU", Assert.Single(viewModel.Typos).Details);
        Assert.Equal("ghbdtn → привет", viewModel.Layout[0].Change);
        Assert.Equal(Start.AddHours(2).ToString("T", CultureInfo.GetCultureInfo("en")), viewModel.Layout[0].Time);
    }

    [Theory]
    [InlineData(UiLanguage.English, "December 20, ")]
    [InlineData(UiLanguage.Russian, "20 декабря, ")]
    [InlineData(UiLanguage.Ukrainian, "20 грудня, ")]
    public void ARowOfAnotherDay_ShowsItsDateToo_FromTheUsersOwnMidnightOn(UiLanguage language, string date)
    {
        // 11:05:07 on 20 December where the user is; their midnight is 22:00 UTC.
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 20, 21, 59, 59, TimeSpan.Zero));
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("two", TimeSpan.FromHours(2), "two", "two"));
        _host.Save(_host.Settings with { UiLanguage = language });
        CorrectionJournalEntry entry = Entry(0);
        _host.Publish(Item(entry));
        JournalRow row = Assert.Single(Create().Layout);
        List<string?> changed = [];
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        string time = Start.AddHours(2).ToString("T", UiTexts.For(language, CultureInfo.InvariantCulture).Culture);
        Assert.Equal(time, row.Time);

        _time.Advance(TimeSpan.FromSeconds(1));
        Publish(Item(entry));

        Assert.Equal(date + time, row.Time);
        Assert.Contains(nameof(JournalRow.Time), changed);
    }

    [Fact]
    public void Undo_IsEnabled_OnlyWhileTheEngineSaysSo_AndAsksForThatEntry()
    {
        CorrectionJournalEntry entry = Entry(0);
        _host.Publish(Item(entry));
        JournalRow row = Assert.Single(Create().Layout);
        int changes = 0;
        row.UndoCommand.CanExecuteChanged += (_, _) => changes++;
        Assert.False(row.UndoCommand.CanExecute(null));

        Publish(Item(entry, canUndo: true));
        Assert.True(row.UndoCommand.CanExecute(null));
        row.UndoCommand.Execute(null);
        Publish(Item(entry));

        Assert.False(row.UndoCommand.CanExecute(null));
        Assert.Equal(2, changes);
        Assert.Equal(("undo", Item(entry)), Assert.Single(_host.Asked));
    }

    [Fact]
    public void NeverLikeThis_AsksForTheEntry_AndSaysOnceItIsForbidden()
    {
        CorrectionJournalEntry entry = Entry(0, CorrectionKind.Typo);
        _host.Publish(Item(entry));
        JournalRow row = Assert.Single(Create().Typos);
        Assert.Equal("Never like this", row.NeverLikeThisText);

        row.NeverLikeThisCommand.Execute(null);
        Publish(Item(entry, isForbidden: true));

        Assert.Equal(("never", Item(entry)), Assert.Single(_host.Asked));
        Assert.Equal("In exceptions", row.NeverLikeThisText);
        Assert.False(row.NeverLikeThisCommand.CanExecute(null));
    }

    [Fact]
    public void TheButtons_AreThereWhereTheyMeanSomething()
    {
        _host.Publish(Item(Entry(0)), Item(Entry(1, isManual: true)), Item(Entry(2, isUndo: true)));

        JournalViewModel viewModel = Create();

        Assert.Equal([(true, true), (true, false), (false, false)], viewModel.Layout.Select(row => (row.HasUndo, row.HasNeverLikeThis)));
    }

    [Fact]
    public void ANewEntry_ComesFirst_AndTheRowsThatStay_AreTheSame()
    {
        // A press on a row's button must never mean another row's entry.
        CorrectionJournalEntry[] entries = [.. Enumerable.Range(0, 21).Select(i => Entry(i))];
        _host.Publish([.. entries.Take(20).Reverse().Select(entry => Item(entry))]);
        JournalViewModel viewModel = Create();
        JournalRow[] before = [.. viewModel.Layout];

        Publish([.. entries.Skip(1).Reverse().Select(entry => Item(entry))]);

        Assert.Equal(20, viewModel.Layout.Count);
        Assert.Equal(Item(entries[20]), viewModel.Layout[0].Item);
        Assert.Equal(before.Take(19), viewModel.Layout.Skip(1));
    }

    [Fact]
    public void AnEmptyTab_SaysSo_UntilAnEntryComes()
    {
        JournalViewModel viewModel = Create();
        Assert.Equal((true, true), (viewModel.IsLayoutEmpty, viewModel.IsTyposEmpty));

        Publish(Item(Entry(0)));

        Assert.Equal((false, true), (viewModel.IsLayoutEmpty, viewModel.IsTyposEmpty));
    }

    [Fact]
    public void Clear_IsEnabled_WhileThereAreEntriesInEitherTab_AndAsksTheApp()
    {
        JournalViewModel viewModel = Create();
        int changes = 0;
        viewModel.ClearCommand.CanExecuteChanged += (_, _) => changes++;
        Assert.False(viewModel.ClearCommand.CanExecute(null));

        Publish(Item(Entry(0, CorrectionKind.Typo)));
        Assert.True(viewModel.ClearCommand.CanExecute(null));
        viewModel.ClearCommand.Execute(null);

        // The rows go once the engine has cleared its journal, not at the press.
        Assert.Equal(1, _host.Cleared);
        Assert.Single(viewModel.Typos);
        Publish();
        Assert.Empty(viewModel.Typos);
        Assert.Equal((true, true), (viewModel.IsLayoutEmpty, viewModel.IsTyposEmpty));
        Assert.False(viewModel.ClearCommand.CanExecute(null));
        Assert.True(changes >= 2);
    }

    [Fact]
    public void AnotherUiLanguage_ChangesEveryText()
    {
        _host.Publish(Item(Entry(0, isManual: true)));
        JournalViewModel viewModel = Create();
        List<string?> changed = [];
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _host.Save(_host.Settings with { UiLanguage = UiLanguage.Ukrainian });
        RunPosted();

        UiTexts texts = UiTexts.For(UiLanguage.Ukrainian, CultureInfo.InvariantCulture);
        Assert.Contains(string.Empty, changed);
        Assert.Equal(
            [texts[TextKey.MenuJournal], texts[TextKey.JournalTabLayout], texts[TextKey.JournalTabTypos], texts[TextKey.JournalEmpty], texts[TextKey.JournalUndoNote], texts[TextKey.JournalClear]],
            [viewModel.TitleText, viewModel.LayoutText, viewModel.TyposText, viewModel.EmptyText, viewModel.UndoNoteText, viewModel.ClearText]);
        JournalRow row = Assert.Single(viewModel.Layout);
        Assert.Equal(texts[TextKey.JournalUndo], row.UndoText);
        Assert.EndsWith(texts[TextKey.JournalManual], row.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void Disposed_ItFollowsTheAppNoMore()
    {
        JournalViewModel viewModel = Create();
        Assert.Equal([true], _host.Followed);
        _host.Publish(Item(Entry(0)));

        viewModel.Dispose();
        RunPosted();

        Assert.Equal([true, false], _host.Followed);
        Assert.False(_host.HasSubscribers);
        Assert.Empty(viewModel.Layout);
    }

    public void Dispose()
    {
        if (_host.HasSubscribers)
        {
            _viewModel?.Dispose();
        }
    }

    private JournalViewModel Create() => _viewModel = new JournalViewModel(_host, _posted.Enqueue, _time, CultureInfo.InvariantCulture);

    private void Publish(params JournalItem[] items)
    {
        _host.Publish(items);
        RunPosted();
    }

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
