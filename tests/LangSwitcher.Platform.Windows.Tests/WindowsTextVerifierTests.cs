using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The text verifier against test windows through real UI Automation (ticket 071): an Edit control (read through UIA's
/// Win32 proxy) and a RichEdit control (its own provider) confirm the token before the caret, mismatch once the
/// application changed the text, and a window whose thread hangs is <c>Unavailable</c> within the verifier's deadline.
/// The windows take the foreground: run in an unlocked session and keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsTextVerifierTests(ITestOutputHelper output)
{
    private const string Token = "ghbdtn";

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>The engine's verification budget (ARCHITECTURE §11.2).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(30);

    /// <summary>How late after the deadline the answer may come (ticket 071's acceptance criterion).</summary>
    private static readonly TimeSpan _tolerance = TimeSpan.FromMilliseconds(5);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheTokenBeforeTheCaret_IsOk_AndOnceTheApplicationChangedIt_AMismatch(bool richEdit)
    {
        TestEdit edit = richEdit ? TestEdit.RichEdit : TestEdit.SingleLine;
        using TestWindow window = TestWindow.Open(edit);
        window.SetEditText("x " + Token);
        using var test = new VerifierUnderTest(window);

        (VerifyResult matching, TimeSpan tookMatching) = await test.VerifyTimed(Token);
        window.SetEditText("x ghbdtm");
        (VerifyResult changed, TimeSpan tookChanged) = await test.VerifyTimed(Token);
        window.SetEditText(Token + " x");
        (VerifyResult followedByMore, _) = await test.VerifyTimed(Token);

        output.WriteLine($"{edit}: {matching} in {tookMatching.TotalMilliseconds:F2} ms, then {changed} in {tookChanged.TotalMilliseconds:F2} ms.");
        Assert.Equal(VerifyResult.Ok, matching);
        Assert.Equal(VerifyResult.Mismatch, changed);
        Assert.Equal(VerifyResult.Mismatch, followedByMore);
        AssertOnTime(tookMatching, _deadline);
        AssertOnTime(tookChanged, _deadline);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CyrillicText_IsReadExactly(bool richEdit)
    {
        TestEdit edit = richEdit ? TestEdit.RichEdit : TestEdit.SingleLine;
        using TestWindow window = TestWindow.Open(edit);
        window.SetEditText("привет руддщ");
        using var test = new VerifierUnderTest(window);

        Assert.Equal(VerifyResult.Ok, await test.Verifier.TextBeforeCaretEndsWithAsync("руддщ", _deadline));
        Assert.Equal(VerifyResult.Ok, await test.Verifier.TextBeforeCaretEndsWithAsync("привет руддщ", _deadline));
        Assert.Equal(VerifyResult.Mismatch, await test.Verifier.TextBeforeCaretEndsWithAsync("руддш", _deadline));
    }

    /// <summary>
    /// The window's thread hangs after its Edit control was classified: the read through UIA's Win32 proxy gets no
    /// answer, so the verification is <c>Unavailable</c> at the verifier's deadline (30 ms + 5 ms, ticket 071), and the
    /// next one at once while UIA's own 50 ms timeout has not ended the call (ADR-0032).
    /// </summary>
    [Fact]
    public async Task AWindowThatHangs_IsUnavailable_AtTheDeadline_AndAtOnceWhileTheCallLasts()
    {
        using TestWindow window = TestWindow.Open(TestEdit.SingleLine);
        window.SetEditText("x " + Token);
        using var test = new VerifierUnderTest(window);
        window.Hang(TimeSpan.FromSeconds(2));

        (VerifyResult result, TimeSpan took) = await test.VerifyTimed(Token);
        (VerifyResult whileBusy, TimeSpan tookWhileBusy) = await test.VerifyTimed(Token);

        output.WriteLine(
            $"Unavailable after {took.TotalMilliseconds:F2} ms; while the call lasted, {whileBusy} after {tookWhileBusy.TotalMilliseconds:F3} ms. "
            + $"Busy {test.Diagnostics.CountOf(VerificationDiagnostic.Busy)}, deadlines {test.Diagnostics.CountOf(VerificationDiagnostic.DeadlinePassed)}.");
        Assert.Equal(VerifyResult.Unavailable, result);
        Assert.Equal(VerifyResult.Unavailable, whileBusy);
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.DeadlinePassed));
        AssertOnTime(took, _deadline + _tolerance);
        AssertOnTime(tookWhileBusy, TimeSpan.FromMilliseconds(2));
    }

    [Fact]
    public async Task AWindowWithoutUiaSupport_IsUnavailable()
    {
        using TestWindow window = TestWindow.Open();
        var diagnostics = new RecordingDiagnosticsSink();
        using var provider = new WindowsFocusContextProvider(diagnostics);
        Assert.True(
            SpinWait.SpinUntil(() => provider.Current.Id.Value.StartsWith(WindowIdOf(window.Handle).Value + "/", StringComparison.Ordinal), _timeout),
            $"The window's element was not classified; the current snapshot is {provider.Current}.");

        Assert.Equal(VerifyResult.Unavailable, await new WindowsTextVerifier(provider).TextBeforeCaretEndsWithAsync(Token, _deadline));
        Assert.Equal(1, diagnostics.CountOf(VerificationDiagnostic.NotReadable));
    }

    private static FocusContextId WindowIdOf(nint window) =>
        FocusClassification.FromWindow(new Win32Focus(window, window, FocusWindowKind.Other, HasPasswordStyle: false, "x.exe", IsElevated: false)).Id;

    private static bool OnTheCiRunner => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    /// <summary>Asserts a time bound on a machine of its own and reports it on the CI runner (RISKS R22).</summary>
    private void AssertOnTime(TimeSpan took, TimeSpan latest)
    {
        if (OnTheCiRunner)
        {
            output.WriteLine($"At most {latest.TotalMilliseconds} ms: {(took <= latest ? "met" : "missed")}; reported, not asserted, on the CI runner (RISKS R22).");
        }
        else
        {
            Assert.True(took <= latest, $"Took {took.TotalMilliseconds:F1} ms, more than {latest.TotalMilliseconds} ms.");
        }
    }

    /// <summary>The product's provider and verifier, once the window's Edit control is classified as readable.</summary>
    private sealed class VerifierUnderTest : IDisposable
    {
        internal VerifierUnderTest(TestWindow window)
        {
            Provider = new WindowsFocusContextProvider(Diagnostics);
            Verifier = new WindowsTextVerifier(Provider);
            string editId = WindowIdOf(window.EditHandle).Value + "/";
            if (!SpinWait.SpinUntil(() => Provider.Current is { CanReadText: true } current && current.Id.Value.StartsWith(editId, StringComparison.Ordinal), _timeout))
            {
                string current = Provider.Current.ToString();
                Provider.Dispose();
                throw new TimeoutException($"The Edit control was not classified as readable; the current snapshot is {current}.");
            }
        }

        internal RecordingDiagnosticsSink Diagnostics { get; } = new();

        internal WindowsFocusContextProvider Provider { get; }

        internal WindowsTextVerifier Verifier { get; }

        internal async Task<(VerifyResult Result, TimeSpan Took)> VerifyTimed(string expected)
        {
            long start = Stopwatch.GetTimestamp();
            VerifyResult result = await Verifier.TextBeforeCaretEndsWithAsync(expected, _deadline);
            return (result, Stopwatch.GetElapsedTime(start));
        }

        public void Dispose() => Provider.Dispose();
    }
}
