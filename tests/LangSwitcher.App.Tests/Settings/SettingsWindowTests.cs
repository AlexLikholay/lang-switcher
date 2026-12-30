using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LangSwitcher.App.Settings;
using LangSwitcher.App.Tests.Tray;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>The settings window's XAML (ticket 093) on Avalonia's headless platform: its navigation, its controls and its release.</summary>
public sealed class SettingsWindowTests(TrayUiFixture ui)
{
    [Fact]
    public async Task TheNavigation_ShowsEachPage_AndItsControlsSave()
    {
        var host = new FakeSettingsHost();

        (string?[] titles, bool activated, bool afterDeletion, bool hintPopup, bool sound) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                ListBox navigation = window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation");
                string?[] titles = [.. navigation.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text)];
                navigation.SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                Check(window, "AfterDeletion");
                Check(window, "HintPopup");
                navigation.SelectedIndex = 3;
                Dispatcher.UIThread.RunJobs();
                Check(window, "Sound");
                return (titles, window.ShowActivated, host.Settings.ExceptionRules.AfterDeletion, host.Settings.HintPopup, host.Settings.Feedback.Sound);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(["General", "Languages", "Correction", "Feedback", "Hotkeys", "Applications", "Dictionary", "Exceptions", "Your data", "About"], titles);
        Assert.True(activated);
        Assert.True(afterDeletion);
        Assert.True(hintPopup);
        Assert.True(sound);
    }

    [Fact]
    public async Task TheCorrectionPage_SavesUndosControls_AndOffersOnlyTheRange()
    {
        var host = new FakeSettingsHost();

        (bool before, bool after, int[] undo, int[] deletion) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation").SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                ComboBox undoWindow = Combo(window, "UndoWindow");
                ComboBox deletionWindow = Combo(window, "DeletionWindow");
                bool before = deletionWindow.IsEffectivelyEnabled;
                Check(window, "CorrectsUndone");
                Check(window, "DeletesUndone");
                undoWindow.SelectedItem = 5;
                deletionWindow.SelectedItem = 8;
                Dispatcher.UIThread.RunJobs();
                return (before, deletionWindow.IsEffectivelyEnabled, undoWindow.Items.Cast<int>().ToArray(), deletionWindow.Items.Cast<int>().ToArray());
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(new UndoSettings { WindowSeconds = 5, CorrectsUndone = true, DeletesUndone = true, DeletionWindowSeconds = 8 }, host.Settings.Undo);
        Assert.False(before);
        Assert.True(after);
        Assert.Equal(Enumerable.Range(1, 10), undo);
        Assert.Equal(Enumerable.Range(1, 10), deletion);
    }

    [Fact]
    public async Task TheHotkeysPage_AssignsTheChordPressed_AndGivesTheKeyboardBackOnceTheWindowIsLeft()
    {
        var host = new FakeSettingsHost();

        (string? listening, string? assigned, bool leftOpen) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation").SelectedIndex = 4;
                Dispatcher.UIThread.RunJobs();
                Combo(window, "DoubleTapInterval").SelectedItem = 450;
                Button assign = window.GetVisualDescendants().OfType<Button>().First(button => button.Name == "Assign");
                TextBlock chord = window.GetVisualDescendants().OfType<TextBlock>().First(block => block.Name == "Chord");
                assign.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                string? listening = chord.Text;
                host.Captures[0].Press(0x25, ModifierState.Ctrl);
                Dispatcher.UIThread.RunJobs();
                string? assigned = chord.Text;

                // Deactivated, as when another window comes to the front: what the user types there is not the editor's. The
                // headless platform deactivates a window only as it is hidden.
                assign.Command!.Execute(null);
                window.Hide();
                Dispatcher.UIThread.RunJobs();
                bool leftOpen = host.Captures[1].IsOpen;
                return (listening, assigned, leftOpen);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(("Press the keys…", "Ctrl+K"), (listening, assigned));
        Assert.Equal(new HotkeySettings { ConvertSelection = "Ctrl+K", DoubleTapInterval = TimeSpan.FromMilliseconds(450) }, host.Settings.Hotkeys);
        Assert.False(leftOpen);
    }

    [Fact]
    public async Task TheApplicationsPage_AddsAnApplication_AndExcludesIt_AndAsksBeforeAnUnknownPasswordStatusIsAllowed()
    {
        var host = new FakeSettingsHost { Running = ["game.exe"] };

        (string? excluded, string? asked, string?[] afterCancel, bool riskShown) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation").SelectedIndex = 5;
                Dispatcher.UIThread.RunJobs();
                Combo(window, "Running").SelectedItem = "game.exe";
                Dispatcher.UIThread.RunJobs();
                Press(window, "Add");
                ComboBox[] fields = [.. window.GetVisualDescendants().OfType<ComboBox>().Where(box => box.Name == "Field")];
                fields[0].SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                string? excluded = host.Settings.ProfileOverrides;
                fields[2].SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                string? asked = host.Settings.ProfileOverrides;
                bool riskShown = window.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "Risk").IsEffectivelyVisible;
                Press(window, "CancelRisk");
                return (excluded, asked, fields.Select(box => (box.SelectedItem as ProfileChoice)?.Value).ToArray(), riskShown);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal("""{"format":1,"profiles":[{"processes":["game.exe"],"mode":"disabled"}]}""", excluded);
        Assert.Equal(excluded, asked);
        Assert.True(riskShown);
        Assert.Equal(["disabled", "preferred", "block", null], afterCancel);
    }

    [Fact]
    public async Task TheApplicationsPage_LeftForAnother_AndClosed_ChangesNoOverride()
    {
        // A combo box taken off the window clears its selection.
        var host = new FakeSettingsHost();
        host.Set(host.Settings with { ProfileOverrides = """{"format":1,"profiles":[{"processes":["game.exe"],"mode":"strict","typo":"off"}]}""" });

        _ = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            ListBox navigation = window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation");
            foreach (int page in (int[])[5, 0, 5])
            {
                navigation.SelectedIndex = page;
                Dispatcher.UIThread.RunJobs();
            }

            window.Close();
            Dispatcher.UIThread.RunJobs();
            return 0;
        });

        Assert.Empty(host.Saved);
    }

    [Fact]
    public async Task TheDictionaryPage_AddsAWord_AndPausesTheCorrectionWhileItIsWritten()
    {
        using var host = new FakeSettingsHost();

        (string?[] shown, bool[] writing) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                Show(window, 6);
                TextBox box = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "WordText");
                _ = box.Focus();
                Dispatcher.UIThread.RunJobs();
                bool[] writing = [.. host.Writing];
                box.Text = "kubectl";
                Press(window, "WordAdd");
                return (RecordTexts(window), writing);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(["kubectl"], shown);
        Assert.Equal([true], writing);
        Assert.Equal([true, false], host.Writing);
        Assert.True(host.UserStore.ContainsWord("en", "kubectl"));
    }

    [Fact]
    public async Task ALongDictionary_MakesOnlyTheRowsInView()
    {
        using var host = new FakeSettingsHost();
        for (int i = 0; i < 2000; i++)
        {
            host.UserStore.AddWord("en", $"word{i}", UserLexiconSource.Manual);
        }

        string?[] shown = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                Show(window, 6);
                return RecordTexts(window);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal("word1999", shown[0]);
        Assert.InRange(shown.Length, 5, 100);
    }

    [Fact]
    public async Task TheExceptionsPage_AddsAnException_AndRemovesIt()
    {
        using var host = new FakeSettingsHost();

        (string?[] added, string?[] removed) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                Show(window, 7);
                window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "ExceptionText").Text = "ghbdtn";
                Press(window, "ExceptionAdd");
                string?[] added = RecordTexts(window);
                Press(window, "RemoveRecord");
                return (added, RecordTexts(window));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(["ghbdtn → привет"], added);
        Assert.Empty(removed);
        Assert.Empty(host.UserStore.Exceptions());
    }

    [Fact]
    public async Task TheDataAndAboutPages_AreShown_AndDeletingAsksFirst()
    {
        using var host = new FakeSettingsHost { Packs = [new PackLicences("ru", "Source, 1 (BSD)\nHolder")] };

        (bool before, bool asked, string? attribution, string? components) = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                Show(window, 8);
                bool before = Question(window);
                Press(window, "DeleteAll");
                bool asked = Question(window);
                Show(window, 9);
                return (before, asked, Selectable(window, "Attribution"), Selectable(window, "Components"));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal((false, true, "Source, 1 (BSD)\nHolder"), (before, asked, attribution));
        Assert.Contains("SQLite", components, StringComparison.Ordinal);
        Assert.Equal(0, host.Deletions);

        static bool Question(SettingsWindow window) => window.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "DeleteQuestion").IsEffectivelyVisible;
        static string? Selectable(SettingsWindow window, string name) => window.GetVisualDescendants().OfType<SelectableTextBlock>().Single(block => block.Name == name).Text;
    }

    [Fact]
    public async Task TheGeneralPage_SavesTheJournalsSize()
    {
        var host = new FakeSettingsHost();

        object?[] offered = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                ComboBox size = Combo(window, "JournalSize");
                size.SelectedItem = 100;
                Dispatcher.UIThread.RunJobs();
                return size.Items.ToArray();
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal([20, 100, 500], offered.Cast<int>());
        Assert.Equal(100, host.Settings.JournalSize);
    }

    [Fact]
    public async Task TheLanguagesPage_LetsOnlyAvailableLanguagesBeTurnedOn()
    {
        var host = new FakeSettingsHost { PackLanguages = ["en", "ru"] };
        host.Set(host.Settings with { EnabledLanguages = ["en"] });

        (string?, bool)[] boxes = await ui.OnUiThread(() =>
        {
            SettingsWindow window = Open(host);
            try
            {
                window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation").SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                return window.GetVisualDescendants().OfType<CheckBox>().Where(box => box.Name == "Language")
                    .Select(box => ((box.DataContext as LanguageRow)?.Code, box.IsEffectivelyEnabled)).ToArray();
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal([("en", true), ("ru", true), ("uk", false)], boxes);
    }

    [Fact]
    public async Task OpenedAgain_TheWindowIsTheSame()
    {
        var host = new FakeSettingsHost();

        (int created, WindowState state) = await ui.OnUiThread(() =>
        {
            int created = 0;
            List<Window> open = [];
            SettingsWindow Create()
            {
                created++;
                SettingsWindow window = New(host);
                open.Add(window);
                return window;
            }

            SettingsWindow.ShowOnly(open, Create);
            open[0].WindowState = WindowState.Minimized;
            SettingsWindow.ShowOnly(open, Create);
            WindowState state = open[0].WindowState;
            open[0].Close();
            return (created, state);
        });

        Assert.Equal(1, created);
        Assert.Equal(WindowState.Normal, state);
    }

    [Fact]
    public async Task Closed_TheWindowAndItsViewModelAreReleased()
    {
        var host = new FakeSettingsHost();
        var owned = new Owned();

        WeakReference[] released = await ui.OnUiThread(() => OpenAndClose(host, owned));

        Assert.False(host.HasSubscribers);
        Assert.True(owned.IsDisposed);
        for (int attempt = 0; attempt < 20 && released.Any(reference => reference.IsAlive); attempt++)
        {
            // What Avalonia has queued for the window, its last frame among it, is done on its UI thread.
            _ = await ui.OnUiThread(() =>
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                return 0;
            });
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        Assert.Equal([false, false, false], released.Select(reference => reference.IsAlive));
    }

    /// <summary>The window, its view model and a page; in a method of its own, whose locals are gone when it returns.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] OpenAndClose(FakeSettingsHost host, Owned owned)
    {
        var window = new SettingsWindow(new SettingsViewModel(host, action => Dispatcher.UIThread.Post(action), CultureInfo.InvariantCulture), owned);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var viewModel = (SettingsViewModel)window.DataContext!;
        WeakReference[] references = [new(window), new(viewModel), new(viewModel.Pages[1])];
        window.Close();
        Dispatcher.UIThread.RunJobs();
        return references;
    }

    private static void Show(SettingsWindow window, int page)
    {
        window.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "Navigation").SelectedIndex = page;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The texts of the rows made, from the top.</summary>
    private static string?[] RecordTexts(SettingsWindow window) =>
        [.. window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.Name == "RecordText" && block.IsEffectivelyVisible)
            .OrderBy(block => block.TranslatePoint(default, window)?.Y).Select(block => block.Text)];

    private static void Check(SettingsWindow window, string name)
    {
        CheckBox box = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == name);
        box.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(SettingsWindow window, string name)
    {
        window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name).Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private static ComboBox Combo(SettingsWindow window, string name) =>
        window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == name);

    private static SettingsWindow Open(FakeSettingsHost host)
    {
        SettingsWindow window = New(host);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static SettingsWindow New(FakeSettingsHost host) =>
        new(new SettingsViewModel(host, action => Dispatcher.UIThread.Post(action), CultureInfo.InvariantCulture), new Owned());

    private sealed class Owned : IDisposable
    {
        internal bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
