using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LangSwitcher.App.Journal;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// A UI thread of the test process (ticket 092), as the app's: Avalonia on Windows, with the theme and no tray. Avalonia
/// starts once in a process, so the thread serves every test and ends with the process.
/// </summary>
internal static class JournalUi
{
    private static readonly Lazy<Dispatcher> _dispatcher = new(Start);
    private static int _presses;

    /// <summary>
    /// What a failure needs, content-free: the presses the windows got, the foreground window's class and process, and the
    /// journal's place.
    /// </summary>
    internal static unsafe string Describe(JournalWindow window)
    {
        nint foreground = TestInterop.GetForegroundWindow();
        char* name = stackalloc char[256];
        int length = TestInterop.GetClassName(foreground, name, 256);
        uint process = 0;
        _ = TestInterop.GetWindowThreadProcessId(foreground, (nint)(&process));
        string processName;
        try
        {
            using var owner = System.Diagnostics.Process.GetProcessById((int)process);
            processName = owner.ProcessName;
        }
        catch (ArgumentException)
        {
            processName = "?";
        }

        (int x, int y) = AppWindows.MiddleOf(HandleOf(window));
        return $"Journal: presses {Volatile.Read(ref _presses)}, window 0x{HandleOf(window):X} around ({x}, {y}); foreground 0x{foreground:X} "
            + $"{new string(name, 0, Math.Max(length, 0))} of {processName}.";
    }

    /// <summary>Opens the journal's window of the session's app.</summary>
    internal static JournalWindow Open(AppSession session) => _dispatcher.Value.Invoke(() =>
    {
        var host = new AppJournalHost(session.App);
        var window = new JournalWindow(
            new JournalViewModel(host, action => Dispatcher.UIThread.Post(action), TimeProvider.System, CultureInfo.InvariantCulture), host);
        window.AddHandler(InputElement.PointerPressedEvent, (_, _) => Interlocked.Increment(ref _presses), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.Show();
        return window;
    });

    /// <summary>Runs work on the UI thread and returns once it is done.</summary>
    internal static T OnUiThread<T>(Func<T> work) => _dispatcher.Value.Invoke(work);

    /// <summary>Runs work on the UI thread, later.</summary>
    internal static void Post(Action work) => _dispatcher.Value.Post(work);

    /// <summary>The window's handle.</summary>
    internal static nint HandleOf(JournalWindow window) => _dispatcher.Value.Invoke(() => window.TryGetPlatformHandle()!.Handle);

    /// <summary>Whether a button can be pressed: a row's of the newest row, or the window's own.</summary>
    internal static bool IsEnabled(JournalWindow window, string button) => _dispatcher.Value.Invoke(() => Find(window, button) is { IsEffectivelyEnabled: true });

    /// <summary>
    /// Clicks a button, a row's of the newest row, with the mouse, the user's window in the foreground, until the journal's window has the
    /// press. On the CI runner a window of Windows Terminal came to the foreground now and then, and took a click meant for the
    /// journal (seen in 2 of 50 runs).
    /// </summary>
    internal static void Click(TestWindow user, JournalWindow window, string button)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int presses = Volatile.Read(ref _presses);
            user.EnsureForeground();
            PixelPoint middle = _dispatcher.Value.Invoke(() =>
            {
                Button found = Find(window, button) ?? throw new InvalidOperationException($"The window shows no button {button}.");
                return found.PointToScreen(new Point(found.Bounds.Width / 2, found.Bounds.Height / 2));
            });
            TestInput.ClickAt(HandleOf(window), middle.X, middle.Y);
            if (SpinWait.SpinUntil(() => Volatile.Read(ref _presses) > presses, TimeSpan.FromSeconds(2)))
            {
                return;
            }
        }

        throw new InvalidOperationException($"The click did not reach the journal. {Describe(window)}");
    }

    /// <summary>Closes the window.</summary>
    internal static void Close(JournalWindow window) => _dispatcher.Value.Invoke(window.Close);

    private static Button? Find(JournalWindow window, string button) =>
        window.GetVisualDescendants().OfType<Button>().FirstOrDefault(found => found.Name == button && found.IsEffectivelyVisible);

    private static Dispatcher Start()
    {
        using var started = new ManualResetEventSlim();
        Dispatcher? dispatcher = null;
        var thread = new Thread(() =>
        {
            _ = AppBuilder.Configure<Application>()
                .UseWin32()
                .UseSkia()
                .UseHarfBuzz()
                .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
                .SetupWithoutStarting();
            Application.Current!.Styles.Add(new FluentTheme());
            dispatcher = Dispatcher.UIThread;
            started.Set();
            dispatcher.MainLoop(CancellationToken.None);
        })
        {
            IsBackground = true,
            Name = "UI (test)",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        started.Wait();
        return dispatcher!;
    }
}
