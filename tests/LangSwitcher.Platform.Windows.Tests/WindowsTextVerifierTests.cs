using System.Collections.Concurrent;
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
        _ = await test.VerifyTimed(Token);

        output.WriteLine($"{edit}: {matching} in {tookMatching.TotalMilliseconds:F2} ms, then {changed} in {tookChanged.TotalMilliseconds:F2} ms.");
        test.AssertResults(VerifyResult.Ok, VerifyResult.Mismatch, VerifyResult.Mismatch);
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

        _ = await test.VerifyTimed("руддщ");
        _ = await test.VerifyTimed("привет руддщ");
        _ = await test.VerifyTimed("руддш");

        test.AssertResults(VerifyResult.Ok, VerifyResult.Ok, VerifyResult.Mismatch);
    }

    /// <summary>ADR-0043: the token alone in the control, after a Space, and joined to a letter.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AToken_StandsAlone_AtTheStartAndAfterASpace_ButNotAfterALetter(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.RichEdit : TestEdit.SingleLine);
        window.SetEditText(Token);
        using var test = new VerifierUnderTest(window);

        _ = await test.VerifyTimed(Token, CaretTextRule.StandsAlone);
        window.SetEditText("x " + Token);
        _ = await test.VerifyTimed(Token, CaretTextRule.StandsAlone);
        window.SetEditText("x" + Token);
        _ = await test.VerifyTimed(Token, CaretTextRule.StandsAlone);

        test.AssertResults(VerifyResult.Ok, VerifyResult.Ok, VerifyResult.Mismatch);
    }

    /// <summary>The first word of a line stands alone too: a line break of two characters hides none of the word's (ticket 120).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATokenAfterALineBreak_StandsAlone(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.MultiLineRichEdit : TestEdit.MultiLine);
        window.SetEditText("x\r\n" + Token);
        using var test = new VerifierUnderTest(window);

        _ = await test.VerifyTimed(Token, CaretTextRule.StandsAlone);
        window.SetEditText("x\r\n\r\n" + Token);
        _ = await test.VerifyTimed(Token, CaretTextRule.StandsAlone);
        window.SetEditText("x\r\ny" + Token);
        _ = await test.VerifyTimed(Token, CaretTextRule.StandsAlone);

        test.AssertResults(VerifyResult.Ok, VerifyResult.Ok, VerifyResult.Mismatch);
    }

    /// <summary>ADR-0064: one read tells whether the token starts the text, a line of it, or neither.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheStartOfTheText_AndOfALine_AreToldApart(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.MultiLineRichEdit : TestEdit.MultiLine);
        window.SetEditText(Token);
        using var test = new VerifierUnderTest(window);

        await test.PlaceTimed(Token);
        window.SetEditText(" " + Token);
        await test.PlaceTimed(Token);
        window.SetEditText("x\r\n" + Token);
        await test.PlaceTimed(Token);
        window.SetEditText("x\r\n " + Token);
        await test.PlaceTimed(Token);

        test.AssertResults(TextPlace.TextStart, TextPlace.Elsewhere, TextPlace.LineStart, TextPlace.Elsewhere);
    }

    /// <summary>
    /// ADR-0065: the calls that leave out what lies before a field, on real controls. A test window has no page around its field, so
    /// the two ranges compared are the field's text and the caret; Slack and Teams are the manual round's.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFieldsOwnText_IsReadFromItsStart_AndItsStartCompared(bool richEdit)
    {
        using TestWindow window = TestWindow.Open(richEdit ? TestEdit.RichEdit : TestEdit.SingleLine);
        window.SetEditText("x " + Token);
        UiaReadWarmUp.CaretText(window);
        string outcome = "the thread did not end";
        var thread = new Thread(() => outcome = CompareWithTheField()) { IsBackground = true, Name = "UIA ranges" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        Assert.True(thread.Join(_timeout), "The UIA calls did not end within 5 s.");

        Assert.Equal("caret before field: False; field before caret: True; from the field's start: the whole text", outcome);
    }

    private static string CompareWithTheField()
    {
        nint automation = 0;
        nint element = 0;
        nint pattern = 0;
        nint caret = 0;
        nint field = 0;
        try
        {
            int hr = Uia.Create(out automation);
            hr = hr < 0 ? hr : Uia.GetFocusedElement(automation, out element);
            hr = hr < 0 ? hr : Uia.GetTextPattern2(element, out pattern);
            hr = hr < 0 ? hr : Uia.GetCaretRange(pattern, out caret);
            hr = hr < 0 ? hr : Uia.GetDocumentRange(pattern, out field);
            bool caretBefore = false;
            bool fieldBefore = false;
            string text = string.Empty;
            hr = hr < 0 ? hr : Uia.StartsBefore(caret, field, out caretBefore);
            hr = hr < 0 ? hr : Uia.StartsBefore(field, caret, out fieldBefore);
            hr = hr < 0 ? hr : Uia.MoveStartToStartOf(caret, field);
            hr = hr < 0 ? hr : Uia.GetText(caret, 100, out text);
            return hr < 0
                ? $"a call failed with 0x{hr:X8} (element {element != 0}, pattern {pattern != 0}, caret {caret != 0}, field {field != 0})"
                : $"caret before field: {caretBefore}; field before caret: {fieldBefore}; from the field's start: {(text == "x " + Token ? "the whole text" : $"{text.Length} characters")}";
        }
        finally
        {
            Uia.Release(field);
            Uia.Release(caret);
            Uia.Release(pattern);
            Uia.Release(element);
            Uia.Release(automation);
        }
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

    /// <summary>
    /// The product's provider and verifier, once the window's Edit control is classified as readable. It keeps, for the
    /// failure message (ticket 007), each verification's result, time and whether the provider's UIA thread was at work
    /// when it was asked, and when each snapshot was published, all content-free.
    /// </summary>
    private sealed class VerifierUnderTest : IDisposable
    {
        private readonly long _start = Stopwatch.GetTimestamp();
        private readonly ConcurrentQueue<string> _published = new();
        private readonly ConcurrentQueue<(Enum Result, TimeSpan Took, double AskedAtMs, bool UiaThreadAtWork)> _verifications = new();
        private readonly ConcurrentQueue<string> _reads = new();
        private readonly string _editId;
        private readonly double _readableAtMs;

        /// <summary>Whether the window's thread answered meanwhile, and what paused the process (ticket 009).</summary>
        private readonly WindowThreadPing _ping;
        private readonly ProcessPauses _pauses = new();

        internal VerifierUnderTest(TestWindow window)
        {
            _ping = new WindowThreadPing(window.Handle, _start);
            UiaReadWarmUp.CaretText(window);
            Provider = new WindowsFocusContextProvider(
                Diagnostics, new Win32FocusReader(), () => new TimedUiaReader(_reads, _start), FocusTimings.Default, hookWinEvents: true);
            _editId = WindowIdOf(window.EditHandle).Value + "/";
            Provider.Changed += (_, snapshot) => _published.Enqueue(
                $"{SinceStartMs():F1} ms: {(snapshot.Id.Value.StartsWith(_editId, StringComparison.Ordinal) ? "the Edit control" : "another element")}, readable: {snapshot.CanReadText}");
            Verifier = new WindowsTextVerifier(Provider);
            try
            {
                FocusClassificationWait.UntilReadable(
                    Provider, Diagnostics, window, snapshot => snapshot.CanReadText, "as readable", _reads, () => $"{_ping}; process pauses {_pauses}");
            }
            catch
            {
                Provider.Dispose();
                _ping.Dispose();
                _pauses.Dispose();
                throw;
            }

            _readableAtMs = SinceStartMs();
        }

        internal RecordingDiagnosticsSink Diagnostics { get; } = new();

        internal WindowsFocusContextProvider Provider { get; }

        internal WindowsTextVerifier Verifier { get; }

        internal async Task<(VerifyResult Result, TimeSpan Took)> VerifyTimed(string expected, CaretTextRule rule = CaretTextRule.EndsWith)
        {
            double askedAtMs = SinceStartMs();
            bool atWork = Provider.IsUiaThreadAtWork;
            long start = Stopwatch.GetTimestamp();
            VerifyResult result = await (rule switch
            {
                CaretTextRule.StandsAlone => Verifier.WordBeforeCaretIsAsync(expected, _deadline),
                _ => Verifier.TextBeforeCaretEndsWithAsync(expected, _deadline),
            });
            TimeSpan took = Stopwatch.GetElapsedTime(start);
            _verifications.Enqueue((result, took, askedAtMs, atWork));
            return (result, took);
        }

        /// <summary>Asks where the text starts (ADR-0064) and keeps the answer among the verifications.</summary>
        internal async Task PlaceTimed(string expected)
        {
            double askedAtMs = SinceStartMs();
            bool atWork = Provider.IsUiaThreadAtWork;
            long start = Stopwatch.GetTimestamp();
            TextPlace place = await Verifier.PlaceBeforeCaretAsync(expected, _deadline);
            _verifications.Enqueue((place, Stopwatch.GetElapsedTime(start), askedAtMs, atWork));
        }

        /// <summary>Asserts the results of the verifications so far, in order; a failure says what the provider did meanwhile.</summary>
        internal void AssertResults(params Enum[] expected)
        {
            Enum[] results = [.. _verifications.Select(verification => verification.Result)];
            if (!expected.SequenceEqual(results))
            {
                // A read that outlived its verification's deadline is described once it ends (UIA's timeouts end it).
                bool readEnded = SpinWait.SpinUntil(() => !Provider.IsUiaThreadAtWork, TimeSpan.FromSeconds(2));
                Assert.Fail($"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", results)}]. UIA thread free within 2 s: {readEnded}. {Describe()}");
            }
        }

        /// <summary>What the provider did, content-free: the verifications, the publications, the counted diagnostics and the classifications' durations.</summary>
        private string Describe()
        {
            static string Counts<TEvent>(RecordingDiagnosticsSink sink)
                where TEvent : struct, Enum =>
                string.Join(", ", Enum.GetValues<TEvent>().Where(e => sink.CountOf(e) > 0).Select(e => $"{e} {sink.CountOf(e)}"));
            IEnumerable<string> verifications = _verifications.Select(verification =>
                $"asked at {verification.AskedAtMs:F1} ms (UIA thread at work: {verification.UiaThreadAtWork}), {verification.Result} after {verification.Took.TotalMilliseconds:F2} ms");
            return $"Times from the provider's start; readable seen at {_readableAtMs:F1} ms. Verifications: [{string.Join("; ", verifications)}]. "
                + $"Published: [{string.Join("; ", _published)}]. Reads: [{string.Join("; ", _reads)}]. Verification diagnostics: [{Counts<VerificationDiagnostic>(Diagnostics)}]. "
                + $"Focus diagnostics: [{Counts<FocusDiagnostic>(Diagnostics)}]. "
                + $"Classifications: [{string.Join(", ", Diagnostics.DurationsOf(FocusMetric.Classification).Select(took => $"{took.TotalMilliseconds:F1} ms"))}]. "
                + $"Meanwhile {_ping}; process pauses {_pauses}; {MachineActivity.Recent(TimeSpan.FromSeconds(10))}.";
        }

        private double SinceStartMs() => Stopwatch.GetElapsedTime(_start).TotalMilliseconds;

        public void Dispose()
        {
            Provider.Dispose();
            _ping.Dispose();
            _pauses.Dispose();
        }
    }
}
