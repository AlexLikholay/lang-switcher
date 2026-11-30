using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace UiaSpike;

/// <summary>The spike's fixed choices.</summary>
internal static class Spike
{
    /// <summary>A token as the engine verifies one: Latin and Cyrillic, no space, nothing an app autocorrects without a boundary.</summary>
    internal const string Probe = "ghbdtnруддщ";

    /// <summary>
    /// UIA's connection and transaction timeout: the smallest value <c>IUIAutomation2</c> accepts. Measured on the dev
    /// machine: 0–49 ms give E_INVALIDARG and leave the defaults (2000 ms, 20000 ms) in place; 50 ms is taken. The 30 ms
    /// verification budget (ARCHITECTURE §11.2) can therefore not be a UIA timeout; reads are judged against it.
    /// </summary>
    internal const uint TimeoutMs = 50;

    /// <summary>The verification budget of ARCHITECTURE §11.2.</summary>
    internal const double BudgetMs = 30;

    internal const int Reads = 50;
}

/// <summary>A UI Automation client on this thread, in the MTA, as the platform worker will have it (ARCHITECTURE §4.1).</summary>
internal sealed class UiaSession : IDisposable
{
    private UiaSession(nint automation, uint defaultConnection, uint defaultTransaction)
    {
        Automation = automation;
        DefaultConnectionMs = defaultConnection;
        DefaultTransactionMs = defaultTransaction;
    }

    internal nint Automation { get; }

    internal uint DefaultConnectionMs { get; }

    internal uint DefaultTransactionMs { get; }

    /// <summary>A client with both timeouts set to <paramref name="timeoutMs"/>, or left at UIA's defaults when null.</summary>
    internal static UiaSession Create(uint? timeoutMs)
    {
        _ = Native.CoInitializeEx(0, Native.CoInitMultithreaded);
        int hr = Uia.Create(out nint automation);
        if (hr < 0 || automation == 0)
        {
            throw new InvalidOperationException($"CoCreateInstance(CUIAutomation8) failed: 0x{Measurement.Hex(hr)}");
        }

        var session = new UiaSession(automation, Uia.GetConnectionTimeout(automation), Uia.GetTransactionTimeout(automation));
        if (timeoutMs is { } timeout)
        {
            int connection = Uia.SetConnectionTimeout(automation, timeout);
            int transaction = Uia.SetTransactionTimeout(automation, timeout);
            if (connection < 0 || transaction < 0)
            {
                session.Dispose();
                throw new InvalidOperationException(
                    $"UIA refused a {timeout} ms timeout: connection 0x{Measurement.Hex(connection)}, transaction 0x{Measurement.Hex(transaction)}");
            }
        }

        return session;
    }

    internal void SetTimeouts(uint connectionMs, uint transactionMs)
    {
        _ = Uia.SetConnectionTimeout(Automation, connectionMs);
        _ = Uia.SetTransactionTimeout(Automation, transactionMs);
    }

    internal string Describe() => string.Create(
        CultureInfo.InvariantCulture,
        $"UIA client on a {Thread.CurrentThread.GetApartmentState()} thread; connection timeout {Uia.GetConnectionTimeout(Automation)} ms, transaction timeout {Uia.GetTransactionTimeout(Automation)} ms (UIA's defaults: {DefaultConnectionMs} ms, {DefaultTransactionMs} ms)");

    public void Dispose() => Uia.Release(Automation);
}

/// <summary>Content-free output: one block per field, a table at the end, JSON lines in <c>results/</c>.</summary>
internal static class Report
{
    internal static string ResultsPath(string mode)
    {
        string directory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "results"));
        _ = Directory.CreateDirectory(directory);
        return Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"{mode}-{DateTime.Now:yyyyMMdd-HHmmss}.jsonl"));
    }

    internal static string Json(FieldResult result) => JsonSerializer.Serialize(result);

    private static string B(bool value) => value ? "1" : "0";

    private static string B(bool? value) => value is { } v ? B(v) : "-";

    private static string Ms(double? value) => value is { } v ? v.ToString("F2", CultureInfo.InvariantCulture) : "-";

    private static string SelectionKind(int value) => value switch
    {
        0 => "None",
        1 => "Single",
        2 => "Multiple",
        _ => "-",
    };

    internal static void Print(FieldResult r)
    {
        string thread = r.FocusOnForegroundThread is { } same ? same ? "same" : "other" : "-";
        Console.WriteLine($"#{r.Index} {r.Time} {r.Process}{(r.FirstContact ? " (first contact)" : "")}: foreground class {r.ForegroundClass ?? "-"}, focus class {r.FocusClass ?? "-"} ({thread} thread), ES_PASSWORD {B(r.EditPassword)}");
        Console.WriteLine($"   element {r.ElementResult}: {r.ControlType}, framework {r.FrameworkId ?? "-"}, class {r.ClassName ?? "-"}, automation id {r.AutomationId ?? "-"}, process {r.ElementProcess}; keyboard focus {B(r.HasKeyboardFocus)}, IsPassword {B(r.IsPassword)}, own window {B(r.HasWindow)}, runtime id {r.RuntimeIdLength}");
        Console.WriteLine($"   patterns: TextPattern2 {B(r.TextPattern2)}, TextPattern {B(r.TextPattern)} (selection {SelectionKind(r.SupportedTextSelection)}), Value {B(r.ValuePattern)} (read-only {B(r.ValueIsReadOnly)}), LegacyIAccessible {B(r.LegacyPattern)} (role {r.LegacyRole ?? "-"}, state {r.LegacyState ?? "-"}, protected {B(r.LegacyProtected)}); GetFocusedElement {Ms(r.ElementMs)} ms, properties {Ms(r.PropertiesMs)} ms, failed calls {r.FailedPropertyCalls}");
        string settled = r.ChangedAfterMs is { } changed ? $"changed after {Ms(changed)} ms" : "same for 1 s";
        Console.WriteLine($"   password status: {r.PasswordStatus} ({(r.Resolved ? "resolved element" : "element not resolved")}); first answer {r.FirstControlType ?? "-"}, keyboard focus {B(r.FirstHasKeyboardFocus)}, IsPassword {B(r.FirstIsPassword)} -> {r.FirstPasswordStatus ?? "-"}, {settled}");
        if (r.CaretPath == "none")
        {
            Console.WriteLine(r.PasswordStatus == "Password" ? "   password field: nothing typed or read" : "   no text pattern: verification unavailable");
            return;
        }

        string typed = r.Typed ? r.ProbePresent ? $"typed the probe, seen after {Ms(r.EchoMs)} ms" : "typed the probe, NOT seen within 2 s" : "nothing typed";
        Console.WriteLine($"   caret: {r.CaretPath} (active {B(r.CaretActive)}); first read {Ms(r.FirstReadMs)} ms ({r.FirstRead}); {typed}");
        Console.WriteLine($"   {r.Reads} reads: total p50 {Ms(r.TotalP50)} p95 {Ms(r.TotalP95)} max {Ms(r.TotalMax)} ms; without finding the element p50 {Ms(r.FromElementP50)} p95 {Ms(r.FromElementP95)}; steps p50: element {Ms(r.ElementP50)}, pattern {Ms(r.PatternP50)}, caret {Ms(r.CaretP50)}, text {Ms(r.TextP50)}; matched {r.ReadsMatched}/{r.Reads}, over 30 ms {r.ReadsOverBudget} (without finding the element {r.FromElementOverBudget}), timeouts {r.Timeouts}, other errors {r.OtherErrors}, slowest failure {Ms(r.FailedMaxMs)} ms, failures: {r.ReadFailures ?? "none"}");
        if (r.EchoRuns > 0)
        {
            Console.WriteLine($"   single-key echo: shown after p50 {Ms(r.EchoAppearP50)} p95 {Ms(r.EchoAppearP95)} max {Ms(r.EchoAppearMax)} ms, removal seen after p50 {Ms(r.EchoRemoveP50)} p95 {Ms(r.EchoRemoveP95)} ms; not shown within 500 ms {r.EchoMissed}/{r.EchoRuns}{(r.EchoStopped ? "; stopped: the field did not come back to the probe" : "")}");
        }

        string selectionReads = r.SelectionReads > 0
            ? $"{r.SelectionReads} reads p50 {Ms(r.SelectionP50)} p95 {Ms(r.SelectionP95)} max {Ms(r.SelectionMax)} ms, matched {r.SelectionMatched}/{r.SelectionReads}, ranges {r.SelectionRanges}"
            : $"ranges {r.SelectionRanges?.ToString(CultureInfo.InvariantCulture) ?? "-"}";
        Console.WriteLine($"   selection: {r.Selection}; {selectionReads}");
        Console.WriteLine($"   cleanup: {r.Cleanup}");
    }

    internal static void Table(IReadOnlyList<FieldResult> results)
    {
        Console.WriteLine();
        Console.WriteLine(" #  process              control   framework  pwd  status       caret path   first   p50    p95    max    match  t/o  sel p50  sel ok  cleanup");
        foreach (FieldResult r in results)
        {
            string path = r.CaretPath switch
            {
                "TextPattern2.GetCaretRange" => "caret range",
                "TextPattern.GetSelection" => "selection",
                _ => "-",
            };
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{r.Index,2}  {Cut(r.Process, 19),-19}  {Cut(r.ControlType, 8),-8}  {Cut(r.FrameworkId ?? "-", 9),-9}  {B(r.IsPassword),-3}  {r.PasswordStatus,-11}  {path,-11}  {Ms(r.FirstReadMs),6}  {Ms(r.TotalP50),5}  {Ms(r.TotalP95),5}  {Ms(r.TotalMax),6}  {r.ReadsMatched,2}/{r.Reads,-2}  {r.Timeouts,3}  {Ms(r.SelectionP50),7}  {r.SelectionMatched,2}/{r.SelectionReads,-2}  {r.Cleanup}"));
        }
    }

    private static string Cut(string value, int length) => value.Length <= length ? value : value[..length];
}

/// <summary>The spike's modes.</summary>
internal static class Modes
{
    internal static int Usage()
    {
        Console.WriteLine("Spike 016 (throwaway): UIA verification and password detection. See spikes/uia/README.md.");
        Console.WriteLine("  measure [--minutes N] [--reads N] [--echo N]   measure the focused field on Ctrl+Shift+F9 or Ctrl+Shift+Y");
        Console.WriteLine("  selftest                            measure an Edit and a RichEdit of a child process, no input");
        Console.WriteLine("  hang                                block a child's UI thread and time UIA calls with 30 ms timeouts");
        return 2;
    }

    private static int Option(string[] args, string name, int fallback)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? int.Parse(args[at + 1], CultureInfo.InvariantCulture) : fallback;
    }

    internal static unsafe int Measure(string[] args)
    {
        int minutes = Option(args, "--minutes", 30);
        var options = new MeasureOptions("measure", Spike.Probe, Option(args, "--reads", Spike.Reads), 20, CanType: true, Option(args, "--echo", 10));
        using UiaSession session = UiaSession.Create(Spike.TimeoutMs);
        string resultsPath = Report.ResultsPath("measure");
        using var results = new StreamWriter(resultsPath) { AutoFlush = true };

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

        Console.WriteLine($"Spike 016 measure. {session.Describe()}.");
        Console.WriteLine($"Probe: {Spike.Probe.Length} characters, Latin and Cyrillic; typed only into the focused field after the hotkey and removed afterwards; never Enter. Nothing typed or read in a password field.");
        Console.WriteLine($"Hotkeys: {(f9 ? "Ctrl+Shift+F9" : "")}{(f9 && y ? " or " : "")}{(y ? "Ctrl+Shift+Y" : "")}; a beep follows each measurement. Runs {minutes} min; Ctrl+C ends it. Results: {resultsPath}");

        var measured = new List<FieldResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long started = Stopwatch.GetTimestamp();
        long beat = started;
        try
        {
            while (!stop && Measurement.Since(started) < minutes * 60_000.0)
            {
                Native.Message message;
                if (Native.PeekMessage(&message, 0, Native.WindowMessageHotKey, Native.WindowMessageHotKey, Native.PeekRemove))
                {
                    _ = Keyboard.WaitForModifiersUp(3000);
                    Thread.Sleep(100);
                    WindowFacts window = WindowFacts.Read();
                    FieldResult result = FieldMeasurement.Measure(
                        session.Automation, Uia.GetFocusedElement, window, options, measured.Count + 1, seen.Add(window.Process));
                    measured.Add(result);
                    results.WriteLine(Report.Json(result));
                    Report.Print(result);
                    _ = Native.MessageBeep(0);
                    while (Native.PeekMessage(&message, 0, Native.WindowMessageHotKey, Native.WindowMessageHotKey, Native.PeekRemove))
                    {
                        // Hotkeys pressed while measuring are dropped.
                    }

                    beat = Stopwatch.GetTimestamp();
                    continue;
                }

                Thread.Sleep(50);
                if (Measurement.Since(beat) >= 10_000)
                {
                    beat = Stopwatch.GetTimestamp();
                    double left = minutes - (Measurement.Since(started) / 60_000.0);
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[{DateTime.Now:HH:mm:ss}] waiting for the hotkey; {measured.Count} measured; {left:F0} min left"));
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

    internal static int SelfTest()
    {
        using HangHostProcess host = HangHostProcess.Start();
        using UiaSession session = UiaSession.Create(Spike.TimeoutMs);
        Console.WriteLine($"Spike 016 self-test. {session.Describe()}.");
        var options = new MeasureOptions("selftest", Spike.Probe, Spike.Reads, 10, CanType: false, EchoRuns: 0);
        var measured = new List<FieldResult>();
        foreach ((string name, nint window) in new[] { ("Edit", host.Edit), ("RichEdit", host.RichEdit) })
        {
            ElementSource source = (nint automation, out nint element) => Uia.ElementFromHandle(automation, window, out element);
            FieldResult result = FieldMeasurement.Measure(session.Automation, source, window: null, options, measured.Count + 1, firstContact: measured.Count == 0);
            result.Process = name;
            measured.Add(result);
            Report.Print(result);
        }

        Report.Table(measured);
        return 0;
    }

    internal static int Hang()
    {
        const int HangMs = 3000;
        using HangHostProcess host = HangHostProcess.Start();
        using UiaSession session = UiaSession.Create(Spike.TimeoutMs);
        Console.WriteLine($"Spike 016 hang experiment. {session.Describe()}.");
        Console.WriteLine($"The host's UI thread is blocked for {HangMs} ms; reads run back to back for {HangMs - 500} ms of it.");
        foreach ((string name, nint window) in new[] { ("Edit (UIA's Win32 proxy, in this process)", host.Edit), ("RichEdit (its own provider, in the host)", host.RichEdit) })
        {
            int hr = Uia.ElementFromHandle(session.Automation, window, out nint kept);
            if (hr < 0 || kept == 0)
            {
                Console.WriteLine($"{name}: ElementFromHandle failed 0x{Measurement.Hex(hr)}");
                continue;
            }

            try
            {
                ElementSource fresh = (nint automation, out nint element) => Uia.ElementFromHandle(automation, window, out element);
                ElementSource cached = (nint _, out nint element) =>
                {
                    _ = Marshal.AddRef(kept);
                    element = kept;
                    return 0;
                };
                Console.WriteLine(name);
                foreach ((string kind, ElementSource source) in new[] { ("element from the window each time", fresh), ("element kept from before", cached) })
                {
                    Summary(kind, "responsive", Reads(session, source, 10));
                    host.Hang(HangMs);
                    long start = Stopwatch.GetTimestamp();
                    Thread.Sleep(100);
                    var during = new List<CaretRead>();
                    while (Measurement.Since(start) < HangMs - 400)
                    {
                        during.Add(Measurement.ReadBeforeCaret(session.Automation, source, Spike.Probe));
                    }

                    Summary(kind, "hung", during);
                    while (Measurement.Since(start) < HangMs + 300)
                    {
                        Thread.Sleep(20);
                    }

                    Summary(kind, "after the hang", Reads(session, source, 5));
                }
            }
            finally
            {
                Uia.Release(kept);
            }
        }

        using (UiaSession second = UiaSession.Create(null))
        {
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"A second CUIAutomation8 created now reads connection {Uia.GetConnectionTimeout(second.Automation)} ms, transaction {Uia.GetTransactionTimeout(second.Automation)} ms."));
        }

        const int LongHangMs = 5000;
        session.SetTimeouts(session.DefaultConnectionMs, session.DefaultTransactionMs);
        Console.WriteLine($"Back to UIA's defaults ({session.DefaultConnectionMs} ms, {session.DefaultTransactionMs} ms), one read during a {LongHangMs} ms hang:");
        foreach ((string name, nint window) in new[] { ("Edit", host.Edit), ("RichEdit", host.RichEdit) })
        {
            int hr = Uia.ElementFromHandle(session.Automation, window, out nint kept);
            try
            {
                ElementSource fresh = (nint automation, out nint element) => Uia.ElementFromHandle(automation, window, out element);
                ElementSource cached = (nint _, out nint element) =>
                {
                    _ = Marshal.AddRef(kept);
                    element = kept;
                    return 0;
                };
                foreach ((string kind, ElementSource source) in new[] { ("element from the window", fresh), ("element kept from before", cached) })
                {
                    if (hr < 0 && source == cached)
                    {
                        continue;
                    }

                    host.Hang(LongHangMs);
                    long start = Stopwatch.GetTimestamp();
                    Thread.Sleep(100);
                    CaretRead read = Measurement.ReadBeforeCaret(session.Automation, source, Spike.Probe);
                    Console.WriteLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"  {name}, {kind}: {read.TotalMs:F1} ms ({(read.Succeeded ? "ok, after the hang ended" : $"failed at {read.FailedStep}, 0x{Measurement.Hex(read.Hr)}")})"));
                    while (Measurement.Since(start) < LongHangMs + 300)
                    {
                        Thread.Sleep(20);
                    }
                }
            }
            finally
            {
                Uia.Release(kept);
            }
        }

        return 0;
    }

    private static List<CaretRead> Reads(UiaSession session, ElementSource source, int count)
    {
        var reads = new List<CaretRead>(count);
        for (int i = 0; i < count; i++)
        {
            reads.Add(Measurement.ReadBeforeCaret(session.Automation, source, Spike.Probe));
        }

        return reads;
    }

    private static void Summary(string kind, string phase, List<CaretRead> reads)
    {
        int timeouts = reads.Count(read => read.Hr == Uia.ErrorTimeout);
        string failures = string.Join(
            ", ",
            reads.Where(read => !read.Succeeded).GroupBy(read => $"{read.FailedStep} 0x{Measurement.Hex(read.Hr)}").Select(group => $"{group.Key} x{group.Count()}"));
        double[] times = [.. reads.Select(read => read.TotalMs)];
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  {kind}, {phase}: {reads.Count} reads, ok {reads.Count(read => read.Succeeded)} (matched {reads.Count(read => read.Matched)}), timeouts {timeouts}; failures: {(failures.Length > 0 ? failures : "none")}; per read {Stats.Summary(times)}; over 50 ms: {times.Count(time => time > 50)}"));
    }
}
