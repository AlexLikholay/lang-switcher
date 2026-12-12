namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Reads a test window's Edit control once through real UI Automation before a test measures its reads (ticket 007). On
/// the CI runner the first read through a control's text path in a test process (RichEdit's own provider, UIA's Win32 Edit
/// proxy; the caret's text and the selection each) took 30–58 ms, the later ones 3–5 ms, so the first verification or
/// selection a test asked for missed the 30 ms deadline as <c>Unavailable</c> (17 of 17 verifier failures in 300 runs).
/// The tests check what is read and the time of a read on a warm path; the warm-up runs on a provider of its own, so it
/// leaves the measured provider's diagnostics untouched. The first read of a process after the product starts is noted
/// for tickets 075 and 100.
/// </summary>
internal static class UiaReadWarmUp
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>Long enough for a cold read to end; the result is not used.</summary>
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(1);

    /// <summary>Reads the text before the caret of the window's Edit control once.</summary>
    internal static void CaretText(TestWindow window) => WithReadableEdit(window, provider =>
        _ = new WindowsTextVerifier(provider).TextBeforeCaretEndsWithAsync("x", _patience).GetAwaiter().GetResult());

    /// <summary>Reads the selection of the window's Edit control once.</summary>
    internal static void Selection(TestWindow window) => WithReadableEdit(window, provider =>
        _ = new WindowsSelectionReader(provider).GetSelectionAsync(_patience).GetAwaiter().GetResult());

    private static void WithReadableEdit(TestWindow window, Action<WindowsFocusContextProvider> read)
    {
        using var provider = new WindowsFocusContextProvider(new RecordingDiagnosticsSink());
        string editId = FocusClassification.FromWindow(
            new Win32Focus(window.EditHandle, window.EditHandle, FocusWindowKind.Other, HasPasswordStyle: false, "x.exe", IsElevated: false)).Id.Value + "/";
        if (!SpinWait.SpinUntil(() => provider.Current is { CanReadText: true } current && current.Id.Value.StartsWith(editId, StringComparison.Ordinal), _timeout))
        {
            throw new TimeoutException($"The Edit control was not classified as readable for the warm-up; the current snapshot is {provider.Current}.");
        }

        read(provider);
        if (!SpinWait.SpinUntil(() => !provider.IsUiaThreadAtWork, _timeout))
        {
            throw new TimeoutException("The warm-up's read did not end.");
        }
    }
}
