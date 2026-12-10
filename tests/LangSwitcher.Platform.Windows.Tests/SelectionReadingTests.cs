using System.Diagnostics;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The selection reader on fake readers (ticket 072): it reads the selection of the element the focus provider's current
/// snapshot was classified from, twice, on the provider's UIA thread, and gives it only when both reads agree (spike
/// 016), within its own deadline (ADR-0032); otherwise no selection, never an exception. Run with nothing else (timing
/// bounds).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class SelectionReadingTests(ITestOutputHelper output)
{
    private const string Selected = "ghbdtn vbh";

    /// <summary>How many rounds a timing budget is measured in; their median is held to it (RISKS R22).</summary>
    private const int Rounds = 5;

    /// <summary>The engine's selection budget (ticket 029).</summary>
    private static readonly TimeSpan _deadline = TimeSpan.FromMilliseconds(30);

    /// <summary>How late after the deadline the answer may come, as for the verifier (ticket 071).</summary>
    private static readonly TimeSpan _tolerance = TimeSpan.FromMilliseconds(5);

    private static readonly Win32Focus _a = new(0x100, 0x101, FocusWindowKind.Other, HasPasswordStyle: false, "a.exe", IsElevated: false);
    private static readonly Win32Focus _b = new(0x200, 0x201, FocusWindowKind.Other, HasPasswordStyle: false, "b.exe", IsElevated: false);

    private static readonly FocusedElement _field = Field(1);

    [Fact]
    public async Task TwoReadsThatAgree_AreTheSelection_ReadOnTheUiaThread_FromTheClassifiedElement()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Answer(Selected);

        string? selection = await Read(test);

        Assert.Equal(Selected, selection);
        Assert.Equal(2, test.Reader.SelectionReads.Count);
        foreach ((FocusedElement element, int length, int thread) in test.Reader.SelectionReads)
        {
            Assert.Same(_field, element);
            Assert.Equal(WindowsSelectionReader.MaxLength + 1, length);
            Assert.Equal(test.Reader.ReadThread, thread);
        }

        Assert.All(Enum.GetValues<SelectionDiagnostic>(), reason => Assert.Equal(0, test.Diagnostics.CountOf(reason)));
    }

    [Fact]
    public async Task TwoReadsThatDiffer_AreNoSelection()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Answer(Selected);
        test.Reader.Selection.Answer("ghbdtn");

        Assert.Null(await Read(test));
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.ReadsDisagree));
    }

    [Theory]
    [InlineData((int)SelectionTextStatus.Empty, SelectionDiagnostic.NothingSelected)]
    [InlineData((int)SelectionTextStatus.MultipleRanges, SelectionDiagnostic.MultipleRanges)]
    [InlineData((int)SelectionTextStatus.NoRange, SelectionDiagnostic.NoRange)]
    [InlineData((int)SelectionTextStatus.Failed, SelectionDiagnostic.ReadFailed)]
    [InlineData((int)SelectionTextStatus.OtherElement, SelectionDiagnostic.FocusMovedOn)]
    public async Task AFirstReadWithoutText_IsNoSelection_WithoutASecondRead(int status, SelectionDiagnostic reason)
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Answer(new SelectionText((SelectionTextStatus)status, string.Empty));

        Assert.Null(await Read(test));
        Assert.Single(test.Reader.SelectionReads);
        Assert.Equal(1, test.Diagnostics.CountOf(reason));
    }

    [Theory]
    [InlineData((int)SelectionTextStatus.Empty, SelectionDiagnostic.NothingSelected)]
    [InlineData((int)SelectionTextStatus.Failed, SelectionDiagnostic.ReadFailed)]
    [InlineData((int)SelectionTextStatus.OtherElement, SelectionDiagnostic.FocusMovedOn)]
    public async Task ASecondReadWithoutText_IsNoSelection(int status, SelectionDiagnostic reason)
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Answer(Selected);
        test.Reader.Selection.Answer(new SelectionText((SelectionTextStatus)status, string.Empty));

        Assert.Null(await Read(test));
        Assert.Equal(1, test.Diagnostics.CountOf(reason));
    }

    [Fact]
    public async Task ASelectionLongerThanTheReaderReads_IsNoSelection_OneOfTheMaximumLengthIs()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        string longest = new('x', WindowsSelectionReader.MaxLength);
        test.Reader.Selection.Answer(longest);

        Assert.Equal(longest, await Read(test));

        test.Reader.Selection.Answer(longest + "x");
        Assert.Null(await Read(test));
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.TooLong));
    }

    [Fact]
    public async Task AReadThatThrows_IsNoSelection_AndTheNextReadStillReads()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Throw();
        test.Reader.Selection.Answer(Selected);

        Assert.Null(await Read(test));
        Assert.Equal(Selected, await Read(test));
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.ReadFailed));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task AFocusWhoseSelectionCannotBeRead_IsNoSelection_WithoutARead(bool hasTextPattern, int textSelection)
    {
        // Without the text pattern, or with a pattern that supports no selection: CanReadSelection is false.
        FocusedElement element = Field(1) with { HasTextPattern = hasTextPattern, TextSelection = textSelection };
        using var test = FocusProviderHarness.Started(_a, element);
        test.Reader.Selection.Answer(Selected);

        Assert.Null(await Read(test));
        Assert.Empty(test.Reader.SelectionReads);
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.NotReadable));
    }

    [Fact]
    public async Task AConsole_IsNoSelection_WithoutARead()
    {
        // Spike 016: a console's text pattern selects in its buffer, not in its input line.
        Win32Focus console = _a with { Kind = FocusWindowKind.Console };
        using var test = FocusProviderHarness.Started(console, _field);
        test.Reader.Selection.Answer(Selected);

        Assert.Null(await Read(test));
        Assert.Empty(test.Reader.SelectionReads);
    }

    [Fact]
    public async Task WhileANewFocusIsNotClassified_ThereIsNoSelection_WithoutARead()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        using Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), Field(2));
        test.MoveTo(_b);
        hang.WaitUntilEntered();

        Assert.Null(await Read(test));
        Assert.Empty(test.Reader.SelectionReads);
    }

    [Fact]
    public async Task TheFocusMovingOn_BetweenTheReads_IsNoSelection()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        Hang hang = test.Reader.Selection.Hang(TimeSpan.FromSeconds(5), SelectionText.Of(Selected));
        test.Reader.Selection.Answer(Selected);
        test.Reader.Answer(Field(2));
        Task<string?> read = test.Provider.ReadSelectionAsync(TimeSpan.FromSeconds(2));
        hang.WaitUntilEntered();
        test.MoveTo(_b);
        Assert.True(test.WaitUntilCurrentIs(default), "The focus change was not published.");
        hang.Dispose();

        Assert.Null(await read);
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.FocusMovedOn));
    }

    [Fact]
    public async Task WhileTheUiaThreadIsStillInsideACall_ThereIsNoSelectionAtOnce_AndTheNextReadReadsOnceItIsFree()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        Hang hang = test.Reader.Selection.Hang(TimeSpan.FromSeconds(5), SelectionText.Of(Selected));
        Assert.Null(await Read(test));
        hang.WaitUntilEntered();

        long start = Stopwatch.GetTimestamp();
        string? whileBusy = await Read(test);
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        hang.Dispose();
        await WaitUntilTheUiaThreadIsFree(test);
        test.Reader.Selection.Answer(Selected);

        output.WriteLine($"While the UIA thread was inside a call: no selection after {took.TotalMilliseconds:F3} ms.");
        Assert.Null(whileBusy);
        Assert.Equal(1, test.Diagnostics.CountOf(SelectionDiagnostic.Busy));
        AssertOnTime(took, TimeSpan.FromMilliseconds(2));
        Assert.Equal(Selected, await Read(test));
    }

    [Fact]
    public async Task AReadThatHangs_IsNoSelection_AtTheDeadline()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        List<TimeSpan> rounds = [];

        for (int round = 1; round <= Rounds; round++)
        {
            string? selection;
            TimeSpan took;
            using (test.Reader.Selection.Hang(TimeSpan.FromSeconds(5), SelectionText.Of(Selected)))
            {
                long start = Stopwatch.GetTimestamp();
                selection = await Read(test);
                took = Stopwatch.GetElapsedTime(start);
            }

            output.WriteLine($"Round {round}: {(selection is null ? "no selection" : "a selection")} after {took.TotalMilliseconds:F2} ms.");
            Assert.Null(selection);
            Assert.True(took >= _deadline - TimeSpan.FromMilliseconds(1), $"Answered after {took.TotalMilliseconds:F1} ms, before the deadline.");
            rounds.Add(took);
            await WaitUntilTheUiaThreadIsFree(test);
        }

        Assert.Equal(Rounds, test.Diagnostics.CountOf(SelectionDiagnostic.DeadlinePassed));
        AssertOnTime(Median(rounds), _deadline + _tolerance);
    }

    [Fact]
    public async Task ASelectionRightAfterAVerification_IsNotRefusedAsBusy()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Caret.Answer(CaretText.Of("x ghbdtn"));
        test.Reader.Selection.Answer(Selected);

        for (int round = 0; round < 200; round++)
        {
            Assert.Equal(Abstractions.VerifyResult.Ok, await new WindowsTextVerifier(test.Provider).TextBeforeCaretEndsWithAsync("ghbdtn", _deadline));
            Assert.Equal(Selected, await Read(test));
        }
    }

    [Fact]
    public async Task NoTime_IsNoSelection_WithoutARead()
    {
        using var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Answer(Selected);

        Assert.Null(await new WindowsSelectionReader(test.Provider).GetSelectionAsync(TimeSpan.Zero));
        Assert.Empty(test.Reader.SelectionReads);
    }

    [Fact]
    public async Task AfterTheProviderStopped_IsNoSelection()
    {
        var test = FocusProviderHarness.Started(_a, _field);
        test.Reader.Selection.Answer(Selected);
        test.Provider.Dispose();

        Assert.Null(await Read(test));
        test.Dispose();
    }

    [Fact]
    public async Task InvalidArguments_Throw()
    {
        using var test = FocusProviderHarness.Started(_a, _field);

        _ = Assert.Throws<ArgumentNullException>(() => new WindowsSelectionReader(null!));
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => new WindowsSelectionReader(test.Provider).GetSelectionAsync(TimeSpan.FromMilliseconds(-1)));
    }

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

    private static Task<string?> Read(FocusProviderHarness test) => new WindowsSelectionReader(test.Provider).GetSelectionAsync(_deadline);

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
