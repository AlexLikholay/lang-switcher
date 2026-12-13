using System.Collections.Concurrent;
using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Reads a test window's Edit control once through real UI Automation before a test measures its reads (ticket 007). On
/// the CI runner the first read through a control's text path in a test process (RichEdit's own provider, UIA's Win32 Edit
/// proxy; the caret's text and the selection each) took 30–58 ms, the later ones 3–5 ms, so the first verification or
/// selection a test asked for missed the 30 ms deadline as <c>Unavailable</c> (17 of 17 verifier failures in 300 runs).
/// The tests check what is read and the time of a read on a warm path; the warm-up runs on a provider of its own, so it
/// leaves the measured provider's diagnostics untouched. The first read of a process after the product starts is noted
/// for tickets 075 and 100.
/// <para>
/// Ticket 008: before that, the window's Edit control is read by a client of the warm-up's own until UIA answers. The
/// first test with real UI Automation in the process (the hang test, then the first RichEdit) found the warm-up's
/// provider classifying the Edit control without capabilities in 1–3 runs of 100: the client took 201 ms to create, and
/// its reads of the focused element failed after 62–1,067 ms, past UIA's 50 ms timeouts, for longer than the 500 ms in
/// which the provider reads a focus again; a provider classifies a focus once, so no readable snapshot came.
/// </para>
/// </summary>
internal static class UiaReadWarmUp
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>Long enough for a cold read to end; the result is not used.</summary>
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(1);

    /// <summary>How long UIA is given to answer for the Edit control once: far beyond the cold reads measured.</summary>
    private static readonly TimeSpan _coldFor = TimeSpan.FromSeconds(10);

    /// <summary>The pause between two reads of a cold path, the provider's own (spike 016).</summary>
    private static readonly TimeSpan _readAgainAfter = TimeSpan.FromMilliseconds(25);

    /// <summary>Reads the text before the caret of the window's Edit control once.</summary>
    internal static void CaretText(TestWindow window) => WithReadableEdit(window, provider =>
        _ = new WindowsTextVerifier(provider).TextBeforeCaretEndsWithAsync("x", _patience).GetAwaiter().GetResult());

    /// <summary>Reads the selection of the window's Edit control once.</summary>
    internal static void Selection(TestWindow window) => WithReadableEdit(window, provider =>
        _ = new WindowsSelectionReader(provider).GetSelectionAsync(_patience).GetAwaiter().GetResult());

    private static void WithReadableEdit(TestWindow window, Action<WindowsFocusContextProvider> read)
    {
        UntilUiaAnswers(window);
        var diagnostics = new RecordingDiagnosticsSink();
        var reads = new ConcurrentQueue<string>();
        long start = Stopwatch.GetTimestamp();
        using var ping = new WindowThreadPing(window.Handle, start);
        using var provider = new WindowsFocusContextProvider(
            diagnostics, new Win32FocusReader(), () => new TimedUiaReader(reads, start), FocusTimings.Default, hookWinEvents: true);
        FocusClassificationWait.UntilReadable(
            provider, diagnostics, window, snapshot => snapshot.CanReadText, "as readable for the warm-up", reads, ping.ToString);
        read(provider);
        if (!SpinWait.SpinUntil(() => !provider.IsUiaThreadAtWork, _timeout))
        {
            throw new TimeoutException("The warm-up's read did not end.");
        }
    }

    /// <summary>
    /// Reads the focused element on an MTA thread, with a client of its own, until it is the window's Edit control, read
    /// with the keyboard focus and the text pattern; the first test of a process waits here for UIA's cold paths, the others
    /// read once.
    /// </summary>
    /// <exception cref="TimeoutException">UIA did not answer for the Edit control within 10 s; the message gives the reads.</exception>
    private static void UntilUiaAnswers(TestWindow window)
    {
        var reads = new ConcurrentQueue<string>();
        bool answered = false;
        Exception? fault = null;
        var thread = new Thread(() =>
        {
            try
            {
                long start = Stopwatch.GetTimestamp();
                using var reader = new TimedUiaReader(reads, start);
                while (Stopwatch.GetElapsedTime(start) < _coldFor)
                {
                    FocusRead focus = reader.Read();
                    if (focus is { Status: FocusReadStatus.Read, Element: { HasKeyboardFocus: true, HasTextPattern: true } }
                        && new Win32FocusReader().Read().FocusWindow == window.EditHandle)
                    {
                        answered = true;
                        return;
                    }

                    Thread.Sleep(_readAgainAfter);
                }
            }
            catch (Exception exception)
            {
                fault = exception;
            }
        })
        {
            IsBackground = true,
            Name = "UIA warm-up",
        };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();
        if (!answered)
        {
            string[] all = [.. reads];
            string shown = all.Length <= 8 ? string.Join("; ", all) : $"{string.Join("; ", all[..4])}; … {all.Length - 8} more …; {string.Join("; ", all[^4..])}";
            throw new TimeoutException($"UIA did not answer for the Edit control within {_coldFor.TotalSeconds} s{(fault is null ? string.Empty : $" ({fault.GetType().Name})")}: [{shown}]; {MachineActivity.Recent(_coldFor + TimeSpan.FromSeconds(1))}.");
        }
    }
}
