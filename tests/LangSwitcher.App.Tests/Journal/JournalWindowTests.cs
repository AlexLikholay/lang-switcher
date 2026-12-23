using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LangSwitcher.App.Journal;
using LangSwitcher.App.Tests.Tray;
using LangSwitcher.Core;
using static LangSwitcher.App.Tests.Journal.FakeJournalHost;

namespace LangSwitcher.App.Tests.Journal;

/// <summary>The correction journal's XAML (ticket 092) on Avalonia's headless platform: its rows and buttons, and its release.</summary>
public sealed class JournalWindowTests(TrayUiFixture ui)
{
    [Fact]
    public async Task TheWindow_ShowsTheRows_AndItsButtonsAsk()
    {
        var host = new FakeJournalHost();
        CorrectionJournalEntry newest = Entry(1);
        host.Publish(Item(newest, canUndo: true), Item(Entry(0)));

        (string?[] texts, (string?, bool)[] buttons, bool activated) = await ui.OnUiThread(() =>
        {
            JournalWindow window = Open(host);
            try
            {
                Button[] shown = [.. window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.Name is "Undo" or "NeverLikeThis")];
                (string?, bool)[] state = [.. shown.Select(button => (button.Content as string, button.IsEffectivelyEnabled))];
                Click(window, shown[0]);
                Click(window, shown[1]);
                Click(window, shown[2]);
                return (window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray(), state, window.ShowActivated);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(2, texts.Count(text => text == "ghbdtn → привет"));
        Assert.Contains("Layout", texts);
        Assert.Contains("Typos", texts);
        Assert.Equal([("Undo", true), ("Never like this", true), ("Undo", false), ("Never like this", true)], buttons);
        Assert.Equal([("undo", Item(newest)), ("never", Item(newest))], host.Asked);
        Assert.False(activated);
    }

    [Fact]
    public async Task AClickOnClear_AsksTheApp_AndIsDisabledOnceTheJournalIsEmpty()
    {
        var host = new FakeJournalHost();
        host.Publish(Item(Entry(0)));

        (bool before, bool after) = await ui.OnUiThread(() =>
        {
            JournalWindow window = Open(host);
            try
            {
                Button clear = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Clear");
                bool before = clear.IsEffectivelyEnabled;
                Click(window, clear);
                host.Publish();
                Dispatcher.UIThread.RunJobs();
                return (before, clear.IsEffectivelyEnabled);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(1, host.Cleared);
        Assert.True(before);
        Assert.False(after);
    }

    [Theory]
    [InlineData(CorrectionKind.Layout, 0, "LayoutRows")]
    [InlineData(CorrectionKind.Typo, 1, "TypoRows")]
    public async Task With500Rows_OnlyThoseInViewAreMade_AndTheOldestIsReached(CorrectionKind kind, int tab, string rows)
    {
        // What makes the window open and scroll without a delay (ticket 107), told without a clock.
        var host = new FakeJournalHost();
        host.Publish([.. Enumerable.Range(0, 500).Reverse().Select(i => Item(Entry(i, kind)))]);

        (int opened, int scrolled, object? last) = await ui.OnUiThread(() =>
        {
            JournalWindow window = Open(host);
            try
            {
                window.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = tab;
                Dispatcher.UIThread.RunJobs();
                ItemsControl list = window.GetVisualDescendants().OfType<ItemsControl>().Single(list => list.Name == rows);
                int opened = list.GetRealizedContainers().Count();
                ScrollViewer viewer = list.GetVisualAncestors().OfType<ScrollViewer>().First();
                for (int i = 0; i < 20; i++)
                {
                    // The height of the rows not made yet is an estimate, corrected on the way.
                    viewer.ScrollToEnd();
                    Dispatcher.UIThread.RunJobs();
                }

                Control[] made = [.. list.GetRealizedContainers()];
                return (opened, made.Length, made.OrderBy(list.IndexFromContainer).Last().DataContext);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.InRange(opened, 1, 40);
        Assert.InRange(scrolled, 1, 40);
        Assert.Equal(host.Items[^1], Assert.IsType<JournalRow>(last).Item);
    }

    [Fact]
    public async Task OpenedAgain_TheWindowIsTheSame()
    {
        var host = new FakeJournalHost();

        (int created, WindowState state) = await ui.OnUiThread(() =>
        {
            int created = 0;
            List<Window> open = [];
            JournalWindow Create()
            {
                created++;
                JournalWindow window = New(host);
                open.Add(window);
                return window;
            }

            JournalWindow.ShowOnly(open, Create);
            open[0].WindowState = WindowState.Minimized;
            JournalWindow.ShowOnly(open, Create);
            WindowState state = open[0].WindowState;
            open[0].Close();
            return (created, state);
        });

        Assert.Equal(1, created);
        Assert.Equal(WindowState.Normal, state);
    }

    [Fact]
    public async Task Closed_TheWindowAndItsRowsAreReleased()
    {
        var host = new FakeJournalHost();
        host.Publish(Item(Entry(0)), Item(Entry(1, CorrectionKind.Typo)));

        WeakReference[] released = await ui.OnUiThread(() => OpenAndClose(host));

        Assert.False(host.HasSubscribers);
        Assert.Equal([true, false], host.Followed);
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

    /// <summary>The window, its view model and a row; in a method of its own, whose locals are gone when it returns.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] OpenAndClose(FakeJournalHost host)
    {
        JournalWindow window = Open(host);
        var viewModel = (JournalViewModel)window.DataContext!;
        WeakReference[] references = [new(window), new(viewModel), new(viewModel.Layout[0])];
        window.Close();
        Dispatcher.UIThread.RunJobs();
        return references;
    }

    private static void Click(JournalWindow window, Button button)
    {
        Point middle = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static JournalWindow Open(FakeJournalHost host)
    {
        JournalWindow window = New(host);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static JournalWindow New(FakeJournalHost host) =>
        new(new JournalViewModel(host, action => Dispatcher.UIThread.Post(action), TimeProvider.System, CultureInfo.InvariantCulture), new MemoryStream());
}
