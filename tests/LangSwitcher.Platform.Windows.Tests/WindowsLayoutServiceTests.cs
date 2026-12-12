using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using LangSwitcher.Platform.Abstractions;
using Microsoft.Win32;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// <see cref="ILayoutService"/> on Windows: the installed layouts (ticket 010), the current layout and switching (ticket
/// 013), list changes, the changes of the current layout and console windows (ticket 073). The switching tests post
/// requests to a test window in the foreground: they need an unlocked session (ADR-0020).
/// </summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class WindowsLayoutServiceTests(ITestOutputHelper output)
{
    private static readonly ScanCode _q = new(0x10, IsExtended: false);
    private static readonly TimeSpan _budget = TimeSpan.FromMilliseconds(50);

    /// <summary>How soon after its timeout a switch that is not confirmed returns: the last poll and the thread's wake-up.</summary>
    private static readonly TimeSpan _lateAfterTheTimeout = TimeSpan.FromMilliseconds(25);

    /// <summary>How long a list change may take to be seen: the list is read every 250 ms.</summary>
    private static readonly TimeSpan _listTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long a change of the current layout may take to be reported: at the next key-down or tick (250 ms).</summary>
    private static readonly TimeSpan _changeTimeout = TimeSpan.FromSeconds(5);

    private static readonly ScanCode _leftAlt = new(0x38, IsExtended: false);
    private static readonly ScanCode _leftShift = new(0x2A, IsExtended: false);

    /// <summary>The languages of the keyboards a test loads when they are not installed.</summary>
    private static readonly Dictionary<string, string> _languages = new()
    {
        ["00000415"] = "pl",
        ["0000040C"] = "fr",
        ["00000407"] = "de",
        ["00000410"] = "it",
    };

    /// <summary>US and Russian, each under its own language.</summary>
    private static readonly LayoutId _us = new("00000409");
    private static readonly LayoutId _russian = new("00000419");

    [Fact]
    public void Installed_HasOneEntryPerInstalledLayout()
    {
        IReadOnlyList<LayoutInfo> installed = InstalledNow();

        Assert.Equal(Hkl.Installed().Count, installed.Count);
        Assert.Equal(installed.Count, installed.Select(layout => layout.Id).Distinct().Count());
        Assert.All(installed, layout => Assert.Matches("^([a-z]{2,3}|und)$", layout.Language));
    }

    [Fact]
    public void Installed_ReportsTheBaseLayoutsWithTheirLanguagesAndMaps()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TemporaryKeyboardLayout russian = TemporaryKeyboardLayout.Load("00000419");
        using TemporaryKeyboardLayout ukrainian = TemporaryKeyboardLayout.Load("00000422");

        IReadOnlyList<LayoutInfo> installed = InstalledNow();

        Assert.Equal(installed.Count, installed.Select(layout => layout.Id).Distinct().Count());
        Assert.Equal(("en", "q"), LanguageAndQ(installed, "00000409"));
        Assert.Equal(("ru", "й"), LanguageAndQ(installed, "00000419"));
        Assert.Equal(("uk", "й"), LanguageAndQ(installed, "00000422"));
    }

    [Fact]
    public void Installed_CannotBeChanged()
    {
        var installed = (IList<LayoutInfo>)InstalledNow();

        Assert.Throws<NotSupportedException>(() => installed[0] = installed[0]);
    }

    [Fact]
    public async Task SwitchToAsync_ToALayoutThatIsNotInstalled_ReturnsFalseAtOnce()
    {
        using var service = new WindowsLayoutService();

        long start = Stopwatch.GetTimestamp();
        bool unknown = await service.SwitchToAsync(new LayoutId("hkl:0000FFFF"), _budget);
        bool none = await service.SwitchToAsync(default, _budget);
        TimeSpan took = Stopwatch.GetElapsedTime(start);

        Assert.Equal((false, false), (unknown, none));
        Assert.True(took < _budget, $"Returned after {took.TotalMilliseconds:F1} ms.");
    }

    [Fact]
    public void SwitchToAsync_WithANegativeTimeout_Throws()
    {
        using var service = new WindowsLayoutService();

        // Thrown by the call itself, not by the task it would return.
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = service.SwitchToAsync(service.Installed[0].Id, TimeSpan.FromMilliseconds(-1)); });
    }

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task SwitchToAsync_SwitchesTheForegroundWindowToRussian_ConfirmedWithin50Ms() => WithUsAndRussianAsync(async test =>
    {
        long start = Stopwatch.GetTimestamp();
        bool confirmed = await test.Service.SwitchToAsync(_russian, _budget);
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        output.WriteLine(
            $"Confirmed: {confirmed}, after {took.TotalMilliseconds:F2} ms; a different input method for each app window: "
            + $"{WindowsLayoutService.InputMethodPerAppWindow}.");

        Assert.True(confirmed);
        Assert.True(took < _budget, $"Confirmed after {took.TotalMilliseconds:F1} ms.");
        Assert.Equal(test.Russian, test.Window.ActiveLayout);
        Assert.Equal(_russian, test.Service.Current);
        Assert.Equal(1, test.Window.LayoutRequests);
    });

    /// <summary>
    /// A window that refuses the request keeps its layout, and the switch returns <see langword="false"/> when the timeout
    /// ends, never before. How soon after the timeout it returns is asserted on a machine of its own and reported on the
    /// CI runner (decision of 2026-11-30, RISKS R22): there the test shares two vCPUs with the other test projects, and the
    /// poll's thread, woken on time by its timer, waits about one scheduler quantum (~31 ms) for each busy thread of equal
    /// priority.
    /// </summary>
    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task SwitchToAsync_OfAWindowThatRefusesTheRequest_ReturnsFalseWhenTheTimeoutEnds() => WithUsAndRussianAsync(async test =>
    {
        test.Window.RejectsLayoutRequests = true;

        long start = Stopwatch.GetTimestamp();
        bool confirmed = await test.Service.SwitchToAsync(_russian, _budget);
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        output.WriteLine($"Returned {confirmed} after {took.TotalMilliseconds:F2} ms.");

        Assert.False(confirmed);
        Assert.True(took >= _budget, $"Returned after {took.TotalMilliseconds:F1} ms, before the timeout ended.");
        Assert.Equal(1, test.Window.LayoutRequests);
        Assert.Equal(test.Us, test.Window.ActiveLayout);
        TimeSpan latest = _budget + _lateAfterTheTimeout;
        if (OnTheCiRunner)
        {
            output.WriteLine(
                $"At most {latest.TotalMilliseconds} ms: {(took <= latest ? "met" : "missed")}; reported, not asserted, on the CI runner (RISKS R22).");
        }
        else
        {
            Assert.InRange(took.TotalMilliseconds, _budget.TotalMilliseconds, latest.TotalMilliseconds);
        }
    });

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task SwitchToAsync_ToTheActiveLayout_ReturnsTrueWithoutARequest() => WithUsAndRussianAsync(async test =>
    {
        bool confirmed = await test.Service.SwitchToAsync(_us, _budget);

        Assert.True(confirmed);
        Assert.Equal(0, test.Window.LayoutRequests);
    });

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task Current_IsTheLayoutOfTheForegroundWindowsThread() => WithUsAndRussianAsync(test =>
    {
        LayoutId onUs = test.Service.Current;
        _ = test.Window.ActivateLayout(test.Russian.Handle);
        LayoutId onRussian = test.Service.Current;

        Assert.Equal((_us, _russian), (onUs, onRussian));
        return Task.CompletedTask;
    });

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task Current_IsTheLayoutOfTheThreadWithTheKeyboardFocus() => WithUsAndRussianAsync(TestEdit.SingleLineOnItsOwnThread, test =>
    {
        // As in Notepad on Windows 11 (ADR-0031): the keys go to a control on a thread of its own, whose layout the user
        // switched; the window's own thread stays on US unless Windows switches the whole process.
        _ = test.Window.ActivateEditLayout(test.Russian.Handle);
        output.WriteLine(
            $"The window's thread: {test.Window.ActiveLayout}; the Edit control's thread: {test.Window.EditLayout}; a different input "
            + $"method for each app window: {WindowsLayoutService.InputMethodPerAppWindow}.");

        Assert.Equal(test.Russian, test.Window.EditLayout);
        Assert.Equal(_russian, test.Service.Current);
        return Task.CompletedTask;
    });

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task SwitchToAsync_AsksTheWindowWithTheKeyboardFocus_AndConfirmsOnItsThread() => WithUsAndRussianAsync(TestEdit.SingleLineOnItsOwnThread, async test =>
    {
        // The request goes where Windows sends the user's own switch: to the window with the focus (ADR-0031). The
        // top-level window refuses every request, so only a request to the Edit control can switch.
        _ = test.Window.ActivateEditLayout(test.Us.Handle);
        test.Window.RejectsLayoutRequests = true;

        long start = Stopwatch.GetTimestamp();
        bool confirmed = await test.Service.SwitchToAsync(_russian, _budget);
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        output.WriteLine($"Confirmed: {confirmed}, after {took.TotalMilliseconds:F2} ms; the window's thread: {test.Window.ActiveLayout}.");

        Assert.True(confirmed);
        Assert.True(took < _budget, $"Confirmed after {took.TotalMilliseconds:F1} ms.");
        Assert.Equal(0, test.Window.LayoutRequests);
        Assert.Equal(test.Russian, test.Window.EditLayout);
        Assert.Equal(_russian, test.Service.Current);
    });

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public void Current_OfALayoutLoadedAfterTheServiceWasBuilt_IsItsLayoutId()
    {
        IReadOnlyList<Hkl> before = Hkl.Installed();
        string klid = InstalledLayouts.FirstBaseKeyboardNotInstalled("00000415", "0000040C", "00000407", "00000410");
        using var service = new WindowsLayoutService();
        LayoutId current;
        using (TestWindow window = TestWindow.Open())
        {
            using TemporaryKeyboardLayout layout = TemporaryKeyboardLayout.Load(klid);
            nint previous = window.ActivateLayout(layout.Hkl.Handle);
            current = service.Current;
            _ = window.ActivateLayout(previous);
        }

        Assert.DoesNotContain(service.Installed, installed => installed.Id == new LayoutId(klid));
        Assert.Equal(new LayoutId(klid), current);
        Assert.Equal(before, Hkl.Installed());
    }

    [Fact]
    public async Task ALayoutLoadedAndThenUnloaded_ReplacesInstalledEachTime_WithItsMap()
    {
        // Ticket 073: Windows tells no other process, so the service reads the list every 250 ms.
        string klid = InstalledLayouts.FirstBaseKeyboardNotInstalled("00000415", "0000040C", "00000407", "00000410");
        using var service = new WindowsLayoutService();
        using var changed = new SemaphoreSlim(0);
        service.InstalledChanged += (_, _) => changed.Release();
        LayoutInfo? loaded;
        bool changedOnLoad;
        using (TemporaryKeyboardLayout.Load(klid))
        {
            changedOnLoad = await changed.WaitAsync(_listTimeout, TestContext.Current.CancellationToken);
            loaded = service.Installed.SingleOrDefault(layout => layout.Id == new LayoutId(klid));
        }

        bool changedOnUnload = await changed.WaitAsync(_listTimeout, TestContext.Current.CancellationToken);

        Assert.True(changedOnLoad, "No change when the layout was loaded.");
        Assert.NotNull(loaded);
        Assert.Equal(_languages[klid], loaded.Language);
        Assert.NotEmpty(loaded.Map.Entries);
        Assert.True(changedOnUnload, "No change when the layout was unloaded.");
        Assert.DoesNotContain(service.Installed, layout => layout.Id == new LayoutId(klid));
        Assert.Equal(Hkl.Installed().Count, service.Installed.Count);
    }

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task TheUsersSwitchHotkey_IsReportedAsTheUsers_AndTheServicesOwnSwitchIsNot() => WithUsAndRussianAsync(async test =>
    {
        // Ticket 073: Alt+Shift as test input, which the source made for tests takes for the user's keys; Windows switches
        // the window's thread, which has the keyboard focus, to the next layout in its list.
        var raised = new ConcurrentQueue<LayoutChanged>();
        test.Service.Changed += (_, change) => raised.Enqueue(change);
        using var source = new WindowsKeyboardSource(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true), time: null, test.Service);
        await using var reader = new InputEventReader(source);

        // Ticket 007: a hotkey that brought no change says, content-free, what the session looked like before the keys
        // and at the timeout.
        string beforeHotkey = SwitchState(test);
        TestInput.Send(test.Window, TestKey.Down(_leftAlt), TestKey.Down(_leftShift), TestKey.Up(_leftShift), TestKey.Up(_leftAlt));
        List<InputEvent> afterHotkey;
        try
        {
            afterHotkey = await reader.ReadUntilAsync(e => e is LayoutChanged, _changeTimeout);
        }
        catch (TimeoutException timeout)
        {
            throw new TimeoutException($"{timeout.Message} Before the keys: {beforeHotkey}. At the timeout: {SwitchState(test)}.", timeout);
        }

        LayoutId switchedTo = test.Service.Current;
        bool confirmed = await test.Service.SwitchToAsync(_us, _budget);
        List<InputEvent> afterSwitch = await reader.ReadUntilAsync(e => e is LayoutChanged, _changeTimeout);
        bool bothRaised = SpinWait.SpinUntil(() => raised.Count >= 2, _changeTimeout);
        output.WriteLine($"Alt+Shift switched US to {switchedTo.Value}; a different input method for each app window: {WindowsLayoutService.InputMethodPerAppWindow}. Before the keys: {beforeHotkey}.");

        Assert.NotEqual(_us, switchedTo);
        Assert.Equal(new LayoutChanged(switchedTo, IsUserInitiated: true), afterHotkey[^1]);
        Assert.True(confirmed);
        Assert.Equal(new LayoutChanged(_us, IsUserInitiated: false), afterSwitch[^1]);
        Assert.True(bothRaised, $"Raised: {raised.Count}.");
        Assert.Equal([afterHotkey[^1], afterSwitch[^1]], raised);
    });

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public Task InAClassicConsoleWindow_CurrentIsTheConsolesLayout_AndASwitchIsConfirmed() => WithUsAndRussianAsync(async test =>
    {
        // From 017: Windows names a thread of cmd.exe as the console window's, which has no layout; the service reads
        // and confirms on conhost's thread.
        LayoutId onUs;
        LayoutId onRussian;
        bool toUs;
        bool toRussian;
        using (TestConsole console = TestConsole.Open(test.Window))
        {
            toUs = await test.Service.SwitchToAsync(_us, _budget);
            onUs = test.Service.Current;
            long start = Stopwatch.GetTimestamp();
            toRussian = await test.Service.SwitchToAsync(_russian, _budget);
            TimeSpan took = Stopwatch.GetElapsedTime(start);
            onRussian = test.Service.Current;
            output.WriteLine($"Switched the console to Russian: {toRussian}, after {took.TotalMilliseconds:F2} ms.");
            _ = await test.Service.SwitchToAsync(_us, _budget);
        }

        Assert.True(toUs);
        Assert.Equal(_us, onUs);
        Assert.True(toRussian);
        Assert.Equal(_russian, onRussian);
    });

    /// <summary>
    /// The state a switch depends on, content-free (ticket 007): whether the test window has the foreground and the
    /// keyboard focus, the layouts of its thread and of the input with the focus, the service's current layout, the
    /// modifiers and every virtual key Windows has down, the switch hotkeys of <c>HKCU\Keyboard Layout\Toggle</c>, the
    /// user's preloaded layouts, substitutes and languages, the session's layout list and the Alt and Shift messages the window received.
    /// </summary>
    private static string SwitchState(SwitchTest test)
    {
        static string Of(Hkl? hkl) => hkl is Hkl value ? value.Value.ToString("X8", CultureInfo.InvariantCulture) : "none";
        FocusInput focus = FocusInput.Read();
        string modifiers = string.Join(
            "+",
            new (int Key, string Name)[] { (0x10, "Shift"), (0x11, "Ctrl"), (0x12, "Alt"), (0x5B, "LeftWin"), (0x5C, "RightWin") }
                .Where(modifier => NativeMethods.GetAsyncKeyState(modifier.Key) < 0)
                .Select(modifier => modifier.Name));
        string down = string.Join(
            " ",
            Enumerable.Range(1, 254).Where(key => NativeMethods.GetAsyncKeyState(key) < 0).Select(key => key.ToString("X2", CultureInfo.InvariantCulture)));
        string toggle;
        using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Toggle"))
        {
            toggle = string.Join(" ", new[] { "Hotkey", "Language Hotkey", "Layout Hotkey" }.Select(name => $"{name}={key?.GetValue(name) ?? "none"}"));
        }

        string preload = RegistryValues(@"Keyboard Layout\Preload");
        string substitutes = RegistryValues(@"Keyboard Layout\Substitutes");
        string languages;
        using (RegistryKey? profile = Registry.CurrentUser.OpenSubKey(@"Control Panel\International\User Profile"))
        {
            languages = profile?.GetValue("Languages") is string[] list ? string.Join(" ", list) : "none";
        }

        string received = string.Join(
            " ",
            test.Window.Keys.Where(key => key.Code == _leftAlt || key.Code == _leftShift)
                .Select(key => $"{(key.Code == _leftAlt ? "Alt" : "Shift")}{(key.Direction == KeyDirection.Down ? "↓" : "↑")}"));
        return $"foreground is the test window: {NativeMethods.GetForegroundWindow() == test.Window.Handle}, "
            + $"focus in the test window: {focus.Window == test.Window.Handle}, window thread's layout {Of(test.Window.ActiveLayout)}, "
            + $"focus thread's layout {Of(focus.Layout)}, service's current {test.Service.Current.Value}, "
            + $"modifiers down [{modifiers}], virtual keys down [{down}], toggle [{toggle}], preload [{preload}], substitutes [{substitutes}], "
            + $"user languages [{languages}], layouts [{string.Join(" ", Hkl.Installed().Select(hkl => Of(hkl)))}], "
            + $"window received [{received}]";
    }

    /// <summary>The values of a key under <c>HKEY_CURRENT_USER</c>, name=value, content-free settings (ticket 007).</summary>
    private static string RegistryValues(string path)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
        return key is null ? "none" : string.Join(" ", key.GetValueNames().Order(StringComparer.Ordinal).Select(name => $"{name}={key.GetValue(name)}"));
    }

    /// <summary>The layouts a service lists right after it was built.</summary>
    private static IReadOnlyList<LayoutInfo> InstalledNow()
    {
        using var service = new WindowsLayoutService();
        return service.Installed;
    }

    /// <summary>Whether the tests run on the CI runner of <c>ci.yml</c>: GitHub Actions sets <c>GITHUB_ACTIONS</c> there.</summary>
    private static bool OnTheCiRunner => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    private static (string Language, string? Q) LanguageAndQ(IReadOnlyList<LayoutInfo> installed, string id)
    {
        LayoutInfo layout = Assert.Single(installed, layout => layout.Id == new LayoutId(id));
        return (layout.Language, layout.Map.Lookup(_q, ModifierState.None)?.Text);
    }

    /// <summary>
    /// Runs a test with US and Russian loaded where they are missing, a test window in the foreground on US, and a
    /// service that lists both. Afterwards it switches the test process back to US with a request, which every thread
    /// of the process follows (measured in ticket 013), so that a loaded layout is active nowhere and can be unloaded,
    /// and checks that the session's layout list is as it was.
    /// </summary>
    private static Task WithUsAndRussianAsync(Func<SwitchTest, Task> test) => WithUsAndRussianAsync(TestEdit.None, test);

    /// <summary>The same, with a test window that holds an Edit control (ticket 015).</summary>
    private static async Task WithUsAndRussianAsync(TestEdit edit, Func<SwitchTest, Task> test)
    {
        IReadOnlyList<Hkl> before = Hkl.Installed();
        using (TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409"))
        using (TemporaryKeyboardLayout russian = TemporaryKeyboardLayout.Load("00000419"))
        using (TestWindow window = TestWindow.Open(edit))
        {
            nint previous = window.ActivateLayout(us.Hkl.Handle);
            using var service = new WindowsLayoutService();
            try
            {
                await test(new SwitchTest(service, window, us.Hkl, russian.Hkl));
            }
            finally
            {
                window.RejectsLayoutRequests = false;
                _ = await service.SwitchToAsync(_us, TimeSpan.FromSeconds(1));
                _ = window.ActivateLayout(previous);
            }
        }

        Assert.Equal(before, Hkl.Installed());
    }

    /// <summary>What a switching test works with.</summary>
    /// <param name="Service">A layout service that lists US and Russian.</param>
    /// <param name="Window">The test window in the foreground, on US when the test starts.</param>
    /// <param name="Us">The US layout.</param>
    /// <param name="Russian">The Russian layout.</param>
    private sealed record SwitchTest(WindowsLayoutService Service, TestWindow Window, Hkl Us, Hkl Russian);
}
