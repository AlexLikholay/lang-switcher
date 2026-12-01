using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using LangSwitcher.Platform.Windows;

namespace LayoutSwitchSpike;

/// <summary>The product's layout service, the session's layouts and the poller, for one run of the tool.</summary>
internal sealed class Session : IDisposable
{
    internal Session()
    {
        Service = new WindowsLayoutService();
        Layouts = new InstalledLayouts(Service);
        Poller = new Poller();
    }

    internal WindowsLayoutService Service { get; }

    internal InstalledLayouts Layouts { get; }

    internal Poller Poller { get; }

    public void Dispose() => Poller.Dispose();
}

/// <param name="Requests">Switches through <c>SwitchToAsync</c> per setting value.</param>
/// <param name="Presses">Presses of each emulated chord per setting value.</param>
/// <param name="WinSpacePresses">At most this many presses of Win+Space, whose flyout shows each time.</param>
/// <param name="Chords">The chords to emulate after the requests.</param>
/// <param name="ToggleSetting">Measure again with the per-app setting the other way (session only, restored at once).</param>
/// <param name="LateMs">After a <c>false</c>, how much longer to watch for the layout arriving late.</param>
/// <param name="PauseMs">Pause between two switches.</param>
internal sealed record MeasureOptions(
    int Requests, int Presses, int WinSpacePresses, IReadOnlyList<Chord> Chords, bool ToggleSetting, double LateMs, int PauseMs);

/// <summary>One phase of a run: one way of switching, with the per-app setting one way. Content-free.</summary>
internal sealed class PhaseResult
{
    /// <summary>
    /// <c>request</c> (the product's <c>SwitchToAsync</c>), <c>request real thread</c> (the spike's own request, confirmed
    /// on the console window's real thread) or <c>hotkey &lt;chord&gt;</c>.
    /// </summary>
    public string Kind { get; set; } = "";

    public bool PerAppInputMethod { get; set; }

    public int Attempts { get; set; }

    /// <summary>
    /// <c>request</c>: <c>SwitchToAsync</c> returned true. <c>request real thread</c>: the watched thread had the target
    /// within 50 ms. Hotkeys: the watched thread's layout changed in time.
    /// </summary>
    public int Confirmed { get; set; }

    /// <summary>Not confirmed, but the watched thread had the target within the late window after the call.</summary>
    public int Late { get; set; }

    /// <summary>When the late ones arrived, from the call (for <c>request</c>: seen only after its <c>false</c>).</summary>
    public double? LateP50Ms { get; set; }

    public double? LateMaxMs { get; set; }

    /// <summary>Confirmation time from the call (the chord's <c>SendInput</c>), of the confirmed ones.</summary>
    public double? P50Ms { get; set; }

    public double? P95Ms { get; set; }

    public double? MaxMs { get; set; }

    /// <summary>How long a <c>false</c> took to come back.</summary>
    public double? FalseP50Ms { get; set; }

    /// <summary><c>request real thread</c>: posts <c>PostMessage</c> refused (UIPI).</summary>
    public int PostsRefused { get; set; }

    /// <summary>The last error of a refused post (5: access denied).</summary>
    public int? PostError { get; set; }

    /// <summary>Confirmed switches whose focus window was on another thread than the foreground window.</summary>
    public int ForegroundChecked { get; set; }

    /// <summary>... after which the foreground window's thread had the new layout too (20 ms later).</summary>
    public int ForegroundFollowed { get; set; }

    /// <summary>Confirmed switches after which every thread of the watched thread's process that has a layout had the new one.</summary>
    public int ProcessAllFollowed { get; set; }

    /// <summary>After the last confirmed switch: threads of the process with the new layout / threads with a layout.</summary>
    public string? ProcessThreads { get; set; }

    public int StrayModifiers { get; set; }

    public string? StrayModifierKeys { get; set; }

    public int MenuMode { get; set; }

    public int FocusChanged { get; set; }

    public int ForegroundChanged { get; set; }

    /// <summary>Hotkeys: the layout changes seen, with counts ("uk F0A80422 -> ru 04192000 x10").</summary>
    public string? Transitions { get; set; }

    /// <summary>Self-test: <c>WM_INPUTLANGCHANGEREQUEST</c> the test window's top-level window received during the phase.</summary>
    public int? RequestsReceived { get; set; }

    /// <summary>Self-test: <c>WM_INPUTLANGCHANGE</c> it received.</summary>
    public int? ChangesReceived { get; set; }

    public string? Stopped { get; set; }

    internal void SetTimes(List<double> confirmed, List<double> refused, List<double> late)
    {
        P50Ms = Stats.Percentile(confirmed, 0.5);
        P95Ms = Stats.Percentile(confirmed, 0.95);
        MaxMs = confirmed.Count > 0 ? confirmed.Max() : null;
        FalseP50Ms = Stats.Percentile(refused, 0.5);
        LateP50Ms = Stats.Percentile(late, 0.5);
        LateMaxMs = late.Count > 0 ? late.Max() : null;
    }
}

/// <summary>One run: the application in the foreground measured once. Content-free.</summary>
internal sealed class RunResult
{
    public string Kind { get; set; } = "run";

    public int Index { get; set; }

    public string Time { get; set; } = "";

    /// <summary><c>measure</c> or <c>selftest</c>.</summary>
    public string Mode { get; set; } = "";

    /// <summary>The foreground process (<c>GetWindowThreadProcessId</c>), or the self-test window.</summary>
    public string Application { get; set; } = "";

    public string? ForegroundClass { get; set; }

    public string? FocusClass { get; set; }

    /// <summary>The process <c>GetWindowThreadProcessId</c> names for the foreground window's thread (cmd for a console window).</summary>
    public string? ForegroundThreadProcess { get; set; }

    /// <summary>The process of <c>SwitchToAsync</c>'s thread (the app's own for a UWP window in ApplicationFrameHost).</summary>
    public string? TargetProcess { get; set; }

    /// <summary>The process of the thread the spike watches (conhost for a console window).</summary>
    public string? ObservedProcess { get; set; }

    /// <summary>The spike watches another thread than <c>SwitchToAsync</c> confirms on (a console window).</summary>
    public bool ObservedDiffers { get; set; }

    public bool HasFocusWindow { get; set; }

    public bool FocusOnForegroundThread { get; set; }

    /// <summary>The watched thread's process's integrity level; null when its token cannot be read.</summary>
    public int? IntegrityLevel { get; set; }

    /// <summary>The layout of <c>SwitchToAsync</c>'s thread ("none": it has none).</summary>
    public string InitialTargetLayout { get; set; } = "";

    public string InitialObservedLayout { get; set; } = "";

    public string InitialForegroundLayout { get; set; } = "";

    public List<PhaseResult> Phases { get; set; } = [];

    public string Restore { get; set; } = "";

    public bool LayoutListChanged { get; set; }
}

/// <summary>A layout change the spike did not make, seen by the sampler: the user's own switch. Content-free.</summary>
internal sealed class UserSwitch
{
    public string Kind { get; set; } = "user-switch";

    public string Time { get; set; } = "";

    public string Application { get; set; } = "";

    public string? ForegroundClass { get; set; }

    public string? FocusClass { get; set; }

    public bool HasFocusWindow { get; set; }

    public bool FocusOnForegroundThread { get; set; }

    public bool PerAppInputMethod { get; set; }

    /// <summary>The watched thread (the focus window's, else the foreground window's real one).</summary>
    public string TargetFrom { get; set; } = "";

    public string TargetTo { get; set; } = "";

    public string ForegroundFrom { get; set; } = "";

    public string ForegroundTo { get; set; } = "";

    /// <summary>Since the foreground window last changed: with the setting off a newly active window takes the layout late.</summary>
    public double SinceForegroundChangeMs { get; set; }
}

/// <summary>The measurement of the application in the foreground (README.md).</summary>
internal static class Measurement
{
    /// <summary>The confirmation budget of ARCHITECTURE §11.2, as the engine passes it.</summary>
    internal static readonly TimeSpan ConfirmTimeout = TimeSpan.FromMilliseconds(50);

    private const string ForegroundLost = "the foreground window changed";

    internal static double Since(long start) => Stopwatch.GetElapsedTime(start).TotalMilliseconds;

    /// <summary>
    /// Measures the foreground application: requests, then each chord, with the per-app setting as it is and, if asked,
    /// the other way; then restores the setting and the layout the watched thread had.
    /// </summary>
    internal static RunResult Run(
        int index, string mode, string? name, Session session, MeasureOptions options, Func<(int Requests, int Changes)>? counters = null)
    {
        FocusFacts start = FocusFacts.Read();
        RunResult run = Describe(index, mode, name, start, session.Layouts);
        uint original = Threads.LayoutOf(start.ObservedThread);
        bool setting = PerAppInputSetting.Get();
        try
        {
            Phases(run, start, setting, session, options, counters);
            if (options.ToggleSetting && run.Phases.All(phase => phase.Stopped is null))
            {
                if (PerAppInputSetting.Set(!setting))
                {
                    Thread.Sleep(300);
                    Phases(run, start, !setting, session, options, counters);
                }
                else
                {
                    run.Phases.Add(new PhaseResult { Kind = "toggle", PerAppInputMethod = setting, Stopped = "the setting could not be changed" });
                }
            }
        }
        finally
        {
            if (PerAppInputSetting.Get() != setting)
            {
                _ = PerAppInputSetting.Set(setting);
            }

            if (Modifiers.AnyDown())
            {
                Modifiers.Release();
            }

            run.Restore = Restore(start, original, session, options);
            run.LayoutListChanged = !session.Layouts.Unchanged();
        }

        return run;
    }

    private static RunResult Describe(int index, string mode, string? name, FocusFacts start, InstalledLayouts layouts)
    {
        uint observedProcess = Threads.ProcessOf(start.ObservedThread);
        return new RunResult
        {
            Index = index,
            Time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            Mode = mode,
            Application = name ?? Threads.ProcessName(start.ForegroundProcess),
            ForegroundClass = Native.ClassNameOf(start.Foreground),
            FocusClass = Native.ClassNameOf(start.Focus),
            ForegroundThreadProcess = Threads.ProcessName(Threads.ProcessOf(start.ForegroundThread)),
            TargetProcess = Threads.ProcessName(Threads.ProcessOf(start.TargetThread)),
            ObservedProcess = Threads.ProcessName(observedProcess),
            ObservedDiffers = start.ObservedThread != start.TargetThread,
            HasFocusWindow = start.HasFocusWindow,
            FocusOnForegroundThread = start.OnForegroundThread,
            IntegrityLevel = Threads.IntegrityLevelOf(observedProcess),
            InitialTargetLayout = layouts.Name(Threads.LayoutOf(start.TargetThread)),
            InitialObservedLayout = layouts.Name(Threads.LayoutOf(start.ObservedThread)),
            InitialForegroundLayout = layouts.Name(Threads.LayoutOf(start.RealForegroundThread)),
        };
    }

    private static void Phases(
        RunResult run, FocusFacts start, bool setting, Session session, MeasureOptions options, Func<(int Requests, int Changes)>? counters)
    {
        if (options.Requests > 0)
        {
            run.Phases.Add(Requests(start, setting, session, options, counters));
            if (start.ObservedThread != start.TargetThread && run.Phases[^1].Stopped is null)
            {
                run.Phases.Add(RealThreadRequests(start, setting, session, options));
            }
        }

        foreach (Chord chord in options.Chords)
        {
            if (run.Phases.Any(phase => phase.Stopped == ForegroundLost))
            {
                return;
            }

            run.Phases.Add(Hotkey(chord, start, setting, session, options, counters));
        }
    }

    /// <summary>Switches through the product's <c>SwitchToAsync</c>, each time to the layout after the watched thread's.</summary>
    private static PhaseResult Requests(
        FocusFacts start, bool setting, Session session, MeasureOptions options, Func<(int Requests, int Changes)>? counters)
    {
        var phase = new PhaseResult { Kind = "request", PerAppInputMethod = setting };
        var confirmed = new List<double>();
        var refused = new List<double>();
        var late = new List<double>();
        (int Requests, int Changes) counted = counters?.Invoke() ?? default;
        for (int i = 0; i < options.Requests; i++)
        {
            FocusFacts before = FocusFacts.Read();
            if (before.Foreground != start.Foreground)
            {
                phase.Stopped = ForegroundLost;
                break;
            }

            SpikeLayout target = session.Layouts.Next(Threads.LayoutOf(before.ObservedThread));
            long call = Stopwatch.GetTimestamp();
            bool switched = session.Service.SwitchToAsync(target.Id, ConfirmTimeout).GetAwaiter().GetResult();
            double ms = Since(call);
            phase.Attempts++;
            bool arrived = switched;
            if (switched)
            {
                phase.Confirmed++;
                confirmed.Add(ms);
            }
            else
            {
                refused.Add(ms);
                double? at = session.Poller.Until(
                    () => Threads.LayoutOf(before.ObservedThread) == target.Hkl, call, ConfirmTimeout.TotalMilliseconds + options.LateMs);
                if (at is { } time)
                {
                    phase.Late++;
                    late.Add(time);
                    arrived = true;
                }
            }

            Thread.Sleep(20);
            SideEffects(phase, before);
            if (arrived)
            {
                Followers(phase, before, target.Hkl);
            }

            Thread.Sleep(options.PauseMs);
        }

        phase.SetTimes(confirmed, refused, late);
        Received(phase, counters, counted);
        return phase;
    }

    /// <summary>
    /// The request <c>SwitchToAsync</c> posts, to the same window, but confirmed on the thread the spike watches: what the
    /// product would get if it knew a console window's real thread.
    /// </summary>
    private static PhaseResult RealThreadRequests(FocusFacts start, bool setting, Session session, MeasureOptions options)
    {
        var phase = new PhaseResult { Kind = "request real thread", PerAppInputMethod = setting };
        var confirmed = new List<double>();
        var late = new List<double>();
        for (int i = 0; i < options.Requests; i++)
        {
            FocusFacts before = FocusFacts.Read();
            if (before.Foreground != start.Foreground)
            {
                phase.Stopped = ForegroundLost;
                break;
            }

            SpikeLayout target = session.Layouts.Next(Threads.LayoutOf(before.ObservedThread));
            long call = Stopwatch.GetTimestamp();
            bool posted = Native.PostMessage(before.TargetWindow, Native.WindowMessageInputLanguageChangeRequest, 0, (int)target.Hkl);
            phase.Attempts++;
            if (!posted)
            {
                phase.PostsRefused++;
                phase.PostError = Marshal.GetLastPInvokeError();
            }

            bool arrived = false;
            if (session.Poller.Until(() => Threads.LayoutOf(before.ObservedThread) == target.Hkl, call, ConfirmTimeout.TotalMilliseconds) is { } time)
            {
                phase.Confirmed++;
                confirmed.Add(time);
                arrived = true;
            }
            else if (session.Poller.Until(
                () => Threads.LayoutOf(before.ObservedThread) == target.Hkl, call, ConfirmTimeout.TotalMilliseconds + options.LateMs) is { } later)
            {
                phase.Late++;
                late.Add(later);
                arrived = true;
            }

            Thread.Sleep(20);
            SideEffects(phase, before);
            if (arrived)
            {
                Followers(phase, before, target.Hkl);
            }

            Thread.Sleep(options.PauseMs);
        }

        phase.SetTimes(confirmed, [], late);
        return phase;
    }

    /// <summary>Presses an emulated chord and watches the watched thread's layout change, as the fallback would.</summary>
    private static PhaseResult Hotkey(
        Chord chord, FocusFacts start, bool setting, Session session, MeasureOptions options, Func<(int Requests, int Changes)>? counters)
    {
        var phase = new PhaseResult { Kind = $"hotkey {chord.Name}", PerAppInputMethod = setting };
        var changed = new List<double>();
        var transitions = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var stray = new SortedSet<string>(StringComparer.Ordinal);
        (int Requests, int Changes) counted = counters?.Invoke() ?? default;
        int presses = chord == Chord.WinSpace ? Math.Min(options.Presses, options.WinSpacePresses) : options.Presses;
        for (int i = 0; i < presses; i++)
        {
            if (!WaitForForeground(start.Foreground, session.Poller))
            {
                phase.Stopped = ForegroundLost;
                break;
            }

            FocusFacts before = FocusFacts.Read();
            uint from = Threads.LayoutOf(before.ObservedThread);
            long sent = Stopwatch.GetTimestamp();
            uint events = chord.Send();
            if (events != chord.Events)
            {
                phase.Stopped = $"SendInput inserted {events} of {chord.Events} events";
                Modifiers.Release();
                break;
            }

            double? ms = session.Poller.Until(() => Threads.LayoutOf(before.ObservedThread) != from, sent, chord.TimeoutMs);
            phase.Attempts++;
            uint to = Threads.LayoutOf(before.ObservedThread);
            if (ms is { } time)
            {
                phase.Confirmed++;
                changed.Add(time);
                string transition = $"{session.Layouts.Name(from)} -> {session.Layouts.Name(to)}";
                transitions[transition] = transitions.GetValueOrDefault(transition) + 1;
            }

            Thread.Sleep(30);
            if (Modifiers.AnyDown())
            {
                phase.StrayModifiers++;
                _ = stray.Add(Modifiers.Down());
                Modifiers.Release();
            }

            SideEffects(phase, before);
            if (ms is not null)
            {
                Followers(phase, before, to);
            }

            Thread.Sleep(options.PauseMs);
        }

        phase.SetTimes(changed, [], []);
        phase.Transitions = transitions.Count > 0 ? string.Join(", ", transitions.Select(pair => $"{pair.Key} x{pair.Value}")) : null;
        phase.StrayModifierKeys = stray.Count > 0 ? string.Join(", ", stray) : null;
        Received(phase, counters, counted);
        return phase;
    }

    /// <summary>Win+Space's flyout may take the foreground for a moment: wait up to 1 s for the measured window.</summary>
    private static bool WaitForForeground(nint window, Poller poller) =>
        poller.Until(() => Native.GetForegroundWindow() == window, Stopwatch.GetTimestamp(), 1000) is not null;

    private static void SideEffects(PhaseResult phase, FocusFacts before)
    {
        FocusFacts after = FocusFacts.Read();
        if (after.Foreground != before.Foreground)
        {
            phase.ForegroundChanged++;
        }
        else if (after.Focus != before.Focus)
        {
            phase.FocusChanged++;
        }

        if (after.InMenuMode)
        {
            phase.MenuMode++;
        }
    }

    private static void Followers(PhaseResult phase, FocusFacts before, uint layout)
    {
        if (!before.OnForegroundThread)
        {
            phase.ForegroundChecked++;
            if (Threads.LayoutOf(before.ForegroundThread) == layout)
            {
                phase.ForegroundFollowed++;
            }
        }

        (int with, int total) = Threads.Following(Threads.ProcessOf(before.ObservedThread), layout);
        if (total > 0 && with == total)
        {
            phase.ProcessAllFollowed++;
        }

        phase.ProcessThreads = $"{with}/{total}";
    }

    private static void Received(PhaseResult phase, Func<(int Requests, int Changes)>? counters, (int Requests, int Changes) counted)
    {
        if (counters is null)
        {
            return;
        }

        (int requests, int changes) = counters();
        phase.RequestsReceived = requests - counted.Requests;
        phase.ChangesReceived = changes - counted.Changes;
    }

    /// <summary>Back to the layout the watched thread had before the run: a request, else the chords.</summary>
    private static string Restore(FocusFacts start, uint original, Session session, MeasureOptions options)
    {
        if (!WaitForForeground(start.Foreground, session.Poller))
        {
            return "not restored: the foreground window changed";
        }

        FocusFacts now = FocusFacts.Read();
        if (Threads.LayoutOf(now.ObservedThread) == original)
        {
            return "back at the original layout";
        }

        SpikeLayout? target = session.Layouts.Find(original);
        if (target is null)
        {
            return "not restored: the original layout is not installed";
        }

        if (session.Service.SwitchToAsync(target.Id, ConfirmTimeout).GetAwaiter().GetResult()
            || session.Poller.Until(() => Threads.LayoutOf(now.ObservedThread) == original, Stopwatch.GetTimestamp(), 100) is not null)
        {
            return "restored by a request";
        }

        foreach (Chord chord in options.Chords.Where(chord => chord != Chord.WinSpace))
        {
            for (int i = 0; i < session.Layouts.All.Count; i++)
            {
                uint from = Threads.LayoutOf(now.ObservedThread);
                long sent = Stopwatch.GetTimestamp();
                _ = chord.Send();
                _ = session.Poller.Until(() => Threads.LayoutOf(now.ObservedThread) != from, sent, chord.TimeoutMs);
                if (Threads.LayoutOf(now.ObservedThread) == original)
                {
                    return $"restored by {chord.Name}";
                }
            }
        }

        return "not restored";
    }
}

/// <summary>Nearest-rank percentiles, as the tracer's latency log computes them (ticket 015).</summary>
internal static class Stats
{
    internal static double? Percentile(IReadOnlyCollection<double> values, double quantile)
    {
        if (values.Count == 0)
        {
            return null;
        }

        double[] sorted = [.. values.Order()];
        int rank = Math.Max(1, (int)Math.Ceiling(quantile * sorted.Length));
        return sorted[rank - 1];
    }
}
