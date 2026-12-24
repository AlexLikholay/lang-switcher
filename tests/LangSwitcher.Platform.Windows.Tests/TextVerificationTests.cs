using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The text verifier on fake readers (ticket 071): it reads the text before the caret of the element the focus provider's
/// current snapshot was classified from, on the provider's UIA thread, and answers within its own deadline (ADR-0032):
/// <c>Ok</c>, <c>Mismatch</c> (also when the token's last keys never come, decision of 2026-12-10) or <c>Unavailable</c>,
/// never an exception. Run with nothing else (timing bounds).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class TextVerificationTests(ITestOutputHelper output)
{
    private const string Token = "ghbdtn";

    /// <summary>How many rounds a timing budget is measured in; their median is held to it (RISKS R22).</summary>
    private const int Rounds = 5;

    /// <summary>The engine's verification budget (ARCHITECTURE §11.2).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(30);

    /// <summary>How late after the deadline the answer may come (ticket 071's acceptance criterion).</summary>
    private static readonly TimeSpan _tolerance = TimeSpan.FromMilliseconds(5);

    private static readonly Win32Focus _a = new(0x100, 0x101, FocusWindowKind.Other, HasPasswordStyle: false, "a.exe", IsElevated: false);
    private static readonly Win32Focus _b = new(0x200, 0x201, FocusWindowKind.Other, HasPasswordStyle: false, "b.exe", IsElevated: false);

    private static readonly FocusedElement _field = Field(1);

    [Fact]
    public async Task TextThatEndsWithTheToken_IsOk_ReadOnTheUiaThread_FromTheClassifiedElement()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer("x " + Token);

        VerifyResult result = await Verify(test, Token);

        Assert.Equal(VerifyResult.Ok, result);
        (FocusedElement element, int length, int thread) = Assert.Single(test.Reader.CaretReads);
        Assert.Same(_field, element);
        Assert.Equal(Token.Length + 1, length);
        Assert.Equal(test.Reader.ReadThread, thread);
    }

    [Theory]
    [InlineData(" " + Token, VerifyResult.Ok)]
    [InlineData("x" + Token, VerifyResult.Mismatch)]
    public async Task ATokenAskedToStandAlone_IsOkOnlyAfterWhiteSpace(string read, VerifyResult expected)
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(read);

        Assert.Equal(expected, await new WindowsTextVerifier(test.Provider).WordBeforeCaretIsAsync(Token, _deadline));
        Assert.Equal(Token.Length + 1, Assert.Single(test.Reader.CaretReads).Length);
    }

    [Theory]
    [InlineData(Token, TextPlace.TextStart)]
    [InlineData("\n" + Token, TextPlace.LineStart)]
    [InlineData("\r" + Token, TextPlace.LineStart)]
    [InlineData(" " + Token, TextPlace.Elsewhere)]
    [InlineData("x" + Token, TextPlace.Elsewhere)]
    public async Task ThePlaceOfAToken_IsToldByOneRead(string read, TextPlace expected)
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(read);

        Assert.Equal(expected, await new WindowsTextVerifier(test.Provider).PlaceBeforeCaretAsync(Token, _deadline));
        Assert.Equal(Token.Length + 1, Assert.Single(test.Reader.CaretReads).Length);
    }

    [Fact]
    public async Task ThePlaceOfAToken_WithNoTime_IsUnknown_AndNothingIsRead()
    {
        using var test = FocusProviderHarness.Started(_a, _field);

        Assert.Equal(TextPlace.Unknown, await new WindowsTextVerifier(test.Provider).PlaceBeforeCaretAsync(Token, TimeSpan.Zero));
        Assert.Empty(test.Reader.CaretReads);
    }

    [Fact]
    public async Task TextThatDoesNotEndWithTheToken_IsAMismatch_AtOnce()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer("x ghbdtm");

        (VerifyResult result, TimeSpan took) = await VerifyTimed(test, Token);

        Assert.Equal(VerifyResult.Mismatch, result);
        Assert.Single(test.Reader.CaretReads);
        AssertOnTime(took, TimeSpan.FromMilliseconds(10));
    }

    [Fact]
    public async Task TheTokenWithoutItsLastKeys_IsReadAgain_UntilTheyCome()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer("x ghbdt");
        test.Reader.Caret.Answer("x ghbdt");
        test.Reader.Caret.Answer("x " + Token);

        VerifyResult result = await Verify(test, Token);

        Assert.Equal(VerifyResult.Ok, result);
        Assert.Equal(3, test.Reader.CaretReads.Count);
        Assert.Equal(2, test.Diagnostics.CountOf(VerificationDiagnostic.ReadAgain));
    }

    [Fact]
    public async Task LastKeysThatNeverCome_AreAMismatch_AtTheDeadline()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer("x ghbd");
        List<TimeSpan> rounds = [];

        for (int round = 1; round <= Rounds; round++)
        {
            int readsBefore = test.Reader.CaretReads.Count;
            (VerifyResult result, TimeSpan took) = await VerifyTimed(test, Token);
            output.WriteLine($"Round {round}: {result} after {took.TotalMilliseconds:F2} ms and {test.Reader.CaretReads.Count - readsBefore} reads.");
            Assert.Equal(VerifyResult.Mismatch, result);
            Assert.True(test.Reader.CaretReads.Count - readsBefore >= 2, "The text was not read again.");
            Assert.True(took >= _deadline - TimeSpan.FromMilliseconds(3), $"Answered after {took.TotalMilliseconds:F1} ms, well before the deadline.");
            rounds.Add(took);
            await WaitUntilTheUiaThreadIsFree(test);
        }

        Assert.Equal(Rounds, test.Diagnostics.CountOf(VerificationDiagnostic.DeadlinePassed));
        AssertOnTime(Median(rounds), _deadline + _tolerance);
    }

    [Fact]
    public async Task AFailedRead_IsUnavailable()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(CaretText.Failed);

        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.ReadFailed));
    }

    [Fact]
    public async Task AReadThatThrows_IsUnavailable_AndTheNextVerificationStillReads()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Throw();
        test.Reader.Caret.Answer(Token);

        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));
        Assert.Equal(VerifyResult.Ok, await Verify(test, Token));
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.ReadFailed));
    }

    [Fact]
    public async Task AReadWithoutARange_IsUnavailable()
    {
        // Firefox's page document answers S_OK with no caret range (spike 016).
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(CaretText.NoRange);

        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.NoCaretRange));
    }

    [Fact]
    public async Task ASelectionThatIsNotEmpty_IsAMismatch()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(CaretText.SelectionNotEmpty);

        Assert.Equal(VerifyResult.Mismatch, await Verify(test, Token));
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.SelectionNotEmpty));
    }

    /// <summary>
    /// Ticket 071's acceptance criterion: a slow provider gives <c>Unavailable</c> within 30 ms + 5 ms. The median of
    /// five rounds is held to it, so that one round beside other load does not decide (RISKS R22, decision of 2026-12-09).
    /// </summary>
    [Fact]
    public async Task AReadThatHangs_IsUnavailable_AtTheDeadline()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        List<TimeSpan> rounds = [];

        for (int round = 1; round <= Rounds; round++)
        {
            VerifyResult result;
            TimeSpan took;
            using (test.Reader.Caret.Hang(TimeSpan.FromSeconds(5), CaretText.Of(Token)))
            {
                (result, took) = await VerifyTimed(test, Token);
            }

            output.WriteLine($"Round {round}: {result} after {took.TotalMilliseconds:F2} ms.");
            Assert.Equal(VerifyResult.Unavailable, result);
            Assert.True(took >= _deadline - TimeSpan.FromMilliseconds(1), $"Answered after {took.TotalMilliseconds:F1} ms, before the deadline.");
            rounds.Add(took);
            await WaitUntilTheUiaThreadIsFree(test);
        }

        Assert.Equal(Rounds, test.Diagnostics.CountOf(VerificationDiagnostic.DeadlinePassed));
        AssertOnTime(Median(rounds), _deadline + _tolerance);
    }

    [Fact]
    public async Task AVerification_WhileTheUiaThreadIsStillInsideACall_IsUnavailableAtOnce_AndTheNextOneReadsOnceItIsFree()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        Hang hang = test.Reader.Caret.Hang(TimeSpan.FromSeconds(5), CaretText.Of(Token));
        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));

        (VerifyResult whileBusy, TimeSpan took) = await VerifyTimed(test, Token);
        hang.Dispose();

        output.WriteLine($"While the UIA thread was inside a call: {whileBusy} after {took.TotalMilliseconds:F3} ms.");
        Assert.Equal(VerifyResult.Unavailable, whileBusy);
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.Busy));
        Assert.Single(test.Reader.CaretReads);
        AssertOnTime(took, TimeSpan.FromMilliseconds(2));
        test.Reader.Caret.Answer(Token);
        Assert.True(
            SpinWait.SpinUntil(() => Verify(test, Token).GetAwaiter().GetResult() == VerifyResult.Ok, FocusTestTimes.Timeout),
            "No verification read once the UIA thread was free.");
    }

    [Fact]
    public async Task AFocusWithoutTheTextPattern_IsUnavailable_WithoutARead()
    {
        using var test = FocusProviderHarness.Started(_a, _field with { HasTextPattern = false, TextSelection = 0 });

        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));
        Assert.Empty(test.Reader.CaretReads);
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.NotReadable));
    }

    [Fact]
    public async Task AFocusWhoseTextCannotBeRead_IsUnavailable_WithoutARead()
    {
        // A read-only element offers the text pattern but is no resolved element (ADR-0033): CanReadText is false.
        using var test = FocusProviderHarness.Started(_a, _field with { ValueIsReadOnly = true });
        Assert.False(test.Provider.Current.CanReadText);

        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));
        Assert.Empty(test.Reader.CaretReads);
    }

    [Fact]
    public async Task WhileANewFocusIsNotClassified_TheVerificationIsUnavailableAtOnce_WithoutARead()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        using Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), Field(2));
        test.MoveTo(_b);
        Assert.Equal(default, test.Next());

        (VerifyResult result, TimeSpan took) = await VerifyTimed(test, Token);

        Assert.Equal(VerifyResult.Unavailable, result);
        Assert.Empty(test.Reader.CaretReads);
        AssertOnTime(took, TimeSpan.FromMilliseconds(2));
    }

    [Fact]
    public async Task TheFocusMovingOn_WhileTheLastKeysAreAwaited_IsAMismatch()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer("x ghbd");
        test.Reader.Answer(Field(2));

        Task<VerifyResult> verification = Verify(test, Token);
        Assert.True(SpinWait.SpinUntil(() => !test.Reader.CaretReads.IsEmpty, FocusTestTimes.Timeout), "The text was not read.");
        test.MoveTo(_b);

        Assert.Equal(VerifyResult.Mismatch, await verification);
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.FocusMovedOn));
    }

    [Fact]
    public async Task AVerificationRightAfterAnother_IsNotRefusedAsBusy()
    {
        // Found in the manual round: a verification asked as soon as the previous one answered found the UIA thread at work.
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer("x " + Token);

        for (int round = 0; round < 2000; round++)
        {
            Assert.Equal(VerifyResult.Ok, await Verify(test, Token));
        }

        Assert.Equal(0, test.Diagnostics.CountOf(VerificationDiagnostic.Busy));
    }

    [Fact]
    public async Task AnotherElementWithTheFocus_IsAMismatch()
    {
        // UIA's focused element is no longer the one the snapshot was classified from: the focus moved on before Windows said so.
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(CaretText.OtherElement);

        Assert.Equal(VerifyResult.Mismatch, await Verify(test, Token));
        Assert.Equal(1, test.Diagnostics.CountOf(VerificationDiagnostic.FocusMovedOn));
    }

    [Fact]
    public async Task NothingToCheck_IsOk_WithoutARead()
    {
        using var test = FocusProviderHarness.Started(_a, _field);

        Assert.Equal(VerifyResult.Ok, await Verify(test, string.Empty));
        Assert.Empty(test.Reader.CaretReads);
    }

    [Fact]
    public async Task NoTime_IsUnavailable_WithoutARead()
    {
        using var test = FocusProviderHarness.Started(_a, _field);

        Assert.Equal(VerifyResult.Unavailable, await new WindowsTextVerifier(test.Provider).TextBeforeCaretEndsWithAsync(Token, TimeSpan.Zero));
        Assert.Empty(test.Reader.CaretReads);
    }

    [Fact]
    public async Task AfterTheProviderStopped_IsUnavailable()
    {
        var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(Token);
        test.Provider.Dispose();

        Assert.Equal(VerifyResult.Unavailable, await Verify(test, Token));
        test.Dispose();
    }

    [Fact]
    public async Task InvalidArguments_Throw()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        var verifier = new WindowsTextVerifier(test.Provider);

        _ = Assert.Throws<ArgumentNullException>(() => new WindowsTextVerifier(null!));
        _ = await Assert.ThrowsAsync<ArgumentNullException>(() => verifier.TextBeforeCaretEndsWithAsync(null!, _deadline));
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => verifier.TextBeforeCaretEndsWithAsync(Token, TimeSpan.FromMilliseconds(-1)));
    }

    /// <summary>Waits until the UIA thread has come back from the previous verification, so the next one is not refused as busy.</summary>
    private static Task WaitUntilTheUiaThreadIsFree(FocusProviderHarness test)
    {
        Assert.True(SpinWait.SpinUntil(() => !test.Provider.IsUiaThreadAtWork, FocusTestTimes.Timeout), "The UIA thread stayed at work.");
        return Task.CompletedTask;
    }

    private static TimeSpan Median(List<TimeSpan> rounds)
    {
        List<TimeSpan> sorted = [.. rounds.Order()];
        return sorted[sorted.Count / 2];
    }

    private static Task<VerifyResult> Verify(FocusProviderHarness test, string expected) =>
        new WindowsTextVerifier(test.Provider).TextBeforeCaretEndsWithAsync(expected, _deadline);

    private static async Task<(VerifyResult Result, TimeSpan Took)> VerifyTimed(FocusProviderHarness test, string expected)
    {
        long start = Stopwatch.GetTimestamp();
        VerifyResult result = await Verify(test, expected);
        return (result, Stopwatch.GetElapsedTime(start));
    }

    private static FocusedElement Field(int id) => new(
        [42, id], Uia.EditControlType, HasKeyboardFocus: true, IsPassword: false, HasTextPattern: true, TextSelection: 1,
        ValueIsReadOnly: false, LegacyState: 0, ClassName: string.Empty);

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
}
