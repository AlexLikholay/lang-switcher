using System.Globalization;
using Avalonia.Controls;
using Avalonia.Threading;
using LangSwitcher.App.Journal;
using LangSwitcher.App.Settings;
using LangSwitcher.App.Tests.Journal;
using LangSwitcher.App.Tests.Settings;
using LangSwitcher.App.Tray;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>Which of the process's Avalonia windows are the user's, whose layout the tray icon shows (tickets 093, 036).</summary>
public sealed class TrayUiTests(TrayUiFixture ui)
{
    [Fact]
    public async Task TheJournal_IsAWindowOfTheUsers() => Assert.Equal(1, await CountOfUserWindows(() => new JournalWindow(
        new JournalViewModel(new FakeJournalHost(), action => Dispatcher.UIThread.Post(action), TimeProvider.System, CultureInfo.InvariantCulture),
        new MemoryStream())));

    [Fact]
    public async Task TheSettings_AreAWindowOfTheUsers() => Assert.Equal(1, await CountOfUserWindows(() => new SettingsWindow(
        new SettingsViewModel(new FakeSettingsHost(), action => Dispatcher.UIThread.Post(action), CultureInfo.InvariantCulture),
        new MemoryStream())));

    /// <summary>The tray's menu is such a window: Avalonia makes it, not the app.</summary>
    [Fact]
    public async Task AWindowTheAppDoesNotDeclare_IsNotTheUsers() => Assert.Equal(0, await CountOfUserWindows(() => new Window()));

    /// <summary>The headless platform gives every window the same handle, so the handles are only counted.</summary>
    private Task<int> CountOfUserWindows(Func<Window> create) => ui.OnUiThread(() =>
    {
        Window window = create();
        window.Show();
        try
        {
            return TrayUi.UserWindows([window]).Length;
        }
        finally
        {
            window.Close();
        }
    });
}
