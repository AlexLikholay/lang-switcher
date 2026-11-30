using System.Diagnostics;
using System.Globalization;

namespace UiaSpike;

/// <summary>How a field is measured.</summary>
/// <param name="Mode">measure, selftest.</param>
/// <param name="Probe">The token typed and looked for before the caret: Latin and Cyrillic, no space (Word's AutoCorrect acts on a boundary).</param>
/// <param name="Reads">Timed reads per field (the ticket asks for 50 or more).</param>
/// <param name="PauseMs">Pause between reads, so that they are not one burst.</param>
/// <param name="CanType">Whether the probe may be typed (the focused field) or must already be there (a window of the self-test).</param>
/// <param name="EchoRuns">Single keys typed after the probe, one at a time, to time how soon UIA shows them (0: none).</param>
internal sealed record MeasureOptions(string Mode, string Probe, int Reads, int PauseMs, bool CanType, int EchoRuns);

/// <summary>What one measurement of a field found, written as a JSON line. Flags, counts and durations only (ADR-0011).</summary>
internal sealed class FieldResult
{
    public int Index { get; set; }
    public string Mode { get; set; } = "";
    public string Time { get; set; } = "";
    public string Process { get; set; } = "";
    public bool FirstContact { get; set; }
    public string? ForegroundClass { get; set; }
    public string? FocusClass { get; set; }
    public bool? FocusOnForegroundThread { get; set; }
    public bool? EditPassword { get; set; }
    public string? FirstControlType { get; set; }
    public bool? FirstIsPassword { get; set; }
    public bool? FirstHasKeyboardFocus { get; set; }
    public string? FirstPasswordStatus { get; set; }
    public double? ChangedAfterMs { get; set; }
    public string ElementResult { get; set; } = "";
    public double ElementMs { get; set; }
    public double PropertiesMs { get; set; }
    public string ElementProcess { get; set; } = "";
    public string ControlType { get; set; } = "";
    public string? ClassName { get; set; }
    public string? FrameworkId { get; set; }
    public string? AutomationId { get; set; }
    public bool IsPassword { get; set; }
    public bool HasKeyboardFocus { get; set; }
    public bool IsKeyboardFocusable { get; set; }
    public bool HasWindow { get; set; }
    public int RuntimeIdLength { get; set; }
    public bool TextPattern2 { get; set; }
    public bool TextPattern { get; set; }
    public bool ValuePattern { get; set; }
    public bool LegacyPattern { get; set; }
    public bool LegacyProtected { get; set; }
    public int SupportedTextSelection { get; set; }
    public string? LegacyRole { get; set; }
    public string? LegacyState { get; set; }
    public bool? ValueIsReadOnly { get; set; }
    public int FailedPropertyCalls { get; set; }
    public bool Resolved { get; set; }
    public string PasswordStatus { get; set; } = "";
    public string CaretPath { get; set; } = "none";
    public bool? CaretActive { get; set; }
    public double? FirstReadMs { get; set; }
    public string? FirstRead { get; set; }
    public bool Typed { get; set; }
    public double? EchoMs { get; set; }
    public bool ProbePresent { get; set; }
    public int Reads { get; set; }
    public int ReadsSucceeded { get; set; }
    public int ReadsMatched { get; set; }
    public int Timeouts { get; set; }
    public int OtherErrors { get; set; }
    public string? ReadFailures { get; set; }
    public int ReadsOverBudget { get; set; }
    public int FromElementOverBudget { get; set; }
    public double? TotalP50 { get; set; }
    public double? TotalP95 { get; set; }
    public double? TotalMax { get; set; }
    public double? FromElementP50 { get; set; }
    public double? FromElementP95 { get; set; }
    public double? ElementP50 { get; set; }
    public double? PatternP50 { get; set; }
    public double? CaretP50 { get; set; }
    public double? TextP50 { get; set; }
    public double? FailedMaxMs { get; set; }
    public int EchoRuns { get; set; }
    public int EchoMissed { get; set; }
    public bool EchoStopped { get; set; }
    public double? EchoAppearP50 { get; set; }
    public double? EchoAppearP95 { get; set; }
    public double? EchoAppearMax { get; set; }
    public double? EchoRemoveP50 { get; set; }
    public double? EchoRemoveP95 { get; set; }
    public string Selection { get; set; } = "n/a";
    public int SelectionReads { get; set; }
    public int SelectionMatched { get; set; }
    public int? SelectionRanges { get; set; }
    public double? SelectionP50 { get; set; }
    public double? SelectionP95 { get; set; }
    public double? SelectionMax { get; set; }
    public string Cleanup { get; set; } = "n/a";
}

/// <summary>Injected keys: the probe as Unicode characters, Backspaces to remove it. Never Enter.</summary>
internal static unsafe class Keyboard
{
    private static readonly int[] _modifiers = [0x10, 0x11, 0x12, 0x5B, 0x5C]; // Shift, Ctrl, Alt, left and right Win

    /// <summary>Waits until no modifier is down, so that injected characters do not become shortcuts.</summary>
    internal static bool WaitForModifiersUp(int timeoutMs)
    {
        long start = Stopwatch.GetTimestamp();
        while (Measurement.Since(start) < timeoutMs)
        {
            if (_modifiers.All(key => (Native.GetAsyncKeyState(key) & 0x8000) == 0))
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }

    internal static uint Type(string text)
    {
        var inputs = new Native.Input[text.Length * 2];
        for (int i = 0; i < text.Length; i++)
        {
            inputs[2 * i] = Key(0, text[i], Native.KeyEventUnicode);
            inputs[(2 * i) + 1] = Key(0, text[i], Native.KeyEventUnicode | Native.KeyEventKeyUp);
        }

        return Send(inputs);
    }

    internal static uint Backspaces(int count)
    {
        var inputs = new Native.Input[count * 2];
        for (int i = 0; i < count; i++)
        {
            inputs[2 * i] = Key(Native.VirtualKeyBack, Native.ScanCodeBack, 0);
            inputs[(2 * i) + 1] = Key(Native.VirtualKeyBack, Native.ScanCodeBack, Native.KeyEventKeyUp);
        }

        return Send(inputs);
    }

    private static Native.Input Key(ushort virtualKey, ushort scanCode, uint flags) => new()
    {
        Type = Native.InputKeyboard,
        Keyboard = new Native.KeyboardInput { VirtualKey = virtualKey, ScanCode = scanCode, Flags = flags },
    };

    private static uint Send(Native.Input[] inputs)
    {
        fixed (Native.Input* first = inputs)
        {
            return Native.SendInput((uint)inputs.Length, first, sizeof(Native.Input));
        }
    }
}

/// <summary>
/// One measurement of a field: classify the element; in a field that is no password field, type the probe unless it
/// is there, read the text before the caret N times, select the probe through UIA and read the selection N times,
/// then remove the probe.
/// </summary>
internal static class FieldMeasurement
{
    internal static FieldResult Measure(nint automation, ElementSource source, WindowFacts? window, MeasureOptions options, int index, bool firstContact)
    {
        var result = new FieldResult
        {
            Index = index,
            Mode = options.Mode,
            Time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            Process = window?.Process ?? "",
            FirstContact = firstContact,
            ForegroundClass = window?.ForegroundClass,
            FocusClass = window?.FocusClass,
            FocusOnForegroundThread = window?.FocusOnForegroundThread,
            EditPassword = window?.EditPassword,
        };

        // The first answer, then the focused element asked for again for 1 s: a first contact (a browser that turns its
        // accessibility on when a client first asks) can answer with a container before it knows the focused field.
        ElementFacts first = Measurement.Classify(automation, source);
        ElementFacts facts = first;
        result.ElementResult = first.Hr < 0 ? Measurement.Hex(first.Hr) : "ok";
        result.ElementMs = Round(first.ElementMs);
        result.PropertiesMs = Round(first.PropertiesMs);
        if (first.Hr < 0)
        {
            result.PasswordStatus = "Unknown";
            return result;
        }

        result.FirstControlType = ControlTypeName(first.ControlType);
        result.FirstIsPassword = first.IsPassword;
        result.FirstHasKeyboardFocus = first.HasKeyboardFocus;
        result.FirstPasswordStatus = first.PasswordStatus(window?.EditPassword);
        long settling = Stopwatch.GetTimestamp();
        while (Measurement.Since(settling) < 1000)
        {
            Thread.Sleep(50);
            ElementFacts again = Measurement.Classify(automation, source);
            if (again.Hr < 0)
            {
                continue;
            }

            if (result.ChangedAfterMs is null && again.Signature != first.Signature)
            {
                result.ChangedAfterMs = Round(Measurement.Since(settling));
            }

            facts = again;
        }

        result.ElementProcess = Measurement.ProcessName(facts.ProcessId);
        result.ControlType = ControlTypeName(facts.ControlType);
        result.ClassName = facts.ClassName;
        result.FrameworkId = facts.FrameworkId;
        result.AutomationId = facts.AutomationId;
        result.IsPassword = facts.IsPassword;
        result.HasKeyboardFocus = facts.HasKeyboardFocus;
        result.IsKeyboardFocusable = facts.IsKeyboardFocusable;
        result.HasWindow = facts.HasWindow;
        result.RuntimeIdLength = facts.RuntimeIdLength;
        result.TextPattern2 = facts.TextPattern2;
        result.TextPattern = facts.TextPattern;
        result.ValuePattern = facts.ValuePattern;
        result.LegacyPattern = facts.LegacyPattern;
        result.LegacyProtected = facts.LegacyProtected;
        result.SupportedTextSelection = facts.SupportedTextSelection;
        result.LegacyRole = facts.LegacyRole is { } role ? $"0x{role:X2}" : null;
        result.LegacyState = facts.LegacyState is { } state ? $"0x{state:X8}" : null;
        result.ValueIsReadOnly = facts.ValueIsReadOnly;
        result.FailedPropertyCalls = facts.FailedCalls;
        result.Resolved = facts.Resolved;
        result.PasswordStatus = facts.PasswordStatus(window?.EditPassword);

        // Nothing is typed into or read from a password field; without a text pattern there is nothing to verify with.
        if (result.PasswordStatus == "Password" || (!facts.TextPattern && !facts.TextPattern2))
        {
            return result;
        }

        string probe = options.Probe;
        CaretRead firstRead = Measurement.ReadBeforeCaret(automation, source, probe);
        result.CaretPath = firstRead.ViaCaretRange ? "TextPattern2.GetCaretRange" : "TextPattern.GetSelection";
        result.FirstReadMs = Round(firstRead.TotalMs);
        result.FirstRead = firstRead.Succeeded
            ? firstRead.Matched ? "probe already there" : "ok"
            : $"{firstRead.FailedStep} {Measurement.Hex(firstRead.Hr)}";
        bool present = firstRead.Matched;
        if (!present && options.CanType)
        {
            _ = Keyboard.Type(probe);
            result.Typed = true;
            long typed = Stopwatch.GetTimestamp();
            while (Measurement.Since(typed) < 2000)
            {
                Thread.Sleep(25);
                if (Measurement.ReadBeforeCaret(automation, source, probe).Matched)
                {
                    present = true;
                    result.EchoMs = Round(Measurement.Since(typed));
                    break;
                }
            }
        }

        result.ProbePresent = present;
        var reads = new List<CaretRead>(options.Reads);
        for (int i = 0; i < options.Reads; i++)
        {
            reads.Add(Measurement.ReadBeforeCaret(automation, source, probe));
            Thread.Sleep(options.PauseMs);
        }

        Summarize(result, reads);
        if (present && options.EchoRuns > 0)
        {
            MeasureEcho(automation, source, options, result);
        }

        if (present && !result.EchoStopped)
        {
            MeasureSelection(automation, source, window, options, result);
        }

        if (result.Typed && present)
        {
            result.Cleanup = Cleanup(automation, source, probe);
        }

        return result;
    }

    private static void Summarize(FieldResult result, List<CaretRead> reads)
    {
        List<CaretRead> succeeded = [.. reads.Where(read => read.Succeeded)];
        result.Reads = reads.Count;
        result.ReadsSucceeded = succeeded.Count;
        result.ReadsMatched = reads.Count(read => read.Matched);
        result.Timeouts = reads.Count(read => read.Hr == Uia.ErrorTimeout);
        result.OtherErrors = reads.Count(read => !read.Succeeded && read.Hr != Uia.ErrorTimeout);
        string failures = string.Join(
            "; ",
            reads.Where(read => !read.Succeeded).GroupBy(read => $"{read.FailedStep} 0x{Measurement.Hex(read.Hr)}").Select(group => $"{group.Key} x{group.Count()}"));
        result.ReadFailures = failures.Length > 0 ? failures : null;
        result.ReadsOverBudget = succeeded.Count(read => read.TotalMs > Spike.BudgetMs);
        result.FromElementOverBudget = succeeded.Count(read => read.FromElementMs > Spike.BudgetMs);
        result.CaretActive = succeeded.Count > 0 && succeeded[^1].ViaCaretRange ? succeeded[^1].CaretActive : null;
        double[] totals = [.. succeeded.Select(read => read.TotalMs)];
        double[] fromElement = [.. succeeded.Select(read => read.FromElementMs)];
        result.TotalP50 = Round(Stats.Percentile(totals, 0.5));
        result.TotalP95 = Round(Stats.Percentile(totals, 0.95));
        result.TotalMax = totals.Length > 0 ? Round(totals.Max()) : null;
        result.FromElementP50 = Round(Stats.Percentile(fromElement, 0.5));
        result.FromElementP95 = Round(Stats.Percentile(fromElement, 0.95));
        result.ElementP50 = Round(Stats.Percentile([.. succeeded.Select(read => read.ElementMs)], 0.5));
        result.PatternP50 = Round(Stats.Percentile([.. succeeded.Select(read => read.PatternMs)], 0.5));
        result.CaretP50 = Round(Stats.Percentile([.. succeeded.Select(read => read.CaretMs)], 0.5));
        result.TextP50 = Round(Stats.Percentile([.. succeeded.Select(read => read.TextMs)], 0.5));
        double[] failed = [.. reads.Where(read => !read.Succeeded).Select(read => read.TotalMs)];
        result.FailedMaxMs = failed.Length > 0 ? Round(failed.Max()) : null;
    }

    /// <summary>
    /// The last key before a boundary, as the verifier meets it: one character typed after the probe, read back to back
    /// until UIA shows it, then removed and read until it is gone. Stops if the field does not come back to the probe.
    /// </summary>
    private static void MeasureEcho(nint automation, ElementSource source, MeasureOptions options, FieldResult result)
    {
        const string Key = "x";
        var appear = new List<double>(options.EchoRuns);
        var remove = new List<double>(options.EchoRuns);
        for (int i = 0; i < options.EchoRuns; i++)
        {
            _ = Keyboard.Type(Key);
            double? shown = WaitForTail(automation, source, options.Probe + Key, 500);
            _ = Keyboard.Backspaces(1);
            double? gone = WaitForTail(automation, source, options.Probe, 500);
            result.EchoRuns++;
            if (shown is { } s)
            {
                appear.Add(s);
            }
            else
            {
                result.EchoMissed++;
            }

            if (gone is not { } g)
            {
                result.EchoStopped = true;
                break;
            }

            remove.Add(g);
            Thread.Sleep(150);
        }

        result.EchoAppearP50 = Round(Stats.Percentile(appear, 0.5));
        result.EchoAppearP95 = Round(Stats.Percentile(appear, 0.95));
        result.EchoAppearMax = appear.Count > 0 ? Round(appear.Max()) : null;
        result.EchoRemoveP50 = Round(Stats.Percentile(remove, 0.5));
        result.EchoRemoveP95 = Round(Stats.Percentile(remove, 0.95));
    }

    /// <summary>Reads back to back until the text before the caret ends with <paramref name="tail"/>; the time it took, or null.</summary>
    private static double? WaitForTail(nint automation, ElementSource source, string tail, int timeoutMs)
    {
        long start = Stopwatch.GetTimestamp();
        while (Measurement.Since(start) < timeoutMs)
        {
            _ = Measurement.ReadTail(automation, source, tail.Length + 1, out string? text);
            if (text is not null && text.EndsWith(tail, StringComparison.Ordinal))
            {
                return Measurement.Since(start);
            }
        }

        return null;
    }

    private static void MeasureSelection(nint automation, ElementSource source, WindowFacts? window, MeasureOptions options, FieldResult result)
    {
        if (window?.IsConsole == true)
        {
            // A console's selection is its buffer's (mouse or mark mode), not the input line's: only whether it can be read.
            SelectionRead read = Measurement.ReadSelection(automation, source, options.Probe);
            result.Selection = read.Hr < 0 ? $"console, read failed {Measurement.Hex(read.Hr)}" : "console, not set";
            result.SelectionRanges = read.Ranges;
            return;
        }

        int hr = Measurement.SelectProbe(automation, source, options.Probe, out bool covered);
        result.Selection = hr < 0 ? $"select failed {Measurement.Hex(hr)}" : covered ? "selected" : "selected a range that was not the probe";
        Thread.Sleep(150);
        var reads = new List<SelectionRead>(options.Reads);
        for (int i = 0; i < options.Reads; i++)
        {
            reads.Add(Measurement.ReadSelection(automation, source, options.Probe));
            Thread.Sleep(options.PauseMs);
        }

        double[] times = [.. reads.Where(read => read.Hr >= 0).Select(read => read.TotalMs)];
        result.SelectionReads = reads.Count;
        result.SelectionMatched = reads.Count(read => read.Matched);
        result.SelectionRanges = reads.Count > 0 ? reads[^1].Ranges : null;
        result.SelectionP50 = Round(Stats.Percentile(times, 0.5));
        result.SelectionP95 = Round(Stats.Percentile(times, 0.95));
        result.SelectionMax = times.Length > 0 ? Round(times.Max()) : null;
    }

    /// <summary>
    /// Removes the probe: one Backspace when the selection is exactly the probe, as many as its length when nothing is
    /// selected, nothing when something else is selected; then once more for what is left of it (a Backspace that did
    /// not take the whole selection).
    /// </summary>
    private static string Cleanup(nint automation, ElementSource source, string probe)
    {
        SelectionRead selection = Measurement.ReadSelection(automation, source, probe);
        if (!selection.Matched && selection.Ranges > 0 && !selection.Empty)
        {
            return "skipped: something else is selected";
        }

        _ = Keyboard.Backspaces(selection.Matched ? 1 : probe.Length);
        Thread.Sleep(300);
        int left = LeftOfProbe(automation, source, probe);
        if (left > 0)
        {
            _ = Keyboard.Backspaces(left);
            Thread.Sleep(300);
            left = LeftOfProbe(automation, source, probe);
        }

        return left == 0 ? "ok" : $"{left} characters of the probe left";
    }

    /// <summary>How many leading characters of the probe (2 or more) end the text before the caret; compared in memory.</summary>
    private static int LeftOfProbe(nint automation, ElementSource source, string probe)
    {
        CaretRead read = Measurement.ReadTail(automation, source, probe.Length + 1, out string? text);
        if (!read.Succeeded || text is null)
        {
            return 0;
        }

        for (int length = probe.Length; length >= 2; length--)
        {
            if (text.EndsWith(probe.AsSpan(0, length), StringComparison.Ordinal))
            {
                return length;
            }
        }

        return 0;
    }

    private static double Round(double value) => Math.Round(value, 3);

    private static double? Round(double? value) => value is { } v ? Math.Round(v, 3) : null;

    internal static string ControlTypeName(int id) => id switch
    {
        50000 => "Button",
        50003 => "ComboBox",
        50004 => "Edit",
        50007 => "ListItem",
        50008 => "List",
        50011 => "MenuItem",
        50019 => "TabItem",
        50020 => "Text",
        50021 => "ToolBar",
        50024 => "TreeItem",
        50025 => "Custom",
        50026 => "Group",
        50029 => "DataItem",
        50030 => "Document",
        50032 => "Window",
        50033 => "Pane",
        _ => id.ToString(CultureInfo.InvariantCulture),
    };
}
