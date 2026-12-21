using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using LangSwitcher.App.Tests.Tray;
using LangSwitcher.App.Tray;

[assembly: AssemblyFixture(typeof(TrayUiFixture))]

namespace LangSwitcher.App.Tests.Tray;

/// <summary>
/// The tray's UI on Avalonia's headless platform (ticket 091), on a UI thread of its own: the real XAML, bindings and Skia
/// drawing, with no window, taskbar or desktop. Avalonia starts once in a process, so the tests share it and its app.
/// </summary>
public sealed class TrayUiFixture : IDisposable
{
    private static readonly FakeTrayHost _host = new();
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(TrayUiFixture), AvaloniaTestIsolationLevel.PerAssembly);

    internal static FakeTrayHost Host => _host;

    internal static int Exits { get; private set; }

    /// <summary>Found by name by the headless session.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure(() => new TrayApplication(() => new TrayViewModel(
            _host, action => Dispatcher.UIThread.Post(action), TimeProvider.System, CultureInfo.InvariantCulture, () => { }, () => _host.Asked.Add("open journal"), () => _host.Asked.Add("open settings"), () => Exits++)))
        .UseSkia()
        .UseHarfBuzz()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    /// <summary>
    /// Runs work on the UI thread. The session completes the work on that thread, where the test would go on: it leaves it
    /// first, or the last test would wait for the session to end on the session's own thread.
    /// </summary>
    internal async Task<T> OnUiThread<T>(Func<T> work)
    {
        try
        {
            return await _session.Dispatch(work, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await Task.Yield();
        }
    }

    public void Dispose() => _session.Dispose();
}
