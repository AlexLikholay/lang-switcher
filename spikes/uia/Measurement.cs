using System.Diagnostics;
using System.Globalization;

namespace UiaSpike;

/// <summary>Where a measurement takes its element from: the focused one, or a window's (self-test, hang experiment).</summary>
internal delegate int ElementSource(nint automation, out nint element);

/// <summary>
/// One read of the text before the caret: the time of each step and whether the text ended with the probe. It holds no
/// text: what UIA returns is compared in memory and dropped (ADR-0011).
/// </summary>
internal readonly record struct CaretRead(
    int Hr, string FailedStep, double ElementMs, double PatternMs, double CaretMs, double TextMs, bool Matched,
    bool ViaCaretRange, bool CaretActive)
{
    internal double TotalMs => ElementMs + PatternMs + CaretMs + TextMs;

    /// <summary>The read without finding the element: what a verifier pays when it keeps the focus provider's element.</summary>
    internal double FromElementMs => PatternMs + CaretMs + TextMs;

    internal bool Succeeded => Hr >= 0 && FailedStep.Length == 0;
}

/// <summary>
/// One read of the selection: its time, the number of ranges, whether the first one is exactly the probe and whether it
/// is empty (a degenerate range at the caret).
/// </summary>
internal readonly record struct SelectionRead(int Hr, double TotalMs, int Ranges, bool Matched, bool Empty);

/// <summary>The facts UIA gives about an element, as the focus provider (070) would read them. Content-free.</summary>
internal sealed record ElementFacts(
    int Hr, double ElementMs, double PropertiesMs, int ProcessId, int ControlType, string? ClassName, string? FrameworkId,
    string? AutomationId, bool IsPassword, bool HasKeyboardFocus, bool IsKeyboardFocusable, bool HasWindow,
    int RuntimeIdLength, bool TextPattern2, bool TextPattern, bool ValuePattern, bool LegacyPattern, bool LegacyProtected,
    int SupportedTextSelection, int FailedCalls, int? LegacyRole, int? LegacyState, bool? ValueIsReadOnly)
{
    /// <summary>What changes when the focus moves to another field, or when a first contact settles.</summary>
    internal string Signature => $"{ControlType}|{IsPassword}|{HasKeyboardFocus}|{AutomationId}|{TextPattern}|{TextPattern2}";

    /// <summary>
    /// Whether the element is the text input itself rather than a window or pane around it: it has the keyboard focus
    /// and is an edit or document or offers a text or value pattern. The spike's first criterion for ADR-0024's
    /// "resolved element"; Firefox's read-only page document passed it, so ADR-0033 also requires the element not to be
    /// read-only and drops the value pattern alone (the report evaluates both on the recorded facts).
    /// </summary>
    internal bool Resolved => HasKeyboardFocus
        && (ControlType is Uia.EditControlType or Uia.DocumentControlType || TextPattern || ValuePattern);

    /// <summary>The password status ADR-0024 would derive: UIA IsPassword or ES_PASSWORD; NotPassword only on positive evidence.</summary>
    internal string PasswordStatus(bool? editPassword) =>
        IsPassword || editPassword == true ? "Password" : Resolved || editPassword == false ? "NotPassword" : "Unknown";
}

/// <summary>The foreground window and the window with the keyboard focus, from Win32 (no UIA).</summary>
internal sealed record WindowFacts(string Process, string? ForegroundClass, string? FocusClass, bool FocusOnForegroundThread, bool? EditPassword)
{
    /// <summary>conhost and Windows Terminal: their selection is the console buffer's, not set through UIA here.</summary>
    internal bool IsConsole => ForegroundClass is "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS";

    internal static unsafe WindowFacts Read()
    {
        nint foreground = Native.GetForegroundWindow();
        uint thread = Native.GetWindowThreadProcessId(foreground, out uint processId);
        var info = new Native.GuiThreadInfo { Size = (uint)sizeof(Native.GuiThreadInfo) };
        nint focus = Native.GetGuiThreadInfo(thread, &info) ? info.Focus : 0;
        uint focusThread = focus != 0 ? Native.GetWindowThreadProcessId(focus, out _) : 0;
        string? focusClass = Native.ClassNameOf(focus);
        bool? editPassword = focusClass is not null && focusClass.Contains("edit", StringComparison.OrdinalIgnoreCase)
            ? (Native.GetWindowLongPtr(focus, Native.WindowLongStyle) & Native.EditStylePassword) != 0
            : null;
        return new WindowFacts(
            Measurement.ProcessName((int)processId), Native.ClassNameOf(foreground), focusClass, focusThread == thread, editPassword);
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

    internal static string Summary(IReadOnlyCollection<double> values) =>
        values.Count == 0
            ? "n=0"
            : string.Create(
                CultureInfo.InvariantCulture,
                $"p50 {Percentile(values, 0.5):F2} p95 {Percentile(values, 0.95):F2} max {values.Max():F2} ms (n={values.Count})");
}

/// <summary>The UIA reads of the spike: classification, the text before the caret, the selection.</summary>
internal static class Measurement
{
    internal static double Since(long start) => Stopwatch.GetElapsedTime(start).TotalMilliseconds;

    internal static string Hex(int hr) => hr.ToString("X8", CultureInfo.InvariantCulture);

    internal static string ProcessName(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.ProcessName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return "?";
        }
    }

    /// <summary>The element's facts, each property read once; the patterns are only asked for, then released.</summary>
    internal static ElementFacts Classify(nint automation, ElementSource source)
    {
        long start = Stopwatch.GetTimestamp();
        int hr = source(automation, out nint element);
        double elementMs = Since(start);
        if (hr < 0 || element == 0)
        {
            return new ElementFacts(hr, elementMs, 0, 0, 0, null, null, null, false, false, false, false, 0, false, false, false, false, false, -1, 1, null, null, null);
        }

        try
        {
            int failed = 0;
            start = Stopwatch.GetTimestamp();
            failed += Count(Uia.GetInt32(element, Uia.ElementProcessId, out int processId));
            failed += Count(Uia.GetInt32(element, Uia.ElementControlType, out int controlType));
            failed += Count(Uia.GetString(element, Uia.ElementClassName, out string? className));
            failed += Count(Uia.GetString(element, Uia.ElementFrameworkId, out string? frameworkId));
            failed += Count(Uia.GetString(element, Uia.ElementAutomationId, out string? automationId));
            failed += Count(Uia.GetInt32(element, Uia.ElementIsPassword, out int isPassword));
            failed += Count(Uia.GetInt32(element, Uia.ElementHasKeyboardFocus, out int hasFocus));
            failed += Count(Uia.GetInt32(element, Uia.ElementIsKeyboardFocusable, out int focusable));
            failed += Count(Uia.GetNativeWindowHandle(element, out nint window));
            failed += Count(Uia.GetRuntimeIdLength(element, out int runtimeIdLength));
            bool textPattern2 = Has(element, Uia.TextPattern2Id, ref failed);
            int supportedSelection = -1;
            failed += Count(Uia.GetCurrentPatternAs(element, Uia.TextPatternId, Uia.InterfaceTextPattern, out nint textPattern));
            if (textPattern != 0)
            {
                failed += Count(Uia.GetSupportedTextSelection(textPattern, out supportedSelection));
                Uia.Release(textPattern);
            }

            bool valuePattern = Has(element, Uia.ValuePatternId, ref failed);
            bool? readOnly = null;
            if (valuePattern)
            {
                failed += Count(Uia.GetPropertyBoolean(element, Uia.ValueIsReadOnlyPropertyId, out readOnly));
            }

            bool legacyPattern = Has(element, Uia.LegacyIAccessiblePatternId, ref failed);
            int? role = null, state = null;
            if (legacyPattern)
            {
                failed += Count(Uia.GetPropertyInt32(element, Uia.LegacyIAccessibleRolePropertyId, out role));
                failed += Count(Uia.GetPropertyInt32(element, Uia.LegacyIAccessibleStatePropertyId, out state));
            }

            return new ElementFacts(
                hr, elementMs, Since(start), processId, controlType, className, frameworkId, automationId, isPassword != 0,
                hasFocus != 0, focusable != 0, window != 0, runtimeIdLength, textPattern2, textPattern != 0, valuePattern,
                legacyPattern, state is { } s && (s & Uia.StateSystemProtected) != 0, supportedSelection, failed, role, state, readOnly);
        }
        finally
        {
            Uia.Release(element);
        }
    }

    private static int Count(int hr) => hr < 0 ? 1 : 0;

    private static bool Has(nint element, int patternId, ref int failed)
    {
        int hr = Uia.GetCurrentPattern(element, patternId, out nint pattern);
        failed += Count(hr);
        Uia.Release(pattern);
        return pattern != 0;
    }

    /// <summary>Reads the probe's length plus one characters before the caret and checks that they end with the probe.</summary>
    internal static CaretRead ReadBeforeCaret(nint automation, ElementSource source, string probe)
    {
        CaretRead read = ReadTail(automation, source, probe.Length + 1, out string? text);
        return read with { Matched = text is not null && text.EndsWith(probe, StringComparison.Ordinal) };
    }

    /// <summary>
    /// The text before the caret, at most <paramref name="length"/> characters: TextPattern2's caret range, else the
    /// first range of TextPattern's selection (degenerate at the caret when nothing is selected). The text is for the
    /// caller's in-memory comparison only.
    /// </summary>
    internal static CaretRead ReadTail(nint automation, ElementSource source, int length, out string? text)
    {
        text = null;
        nint element = 0, pattern = 0, ranges = 0, range = 0;
        double elementMs = 0, patternMs = 0, caretMs = 0;
        bool viaCaretRange = false, active = false;
        try
        {
            long start = Stopwatch.GetTimestamp();
            int hr = source(automation, out element);
            elementMs = Since(start);
            if (hr < 0 || element == 0)
            {
                return new CaretRead(hr, "element", elementMs, 0, 0, 0, false, false, false);
            }

            start = Stopwatch.GetTimestamp();
            hr = Uia.GetCurrentPatternAs(element, Uia.TextPattern2Id, Uia.InterfaceTextPattern2, out pattern);
            viaCaretRange = hr >= 0 && pattern != 0;
            if (hr >= 0 && pattern == 0)
            {
                hr = Uia.GetCurrentPatternAs(element, Uia.TextPatternId, Uia.InterfaceTextPattern, out pattern);
            }

            patternMs = Since(start);
            if (hr < 0 || pattern == 0)
            {
                return new CaretRead(hr, "pattern", elementMs, patternMs, 0, 0, false, viaCaretRange, false);
            }

            start = Stopwatch.GetTimestamp();
            if (viaCaretRange)
            {
                hr = Uia.GetCaretRange(pattern, out active, out range);
            }
            else
            {
                hr = Uia.GetSelection(pattern, out ranges);
                if (hr >= 0 && ranges != 0)
                {
                    hr = Uia.GetElement(ranges, 0, out range);
                }
            }

            caretMs = Since(start);
            if (hr < 0 || range == 0)
            {
                return new CaretRead(hr, "caret", elementMs, patternMs, caretMs, 0, false, viaCaretRange, active);
            }

            start = Stopwatch.GetTimestamp();
            hr = Uia.MoveEndpointByUnit(range, Uia.EndpointStart, Uia.UnitCharacter, -length, out _);
            if (hr >= 0)
            {
                hr = Uia.GetText(range, length, out text);
            }

            return new CaretRead(hr, hr < 0 ? "text" : "", elementMs, patternMs, caretMs, Since(start), false, viaCaretRange, active);
        }
        finally
        {
            Uia.Release(range);
            Uia.Release(ranges);
            Uia.Release(pattern);
            Uia.Release(element);
        }
    }

    /// <summary>Selects the probe through UIA: the caret range stretched back over the probe's length.</summary>
    internal static int SelectProbe(nint automation, ElementSource source, string probe, out bool coveredProbe)
    {
        coveredProbe = false;
        nint element = 0, pattern = 0, ranges = 0, range = 0;
        try
        {
            int hr = source(automation, out element);
            if (hr < 0 || element == 0)
            {
                return hr < 0 ? hr : -1;
            }

            hr = Uia.GetCurrentPatternAs(element, Uia.TextPattern2Id, Uia.InterfaceTextPattern2, out pattern);
            bool viaCaretRange = hr >= 0 && pattern != 0;
            if (hr >= 0 && pattern == 0)
            {
                hr = Uia.GetCurrentPatternAs(element, Uia.TextPatternId, Uia.InterfaceTextPattern, out pattern);
            }

            if (hr < 0 || pattern == 0)
            {
                return hr < 0 ? hr : -1;
            }

            if (viaCaretRange)
            {
                hr = Uia.GetCaretRange(pattern, out _, out range);
            }
            else
            {
                hr = Uia.GetSelection(pattern, out ranges);
                if (hr >= 0 && ranges != 0)
                {
                    hr = Uia.GetElement(ranges, 0, out range);
                }
            }

            if (hr < 0 || range == 0)
            {
                return hr < 0 ? hr : -1;
            }

            hr = Uia.MoveEndpointByUnit(range, Uia.EndpointStart, Uia.UnitCharacter, -probe.Length, out _);
            if (hr >= 0)
            {
                hr = Uia.GetText(range, probe.Length, out string? text);
                coveredProbe = text == probe;
            }

            return hr < 0 ? hr : Uia.Select(range);
        }
        finally
        {
            Uia.Release(range);
            Uia.Release(ranges);
            Uia.Release(pattern);
            Uia.Release(element);
        }
    }

    /// <summary>Reads the selection: TextPattern's ranges, the first one's text compared with the probe in memory.</summary>
    internal static SelectionRead ReadSelection(nint automation, ElementSource source, string probe)
    {
        nint element = 0, pattern = 0, ranges = 0, range = 0;
        long start = Stopwatch.GetTimestamp();
        try
        {
            int hr = source(automation, out element);
            if (hr >= 0 && element != 0)
            {
                hr = Uia.GetCurrentPatternAs(element, Uia.TextPatternId, Uia.InterfaceTextPattern, out pattern);
            }

            if (hr < 0 || pattern == 0)
            {
                return new SelectionRead(hr < 0 ? hr : -1, Since(start), -1, false, true);
            }

            hr = Uia.GetSelection(pattern, out ranges);
            if (hr < 0 || ranges == 0)
            {
                return new SelectionRead(hr < 0 ? hr : -1, Since(start), -1, false, true);
            }

            hr = Uia.GetLength(ranges, out int count);
            string? text = null;
            if (hr >= 0 && count > 0)
            {
                hr = Uia.GetElement(ranges, 0, out range);
                if (hr >= 0 && range != 0)
                {
                    hr = Uia.GetText(range, probe.Length + 8, out text);
                }
            }

            return new SelectionRead(hr, Since(start), count, text == probe, string.IsNullOrEmpty(text));
        }
        finally
        {
            Uia.Release(range);
            Uia.Release(ranges);
            Uia.Release(pattern);
            Uia.Release(element);
        }
    }
}
