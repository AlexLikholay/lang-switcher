using LangSwitcher.App;
using LangSwitcher.App.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// One run of the composed app (ticket 090; it replaces the tracer session of ticket 015) against a test window: US and
/// exactly one Russian layout installed (Russian is loaded where none is), a test window in the foreground on US, a data
/// directory and a packs folder of the test's own (the fixture packs en and ru, en and ru enabled), the committed
/// thresholds, and the app composed in the test process by <see cref="AppHost"/> on a keyboard source that takes test
/// input as typed. Disposing it stops the app, switches the test process back to US with a request, and unloads US if it
/// loaded it. A session may also leave the app to a process of its own (<see cref="AppProcessTests"/>).
/// </summary>
/// <remarks>
/// A Russian layout the session loaded stays loaded until the Windows session ends (ticket 007, decision of the user,
/// 2026-12-12): see the history of <c>TracerSession</c>.
/// </remarks>
internal sealed class AppSession : IAsyncDisposable
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly ScanCode _space = new(0x39, IsExtended: false);

    private readonly TemporaryKeyboardLayout _us;
    private readonly nint _previousLayout;
    private readonly (TimeSpan Pause, int Gen0, int Gen1, int Gen2) _collectionsAtStart = Collections();
    private bool _stopped;

    private AppSession(TemporaryKeyboardLayout us, TestEdit edit)
    {
        _us = us;
        Layouts = new WindowsLayoutService();
        Us = Assert.Single(Layouts.Installed, layout => layout.Id == new LayoutId("00000409"));
        Russian = Assert.Single(Layouts.Installed, layout => layout.Language == "ru");
        RussianHkl = Hkl.Installed().Single(hkl => LanguageTags.PackLanguageOf(hkl.LanguageId) == "ru");
        Window = TestWindow.Open(edit);
        _previousLayout = Window.ActivateLayout(us.Hkl.Handle);
    }

    /// <summary>The session's own directory: <c>data</c>, <c>packs</c> and anything a test writes.</summary>
    internal TemporaryDirectory Directory { get; } = new();

    /// <summary>The app's data directory.</summary>
    internal string DataDirectory => Directory.Combine("data");

    /// <summary>The app's packs folder.</summary>
    internal string PacksDirectory => Directory.Combine("packs");

    internal TestWindow Window { get; }

    /// <summary>The diagnostics log of the app in the test process.</summary>
    internal DiagnosticsLog? Log { get; private set; }

    /// <summary>Every count and duration the app in the test process reported, beside its log.</summary>
    internal RecordingSink Recording { get; } = new();

    /// <summary>The app in the test process; null for a session that leaves it to a process of its own.</summary>
    internal AppHost? Host { get; private set; }

    /// <summary>The app in the test process, which the test asked for.</summary>
    internal AppHost App => Host ?? throw new InvalidOperationException("The session runs no app in the test process.");

    /// <summary>The test's own view of the layouts: the active one, and switching back to US.</summary>
    internal WindowsLayoutService Layouts { get; }

    internal LayoutInfo Us { get; }

    internal LayoutInfo Russian { get; }

    internal Hkl UsHkl => _us.Hkl;

    internal Hkl RussianHkl { get; }

    /// <summary>
    /// Starts a session; with <paramref name="startApp"/>, the app in the test process, and returns once the engine has armed
    /// the gate for the test window (unless <paramref name="waitForArming"/> is false) and the first text read is warm.
    /// </summary>
    /// <param name="edit">The test window's Edit control: on the window's thread by default.</param>
    /// <param name="lexicons">Wraps the packs, to inject faults.</param>
    /// <param name="extraRussian">Words the Russian fixture pack has besides its own.</param>
    /// <param name="emptyPacks">An empty packs folder: the app runs Degraded.</param>
    /// <param name="thresholds">The thresholds file's text; the committed file by default.</param>
    /// <param name="startApp">Whether the app runs in the test process.</param>
    /// <param name="waitForArming">Whether to wait for the gate armed (not for a password field).</param>
    /// <param name="undosBeforeException">The rule of undos (ADR-0043), on at this number of undos; off by default.</param>
    /// <param name="exceptionAfterDeletion">The deletion rule (ADR-0043, ticket 034); off by default.</param>
    /// <param name="typoCorrection">The typo mode as the settings file has it (ADR-0035): <c>hint</c> by default.</param>
    /// <param name="hintPopup">Whether a typo hint shows in a window by the tray (ADR-0077); off by default.</param>
    internal static AppSession Start(
        TestEdit edit = TestEdit.SingleLine,
        Func<ILexiconProvider, ILexiconProvider>? lexicons = null,
        IEnumerable<string>? extraRussian = null,
        bool emptyPacks = false,
        string? thresholds = null,
        bool startApp = true,
        bool waitForArming = true,
        int? undosBeforeException = null,
        bool exceptionAfterDeletion = false,
        string? typoCorrection = null,
        bool hintPopup = false)
    {
        TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        AppSession session;
        try
        {
            using (var layouts = new WindowsLayoutService())
            {
                if (!layouts.Installed.Any(layout => layout.Language == "ru"))
                {
                    _ = TemporaryKeyboardLayout.Load("00000419");
                }
            }

            session = new AppSession(us, edit);
        }
        catch
        {
            us.Dispose();
            throw;
        }

        try
        {
            session.Directory.WriteSettings(session.DataDirectory, ["en", "ru"], undosBeforeException, exceptionAfterDeletion, typoCorrection, hintPopup);
            if (emptyPacks)
            {
                _ = System.IO.Directory.CreateDirectory(session.PacksDirectory);
            }
            else
            {
                FixturePacks.WriteEnglishAndRussian(session.PacksDirectory, extraRussian);
            }

            string thresholdsFile = AppOptions.Default.ThresholdsFile;
            if (thresholds is not null)
            {
                thresholdsFile = session.Directory.Combine("thresholds.json");
                File.WriteAllText(thresholdsFile, thresholds);
            }

            if (startApp)
            {
                session.StartApp(thresholdsFile, lexicons, waitForArming);
            }

            return session;
        }
        catch
        {
            session.DisposeAsync().AsTask().GetAwaiter().GetResult();
            throw;
        }
    }

    /// <summary>
    /// Types text on US keys into the test window: each word's letters in one batch, as fast as input can come, and its
    /// Space once the window shows them. Right after a batch of letters the Edit control's thread is still taking them in,
    /// and the verification at the Space waited for it: 16–32 ms against 2–4 ms for the same read on an idle window
    /// (ticket 090, measured on the dev machine), past the verifier's 30 ms deadline now and then, which leaves the word as
    /// typed (safe). A person's Space never comes that soon after the last letter.
    /// </summary>
    internal void Type(string text)
    {
        foreach (string part in SplitAtSpaces(text))
        {
            if (part == " ")
            {
                TestInput.Send(Window, TestKey.Tap(_space));
                continue;
            }

            int before = Window.EditText.Length;
            TestInput.Send(Window, [.. part.SelectMany(character => TestKey.Tap(KeyOnUs(character)))]);
            _ = SpinWait.SpinUntil(() => Window.EditText.Length >= before + part.Length, TimeSpan.FromSeconds(2));
        }
    }

    /// <summary>
    /// A test's setup: has ghbdtn corrected to привет in an empty field, the focus read through UI Automation first (ticket 093,
    /// as 092's journal tests do). A first reading of the text that ends at its 30 ms deadline, as happens on the CI runner,
    /// leaves the word as typed (safe, ADR-0008): the field is emptied and the word typed once more.
    /// </summary>
    internal void TypeUntilCorrected()
    {
        Assert.True(SpinWait.SpinUntil(() => App.Focus.Current.CanReadText, _timeout), $"The test window's text cannot be read. {Describe()}");
        for (int attempt = 0; attempt < 5 && Window.EditText != "привет "; attempt++)
        {
            int decided = Recording.DurationsOf(EngineMetric.Decision).Count;
            Window.SetEditText(string.Empty);
            Type("ghbdtn ");
            _ = WaitForDurations(EngineMetric.Decision, decided + 1);
            _ = SpinWait.SpinUntil(() => Window.EditText == "привет ", TimeSpan.FromSeconds(2));
        }

        Assert.True(Window.EditText == "привет ", $"The setup's word was not corrected. {Describe()}");
    }

    /// <summary>
    /// Waits until the engine has recorded the last word's correction, the layout switched: its undo window is then open for
    /// every key that comes after. Undo is pending only after the first Backspace (ADR-0050), so the arming does not tell.
    /// </summary>
    internal void WaitForTheCorrection() =>
        Assert.True(SpinWait.SpinUntil(() => App.Engine.JournalItems is [{ IsUndo: false }, ..], _timeout), $"No correction was recorded. {Describe()}");

    /// <summary>
    /// Undoes the correction as a person does (ADR-0050): a Backspace, and another once the engine has undo pending, which a
    /// second press that comes too soon after the first would miss.
    /// </summary>
    internal void Undo(ScanCode backspace)
    {
        TestInput.Send(Window, TestKey.Tap(backspace));
        Assert.True(SpinWait.SpinUntil(() => App.Keyboard.Arming.IsUndoPending, _timeout), $"Undo did not become pending. {Describe()}");
        TestInput.Send(Window, TestKey.Tap(backspace));
    }

    /// <summary>Types text on US keys into the test window in one batch, as fast as input can come: keys typed during a hold.</summary>
    internal void TypeBurst(string text) => TestInput.Send(Window, [.. text.SelectMany(character => TestKey.Tap(KeyOnUs(character)))]);

    /// <summary>Types text on US keys as a person does: each key on its own, with a pause after it.</summary>
    internal async Task TypeSlowlyAsync(string text, TimeSpan pause)
    {
        foreach (char character in text)
        {
            TestInput.Send(Window, TestKey.Tap(KeyOnUs(character)));
            await Task.Delay(pause);
        }
    }

    /// <summary>The US keys of a text, for a key sequence as the user store keeps it.</summary>
    internal ScanCode[] KeysOnUs(string text) => [.. text.Select(KeyOnUs)];

    /// <summary>Waits until the current layout is <paramref name="expected"/>; the layout then, or at the timeout.</summary>
    internal LayoutId WaitForCurrentLayout(LayoutId expected)
    {
        _ = SpinWait.SpinUntil(() => Layouts.Current == expected, _timeout);
        return Layouts.Current;
    }

    /// <summary>Waits until <paramref name="count"/> durations of a metric were recorded; the durations then, or at the timeout.</summary>
    internal IReadOnlyList<TimeSpan> WaitForDurations<TMetric>(TMetric metric, int count)
        where TMetric : struct, Enum
    {
        _ = SpinWait.SpinUntil(() => Recording.DurationsOf(metric).Count >= count, _timeout);
        return Recording.DurationsOf(metric);
    }

    /// <summary>
    /// Has the test select something in the window until the engine has read the selection (ticket 034). A read that ended at
    /// its 30 ms deadline, as happens on the CI runner, gives no selection, and the deletion rule then rightly records nothing:
    /// the selection is made and read once more.
    /// </summary>
    internal void SelectUntilRead(Action select)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int reads = Recording.DurationsOf(EngineMetric.SelectionRead).Count;
            int failed = FailedSelectionReads();
            select();
            Assert.True(WaitForDurations(EngineMetric.SelectionRead, reads + 1).Count > reads, $"The selection was not read. {Describe()}");
            if (FailedSelectionReads() == failed)
            {
                return;
            }
        }

        Assert.Fail($"No read of the selection ended in time. {Describe()}");
    }

    private int FailedSelectionReads() =>
        Recording.CountOf(SelectionDiagnostic.DeadlinePassed) + Recording.CountOf(SelectionDiagnostic.ReadFailed) + Recording.CountOf(SelectionDiagnostic.Busy);

    /// <summary>Switches the test process back to US with a request, as the user's own switch would.</summary>
    internal async Task SwitchBackToUsAsync() => Assert.True(await Layouts.SwitchToAsync(Us.Id, _timeout), "The switch back to US was not confirmed.");

    /// <summary>Switches the test process to Russian with a request, as the user's own switch would.</summary>
    internal async Task SwitchToRussianAsync() => Assert.True(await Layouts.SwitchToAsync(Russian.Id, _timeout), "The switch to Russian was not confirmed.");

    /// <summary>Stops the app in the test process and closes its log: its data directory is then as the app left it.</summary>
    internal void StopApp()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        Host?.Dispose();
        Log?.Dispose();
    }

    /// <summary>Stops the app and starts it again on the same data directory, as a restart does.</summary>
    internal void RestartApp()
    {
        StopApp();
        _stopped = false;
        StartApp(AppOptions.Default.ThresholdsFile, lexicons: null, waitForArming: true);
    }

    /// <summary>
    /// The session's state, content-free: the foreground, the arming, the engine's run and state, the focus snapshot, the
    /// layouts, the process's garbage collections, the machine's busiest processes and every count and duration.
    /// </summary>
    internal string Describe()
    {
        nint foreground = TestInterop.GetForegroundWindow();
        string app = Host is { } host
            ? $"armed: {host.Keyboard.Arming.IsArmed}, engine run: {host.EngineRun.Status}, state: {host.State}, focus: {host.Focus.Current.Id.Value} "
              + $"{host.Focus.Current.PasswordStatus} text {host.Focus.Current.CanReadText}; "
            : "no app in the test process; ";
        (TimeSpan pause, int gen0, int gen1, int gen2) = Collections();
        return string.Join(
            Environment.NewLine,
            $"Session (content-free): foreground is the test window: {foreground == Window.Handle}; {app}layouts: window thread {Window.ActiveLayout}, "
            + $"Edit thread {Window.EditLayout}, current {Layouts.Current}.",
            $"Collections during the session (gen 0, 1, 2): {gen0 - _collectionsAtStart.Gen0}, {gen1 - _collectionsAtStart.Gen1}, {gen2 - _collectionsAtStart.Gen2}; "
            + $"paused {(pause - _collectionsAtStart.Pause).TotalMilliseconds:F1} ms.",
            $"{MachineActivity.Recent(TimeSpan.FromSeconds(15), services: false)}.",
            Recording.Summary());
    }

    public async ValueTask DisposeAsync()
    {
        TestContext.Current.TestOutputHelper?.WriteLine(Describe());
        try
        {
            StopApp();
            _ = await Layouts.SwitchToAsync(Us.Id, TimeSpan.FromSeconds(1));
            _ = Window.ActivateLayout(_previousLayout);
            Window.Dispose();
        }
        finally
        {
            Layouts.Dispose();
            _us.Dispose();
            Directory.Dispose();
        }
    }

    private static (TimeSpan Pause, int Gen0, int Gen1, int Gen2) Collections() =>
        (GC.GetTotalPauseDuration(), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));

    private void StartApp(string thresholdsFile, Func<ILexiconProvider, ILexiconProvider>? lexicons, bool waitForArming)
    {
        var options = new AppOptions
        {
            DataDirectory = DataDirectory,
            PacksDirectory = PacksDirectory,
            ThresholdsFile = thresholdsFile,
            AutostartKey = null,
        };
        Log = new DiagnosticsLog(Path.Combine(DataDirectory, "logs"), TimeProvider.System, Timeout.InfiniteTimeSpan);
        Host = AppHost.Start(options, Log, new AppHostHooks(AcceptsTestInput: true, lexicons, Recording));
        if (!waitForArming)
        {
            return;
        }

        // The classification settles first: a snapshot from Win32 alone has another focus id than UIA's, and a change of
        // focus id while a word is typed leaves that word as typed.
        bool readable = SpinWait.SpinUntil(() => Host.Focus.Current.CanReadText, TimeSpan.FromSeconds(5));
        if (!SpinWait.SpinUntil(() => Host.Keyboard.Arming.IsArmed, _timeout))
        {
            Assert.Fail($"The app did not arm the gate for the test window. {Describe()}");
        }

        if (readable)
        {
            // Cold first paths (docs/TEST-STABILITY.md §1): the first text read of a process through a control took 30–58 ms
            // on the CI runner (ticket 007), past the verifier's 30 ms, so the first correction would be left as typed. Warm it
            // once, unmeasured; the product's first read after a start is measured in AppProcessTests (ticket 075's note).
            _ = Host.Verifier.TextBeforeCaretEndsWithAsync("x", TimeSpan.FromSeconds(1)).GetAwaiter().GetResult();
            _ = SpinWait.SpinUntil(() => !Host.Focus.IsUiaThreadAtWork, _timeout);
        }
    }

    private static IEnumerable<string> SplitAtSpaces(string text)
    {
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i == text.Length || text[i] == ' ')
            {
                if (i > start)
                {
                    yield return text[start..i];
                }

                if (i < text.Length)
                {
                    yield return " ";
                }

                start = i + 1;
            }
        }
    }

    private ScanCode KeyOnUs(char character) => character == ' '
        ? _space
        : Us.Map.Entries.Single(entry => entry.Modifiers == ModifierState.None && entry.Text == character.ToString()).Code;
}
