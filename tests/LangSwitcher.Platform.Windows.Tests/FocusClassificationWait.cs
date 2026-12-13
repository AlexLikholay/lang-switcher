using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Waits until a provider has classified a test window's Edit control as readable, and says, when it has not, what the
/// provider and the session looked like (ticket 007: a few runs in a hundred found no such classification within 5 s,
/// right after a test whose window hung; ticket 008 adds the provider's UIA reads, timed by <see cref="TimedUiaReader"/>).
/// Ticket 009 adds what the caller watched meanwhile (<c>more</c>: the window's thread, the process's pauses). Content-free.
/// </summary>
internal static class FocusClassificationWait
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>Waits for the Edit control's readable snapshot.</summary>
    /// <exception cref="TimeoutException">No such snapshot within 5 s; the message gives the state.</exception>
    internal static void UntilReadable(
        WindowsFocusContextProvider provider, RecordingDiagnosticsSink diagnostics, TestWindow window, Func<FocusSnapshot, bool> readable, string what, ConcurrentQueue<string> reads,
        Func<string>? more = null)
    {
        string editId = IdOf(window.EditHandle) + "/";
        if (SpinWait.SpinUntil(() => provider.Current is var current && readable(current) && current.Id.Value.StartsWith(editId, StringComparison.Ordinal), _timeout))
        {
            return;
        }

        FocusSnapshot snapshot = provider.Current;
        Win32Focus focus = new Win32FocusReader().Read();
        string Counts() => string.Join(", ", Enum.GetValues<FocusDiagnostic>().Where(e => diagnostics.CountOf(e) > 0).Select(e => $"{e} {diagnostics.CountOf(e)}"));
        throw new TimeoutException(
            $"The Edit control was not classified {what} within {_timeout.TotalSeconds} s; the current snapshot is {snapshot} "
            + $"(the test window: {snapshot.Id.Value.StartsWith(IdOf(window.Handle), StringComparison.Ordinal)}, its Edit control: {snapshot.Id.Value.StartsWith(editId, StringComparison.Ordinal)}). "
            + $"Foreground is the test window: {focus.ForegroundWindow == window.Handle}, focus in its Edit control: {focus.FocusWindow == window.EditHandle}; "
            + $"UIA thread at work: {provider.IsUiaThreadAtWork}; focus diagnostics: [{Counts()}]; "
            + $"classifications: [{string.Join(", ", diagnostics.DurationsOf(FocusMetric.Classification).Select(took => $"{took.TotalMilliseconds:F1} ms"))}]; "
            + $"UIA reads (from the provider's creation): [{string.Join("; ", reads)}]{(more is null ? string.Empty : $"; {more()}")}; {MachineActivity.Recent(TimeSpan.FromSeconds(10))}.");
    }

    private static string IdOf(nint window) =>
        FocusClassification.FromWindow(new Win32Focus(window, window, FocusWindowKind.Other, HasPasswordStyle: false, "x.exe", IsElevated: false)).Id.Value;
}
