using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace LayoutSwitchSpike;

/// <summary>Content-free output: a block per run, a line per user switch, a table at the end, JSON lines in <c>results/</c>.</summary>
internal static class Report
{
    private static readonly Lock _console = new();

    internal static string ResultsPath(string mode)
    {
        string directory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "results"));
        _ = Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"{mode}-{DateTime.Now:yyyyMMdd-HHmmss}.jsonl");
    }

    internal static string Json<T>(T value) => JsonSerializer.Serialize(value);

    internal static void Line(string text)
    {
        lock (_console)
        {
            Console.WriteLine(text);
        }
    }

    private static string Ms(double? value) => value is { } v ? v.ToString("F1", CultureInfo.InvariantCulture) : "-";

    private static string Thread(bool hasFocusWindow, bool onForegroundThread) =>
        !hasFocusWindow ? "no focus window" : onForegroundThread ? "same thread" : "other thread";

    private static string Integrity(int? level) => level switch
    {
        null => "unreadable",
        0x1000 => "low",
        0x2000 => "medium",
        0x2100 => "medium+",
        0x3000 => "high",
        0x4000 => "system",
        { } other => $"0x{other:X}",
    };

    internal static void Print(RunResult run)
    {
        lock (_console)
        {
            string observed = run.ObservedDiffers ? $"; the spike watches a thread of {run.ObservedProcess} ({run.InitialObservedLayout})" : "";
            Console.WriteLine($"#{run.Index} {run.Time} {run.Application}: foreground {run.ForegroundClass ?? "-"} (thread of {run.ForegroundThreadProcess}), focus {run.FocusClass ?? "-"} (thread of {run.TargetProcess}; {Thread(run.HasFocusWindow, run.FocusOnForegroundThread)}){observed}; integrity {Integrity(run.IntegrityLevel)}; layouts: SwitchToAsync's thread {run.InitialTargetLayout}, foreground thread {run.InitialForegroundLayout}");
            foreach (PhaseResult phase in run.Phases)
            {
                bool request = phase.Kind.StartsWith("request", StringComparison.Ordinal);
                string verb = request ? "confirmed" : "changed";
                string late = request ? $"; false after p50 {Ms(phase.FalseP50Ms)} ms; arrived anyway {phase.Late} (p50 {Ms(phase.LateP50Ms)}, max {Ms(phase.LateMaxMs)} ms after the call)" : "";
                late += phase.PostsRefused > 0 ? $"; PostMessage refused {phase.PostsRefused} (error {phase.PostError})" : "";
                string followers = phase.ForegroundChecked > 0 ? $"; foreground thread followed {phase.ForegroundFollowed}/{phase.ForegroundChecked}" : "";
                string received = phase.RequestsReceived is { } requests ? $"; top-level window received {requests} requests, {phase.ChangesReceived} changes" : "";
                string stray = phase.StrayModifiers > 0 ? $" ({phase.StrayModifierKeys})" : "";
                Console.WriteLine($"   {phase.Kind} (per-app {PerAppInputSetting.Describe(phase.PerAppInputMethod)}): {phase.Confirmed}/{phase.Attempts} {verb}, p50 {Ms(phase.P50Ms)} p95 {Ms(phase.P95Ms)} max {Ms(phase.MaxMs)} ms{late}{followers}; every process thread followed {phase.ProcessAllFollowed}/{phase.Confirmed} (last {phase.ProcessThreads ?? "-"}){received}");
                Console.WriteLine($"      side effects: stray modifiers {phase.StrayModifiers}{stray}, menu mode {phase.MenuMode}, focus changed {phase.FocusChanged}, foreground changed {phase.ForegroundChanged}{(phase.Transitions is null ? "" : $"; seen: {phase.Transitions}")}{(phase.Stopped is null ? "" : $"; STOPPED: {phase.Stopped}")}");
            }

            Console.WriteLine($"   restore: {run.Restore}{(run.LayoutListChanged ? "; THE SESSION'S LAYOUT LIST CHANGED" : "")}");
        }
    }

    internal static void Print(UserSwitch change) => Line(
        $"[{change.Time}] a switch not made by the spike in {change.Application} (per-app {PerAppInputSetting.Describe(change.PerAppInputMethod)}, {Thread(change.HasFocusWindow, change.FocusOnForegroundThread)}, {change.SinceForegroundChangeMs:F0} ms after the foreground changed): target thread {change.TargetFrom} -> {change.TargetTo} ({change.FocusClass ?? change.ForegroundClass}); foreground thread {change.ForegroundFrom} -> {change.ForegroundTo} ({change.ForegroundClass})");

    internal static void Table(IReadOnlyList<RunResult> runs)
    {
        lock (_console)
        {
            Console.WriteLine();
            Console.WriteLine(" #  application           thread  per-app  kind              ok/n    p50    p95    max  late  fg-fol  stray  menu  stopped");
            foreach (RunResult run in runs)
            {
                string thread = !run.HasFocusWindow ? "none" : run.FocusOnForegroundThread ? "same" : "other";
                foreach (PhaseResult phase in run.Phases)
                {
                    string followed = phase.ForegroundChecked > 0 ? $"{phase.ForegroundFollowed}/{phase.ForegroundChecked}" : "-";
                    Console.WriteLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"{run.Index,2}  {Cut(run.Application, 20),-20}  {thread,-6}  {PerAppInputSetting.Describe(phase.PerAppInputMethod),-7}  {Cut(phase.Kind, 16),-16}  {phase.Confirmed,2}/{phase.Attempts,-3}  {Ms(phase.P50Ms),5}  {Ms(phase.P95Ms),5}  {Ms(phase.MaxMs),5}  {phase.Late,4}  {followed,6}  {phase.StrayModifiers,5}  {phase.MenuMode,4}  {phase.Stopped ?? ""}"));
                }
            }
        }
    }

    private static string Cut(string value, int length) => value.Length <= length ? value : value[..length];
}

/// <summary>The spike's modes (README.md).</summary>
internal static class Modes
{
    internal static int Usage()
    {
        Console.WriteLine("Spike 017 (throwaway): layout switching across applications. See spikes/layout-switch/README.md.");
        Console.WriteLine("  measure [--requests N] [--presses N] [--hotkey configured|alt-shift|ctrl-shift|win-space|all|none]");
        Console.WriteLine("          [--toggle-setting] [--late-ms N] [--minutes N]   measure the foreground application on Ctrl+Shift+F9 or Ctrl+Shift+Y");
        Console.WriteLine("  selftest [--requests N] [--presses N] [--win-space N] [--hotkey ...] [--toggle-setting]   the spike's own windows");
        Console.WriteLine("  watch [--minutes N]          report layout changes the spike did not make (the user's switches)");
        Console.WriteLine("  hold [accepting|refusing|refusingparent] [--seconds N]   a self-test window for the user's own switches");
        Console.WriteLine("  hotkeys                      the user's switch hotkeys, the per-app setting and the layouts");
        Console.WriteLine("  setting show|on|off          the per-app setting, changed for this session only");
        return 2;
    }

    private static int Option(string[] args, string name, int fallback)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? int.Parse(args[at + 1], CultureInfo.InvariantCulture) : fallback;
    }

    private static string? Text(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static IReadOnlyList<Chord> Chords(string? hotkey) => hotkey switch
    {
        null or "configured" => SwitchHotkeys.LanguageChord() is { } chord ? [chord] : [],
        "none" => [],
        "all" => Chord.All,
        _ => Chord.Named(hotkey) is { } named ? [named] : throw new ArgumentException($"Unknown hotkey: {hotkey}"),
    };

    private static void Header(string title, Session session, MeasureOptions? options, string resultsPath)
    {
        Console.WriteLine($"Spike 017 {title}. {WindowsBuild.Describe()}; per-app input method {PerAppInputSetting.Describe(PerAppInputSetting.Get())}.");
        Console.WriteLine($"Layouts: {session.Layouts}.");
        Console.WriteLine($"{SwitchHotkeys.Summary()}.");
        if (options is not null)
        {
            Console.WriteLine($"Per run: {options.Requests} requests through SwitchToAsync (50 ms), then {options.Presses} presses of {(options.Chords.Count == 0 ? "no chord" : string.Join(", ", options.Chords))} (Win+Space at most {options.WinSpacePresses}); {(options.ToggleSetting ? "then all again with the per-app setting the other way (this session only, restored at once)" : "the per-app setting as it is")}. Nothing is typed.");
        }

        Console.WriteLine($"Results: {resultsPath}");
    }

    internal static unsafe int Measure(string[] args)
    {
        int minutes = Option(args, "--minutes", 60);
        var options = new MeasureOptions(
            Option(args, "--requests", 30), Option(args, "--presses", 30), Option(args, "--win-space", 6), Chords(Text(args, "--hotkey")),
            args.Contains("--toggle-setting"), Option(args, "--late-ms", 250), Option(args, "--pause-ms", 50));
        using var session = new Session();
        string resultsPath = Report.ResultsPath("measure");
        using var results = new StreamWriter(resultsPath) { AutoFlush = true };
        var writing = new Lock();
        Header("measure", session, options, resultsPath);

        bool f9 = Native.RegisterHotKey(0, 1, Native.ModControl | Native.ModShift | Native.ModNoRepeat, 0x78);
        bool y = Native.RegisterHotKey(0, 2, Native.ModControl | Native.ModShift | Native.ModNoRepeat, 0x59);
        if (!f9 && !y)
        {
            Console.WriteLine($"Neither Ctrl+Shift+F9 nor Ctrl+Shift+Y could be registered (error {Marshal.GetLastPInvokeError()}).");
            return 1;
        }

        bool stop = false;
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop = true;
        };

        Console.WriteLine($"Hotkey: {(f9 ? "Ctrl+Shift+F9" : "")}{(f9 && y ? " or " : "")}{(y ? "Ctrl+Shift+Y" : "")} measures the foreground application; keep hands off until the beep. Runs {minutes} min; Ctrl+C ends it.");
        var measured = new List<RunResult>();
        using var sampler = new Sampler(session.Layouts, change =>
        {
            lock (writing)
            {
                results.WriteLine(Report.Json(change));
            }

            Report.Print(change);
        });

        long started = Stopwatch.GetTimestamp();
        long beat = started;
        try
        {
            while (!stop && Measurement.Since(started) < minutes * 60_000.0)
            {
                Native.Message message;
                if (Native.PeekMessage(&message, 0, Native.WindowMessageHotKey, Native.WindowMessageHotKey, Native.PeekRemove))
                {
                    sampler.Pause();
                    _ = Modifiers.WaitUntilUp(3000);
                    Thread.Sleep(150);
                    RunResult run = Measurement.Run(measured.Count + 1, "measure", null, session, options);
                    measured.Add(run);
                    lock (writing)
                    {
                        results.WriteLine(Report.Json(run));
                    }

                    Report.Print(run);
                    _ = Native.MessageBeep(0);
                    while (Native.PeekMessage(&message, 0, Native.WindowMessageHotKey, Native.WindowMessageHotKey, Native.PeekRemove))
                    {
                        // Hotkeys pressed while measuring are dropped.
                    }

                    sampler.Resume();
                    beat = Stopwatch.GetTimestamp();
                    continue;
                }

                Thread.Sleep(50);
                if (Measurement.Since(beat) >= 10_000)
                {
                    beat = Stopwatch.GetTimestamp();
                    double left = minutes - (Measurement.Since(started) / 60_000.0);
                    Report.Line($"[{DateTime.Now:HH:mm:ss}] waiting for the hotkey; {measured.Count} measured; {left:F0} min left");
                }
            }
        }
        finally
        {
            _ = Native.UnregisterHotKey(0, 1);
            _ = Native.UnregisterHotKey(0, 2);
            Report.Table(measured);
            Console.WriteLine($"Ended: {measured.Count} measured. Results: {resultsPath}");
        }

        return 0;
    }

    internal static int SelfTest(string[] args)
    {
        var options = new MeasureOptions(
            Option(args, "--requests", 30), Option(args, "--presses", 12), Option(args, "--win-space", 6), Chords(Text(args, "--hotkey") ?? "all"),
            args.Contains("--toggle-setting"), Option(args, "--late-ms", 100), Option(args, "--pause-ms", 50));
        using var session = new Session();
        string resultsPath = Report.ResultsPath("selftest");
        using var results = new StreamWriter(resultsPath) { AutoFlush = true };
        Header("self-test", session, options, resultsPath);
        if (!Modifiers.WaitUntilUp(5000))
        {
            Console.WriteLine($"A modifier is down ({Modifiers.Down()}); nothing measured.");
            return 1;
        }

        string? only = Text(args, "--window");
        var runs = new List<RunResult>();
        foreach (WindowKind kind in Enum.GetValues<WindowKind>().Where(kind => only is null || kind.ToString().Equals(only, StringComparison.OrdinalIgnoreCase)))
        {
            using SpikeWindow window = SpikeWindow.Open(kind);
            if (!window.TakeForeground())
            {
                Console.WriteLine($"{window.Name}: the window could not take the foreground; not measured.");
                continue;
            }

            RunResult run = Measurement.Run(runs.Count + 1, "selftest", window.Name, session, options, () => SpikeWindow.Counters);
            runs.Add(run);
            results.WriteLine(Report.Json(run));
            Report.Print(run);
        }

        Report.Table(runs);
        return 0;
    }

    internal static int Watch(string[] args)
    {
        int minutes = Option(args, "--minutes", 10);
        using var session = new Session();
        string resultsPath = Report.ResultsPath("watch");
        using var results = new StreamWriter(resultsPath) { AutoFlush = true };
        var writing = new Lock();
        Header("watch", session, null, resultsPath);
        bool stop = false;
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop = true;
        };

        int seen = 0;
        using var sampler = new Sampler(session.Layouts, change =>
        {
            lock (writing)
            {
                results.WriteLine(Report.Json(change));
                seen++;
            }

            Report.Print(change);
        });
        Console.WriteLine($"Watching for {minutes} min; Ctrl+C ends it.");
        long started = Stopwatch.GetTimestamp();
        long beat = started;
        while (!stop && Measurement.Since(started) < minutes * 60_000.0)
        {
            Thread.Sleep(100);
            if (Measurement.Since(beat) >= 10_000)
            {
                beat = Stopwatch.GetTimestamp();
                Report.Line($"[{DateTime.Now:HH:mm:ss}] watching; {Volatile.Read(ref seen)} switches seen; {minutes - (Measurement.Since(started) / 60_000.0):F0} min left");
            }
        }

        return 0;
    }

    /// <summary>
    /// Keeps a self-test window in the foreground for the user's own switches and reports, as they happen, its thread's
    /// layout and the <c>WM_INPUTLANGCHANGEREQUEST</c> and <c>WM_INPUTLANGCHANGE</c> it received: whether the user's
    /// physical switch hotkey goes through the request.
    /// </summary>
    internal static int Hold(string[] args)
    {
        WindowKind kind = Enum.Parse<WindowKind>(args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal)) ?? "Refusing", ignoreCase: true);
        int seconds = Option(args, "--seconds", 90);
        using var session = new Session();
        using SpikeWindow window = SpikeWindow.Open(kind);
        bool front = window.TakeForeground();
        uint thread = window.ThreadId;
        (int lastRequests, int lastChanges) = SpikeWindow.Counters;
        uint lastLayout = Threads.LayoutOf(thread);
        Console.WriteLine($"Spike 017 hold: {window.Name}, {(front ? "in the foreground" : "NOT in the foreground: click its title bar")}; layout {session.Layouts.Name(lastLayout)}. Switch the layout yourself now; the window closes after {seconds} s.");
        long start = Stopwatch.GetTimestamp();
        while (Measurement.Since(start) < seconds * 1000.0)
        {
            Thread.Sleep(20);
            (int requests, int changes) = SpikeWindow.Counters;
            uint layout = Threads.LayoutOf(thread);
            bool isFront = Native.GetForegroundWindow() == window.Handle;
            if (requests != lastRequests || changes != lastChanges || layout != lastLayout || isFront != front)
            {
                Report.Line($"[{DateTime.Now:HH:mm:ss.fff}] layout {session.Layouts.Name(layout)}; requests received {requests}, changes received {changes}; {(isFront ? "in the foreground" : "not in the foreground")}");
                (lastRequests, lastChanges, lastLayout, front) = (requests, changes, layout, isFront);
            }
        }

        Console.WriteLine($"Ended: requests received {lastRequests}, changes received {lastChanges}.");
        return 0;
    }

    internal static int Hotkeys()
    {
        using var session = new Session();
        Console.WriteLine(WindowsBuild.Describe());
        Console.WriteLine(SwitchHotkeys.Summary());
        Console.WriteLine($"The chord the spike emulates by default: {SwitchHotkeys.LanguageChord()?.Name ?? "none"}");
        Console.WriteLine($"Per-app input method: {PerAppInputSetting.Describe(PerAppInputSetting.Get())}");
        Console.WriteLine($"Layouts: {session.Layouts}");
        return 0;
    }

    internal static int Setting(string[] args)
    {
        string value = args.FirstOrDefault() ?? "show";
        if (value is "on" or "off")
        {
            bool before = PerAppInputSetting.Get();
            bool changed = PerAppInputSetting.Set(value == "on");
            Console.WriteLine($"Per-app input method: {PerAppInputSetting.Describe(before)} -> {PerAppInputSetting.Describe(PerAppInputSetting.Get())} ({(changed ? "set for this session" : "NOT set")}).");
            return changed ? 0 : 1;
        }

        Console.WriteLine($"Per-app input method: {PerAppInputSetting.Describe(PerAppInputSetting.Get())}.");
        return 0;
    }
}
