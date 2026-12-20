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

    /// <summary>The window's handle.</summary>
    internal static nint HandleOf(JournalWindow window) => _dispatcher.Value.Invoke(() => window.TryGetPlatformHandle()!.Handle);

    /// <summary>Whether a button of the newest row can be pressed.</summary>
    internal static bool IsEnabled(JournalWindow window, string button) => _dispatcher.Value.Invoke(() => Find(window, button) is { IsEffectivelyEnabled: true });

    /// <summary>Clicks a button of the newest row with the mouse.</summary>
    internal static void Click(JournalWindow window, string button)
    {
        PixelPoint middle = _dispatcher.Value.Invoke(() =>
        {
            Button found = Find(window, button) ?? throw new InvalidOperationException($"The window shows no button {button}.");
            return found.PointToScreen(new Point(found.Bounds.Width / 2, found.Bounds.Height / 2));
        });
        TestInput.ClickAt(HandleOf(window), middle.X, middle.Y);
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
