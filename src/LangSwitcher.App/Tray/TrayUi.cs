using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using LangSwitcher.App.Additions;
using LangSwitcher.App.Hints;
using LangSwitcher.App.Journal;
using LangSwitcher.App.Localization;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tray;

/// <summary>
/// The UI thread's loop (ARCHITECTURE §4.1, ticket 091): the process's main thread shows the tray of a running app until the
/// user exits from its menu, a stop is asked for, the engine's run ends, or Windows signs out or shuts down.
/// </summary>
internal static class TrayUi
{
    /// <summary>Shows the tray and returns once the app is to stop, and is stopped: <paramref name="app"/> is disposed.</summary>
    /// <param name="app">The running app.</param>
    /// <param name="stop">Completes when the app is asked to stop.</param>
    /// <param name="shown">Called on the UI thread once the tray is shown.</param>
    internal static void Run(AppHost app, Task stop, Action shown)
    {
        using var lifetime = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var host = new AppTrayHost(app, () => UserWindows(lifetime.Windows));
        TrayViewModel? viewModel = null;
        _ = AppBuilder
            .Configure(() => new TrayApplication(() => viewModel = new TrayViewModel(
                host,
                action => Dispatcher.UIThread.Post(action),
                TimeProvider.System,
                CultureInfo.CurrentUICulture,
                CorrectionSound.Play,
                () => JournalWindow.ShowOnly(lifetime.Windows, () => Journal(app)),
                () => SettingsWindow.ShowOnly(lifetime.Windows, () => Settings(app)),
                () => lifetime.Shutdown())))
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .With(new Win32PlatformOptions
            {
                // A menu and a few forms need no GPU, whose driver would take more memory than the app (ticket 091).
                RenderingMode = [Win32RenderingMode.Software],
            })
            .SetupWithLifetime(lifetime);

        // A typo hint in a window of its own, where the user turned it on (ADR-0077).
        using var hintPopup = new HintPopup(
            host,
            action => Dispatcher.UIThread.Post(action),
            TimeProvider.System,
            CultureInfo.CurrentUICulture,
            () => lifetime.Windows.OfType<AdditionWindow>().Any());
        hintPopup.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(HintPopup.IsShown))
            {
                HintWindow.Follow(lifetime.Windows, hintPopup);
            }
        };

        // Whatever asked for it, the hotkey or the menu, the user sees what became of the word (ADR-0073).
        app.Engine.WordAdditionChanged += (_, addition) => Dispatcher.UIThread.Post(() =>
        {
            hintPopup.GiveWay();
            AdditionWindow.ShowLatest(lifetime.Windows, () => Addition(app, addition));
        });

        // Stopped here, not once the loop has ended: at a sign-out Windows may end the process as soon as this returns.
        lifetime.Exit += (_, _) =>
        {
            viewModel?.Dispose();
            app.Dispose();
        };
        _ = Task.WhenAny(stop, app.EngineRun).ContinueWith(
            _ => Dispatcher.UIThread.Post(() => lifetime.Shutdown()), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        Dispatcher.UIThread.Post(shown);
        _ = lifetime.Start();
    }

    private static SettingsWindow Settings(AppHost app)
    {
        var host = new AppSettingsHost(app);
        return new SettingsWindow(new SettingsViewModel(host, action => Dispatcher.UIThread.Post(action), CultureInfo.CurrentUICulture), host);
    }

    /// <summary>
    /// The handles of the user's windows among the process's (tickets 093, 036): every window the app declares, whichever it is.
    /// The tray's menu is a <see cref="Window"/> too, but Avalonia's own.
    /// </summary>
    internal static nint[] UserWindows(IReadOnlyList<Window> windows) =>
        [.. windows.Where(window => window.GetType().Assembly == typeof(TrayUi).Assembly).Select(window => window.TryGetPlatformHandle()?.Handle ?? 0)];

    private static AdditionWindow Addition(AppHost app, WordAddition addition) => new(new AdditionViewModel(
        addition,
        UiTexts.For(app.Settings.Current.UiLanguage, CultureInfo.CurrentUICulture),
        language => app.Engine.AddWordToDictionary(addition, language),
        action => Dispatcher.UIThread.Post(action),
        TimeProvider.System));

    private static JournalWindow Journal(AppHost app)
    {
        var host = new AppJournalHost(app);
        return new JournalWindow(new JournalViewModel(host, action => Dispatcher.UIThread.Post(action), TimeProvider.System, CultureInfo.CurrentUICulture), host);
    }
}
