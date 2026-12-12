using System.Collections.Concurrent;
using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// When the focus context provider publishes what (ticket 070), with fake Win32 and UIA readers and no WinEvent hook: the
/// default snapshot at once on a focus change, the classified one when UIA answers, the one from Win32 alone at the
/// provider's 50 ms deadline (ADR-0032); a late answer for a focus that moved on dropped; an element without the
/// keyboard focus read again (spike 016). Run with nothing else (timing bounds).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class FocusSchedulingTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private static readonly FocusTimings _timings = FocusTimings.Default;

    /// <summary>How long after the deadline the snapshot from Win32 alone may come: the timer and a thread's wake-up.</summary>
    private static readonly TimeSpan _lateAfterTheDeadline = TimeSpan.FromMilliseconds(15);

    private static readonly Win32Focus _a = new(0x100, 0x101, FocusWindowKind.Other, HasPasswordStyle: false, "a.exe", IsElevated: false);
    private static readonly Win32Focus _b = new(0x200, 0x201, FocusWindowKind.Other, HasPasswordStyle: false, "b.exe", IsElevated: false);

    private static readonly FocusedElement _fieldA = Field(1);
    private static readonly FocusedElement _fieldB = Field(2);

    [Fact]
    public void AtStart_TheFocusIsClassified()
    {
        using var test = new FocusProviderHarness(_a);
        test.Reader.Answer(_fieldA);

        test.Start();

        Assert.True(test.WaitUntilCurrentIs(FocusClassification.FromElement(_a, _fieldA)));
        Assert.Equal(1, test.Reader.Reads);
    }

    [Fact]
    public void AFocusChange_PublishesTheDefaultSnapshotAtOnce_ThenTheClassifiedOne()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
        test.AssertNothingMore();
    }

    [Fact]
    public void AReaderThatHangs_TheSnapshotFromWin32AloneIsPublishedAtTheDeadline()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        using Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);

        test.MoveTo(_b);

        (FocusSnapshot first, long firstAt) = test.NextTimed();
        (FocusSnapshot second, long secondAt) = test.NextTimed();
        TimeSpan between = Stopwatch.GetElapsedTime(firstAt, secondAt);
        output.WriteLine($"The snapshot from Win32 alone came {between.TotalMilliseconds:F2} ms after the default one.");
        Assert.Equal(default, first);
        Assert.Equal(FocusClassification.FromWindow(_b), second);
        Assert.Equal(PasswordStatus.Unknown, second.PasswordStatus);
        Assert.False(second.CanReadText);
        Assert.False(second.CanReadSelection);
        Assert.Equal(1, test.Diagnostics.CountOf(FocusDiagnostic.DeadlinePassed));
        Assert.True(between >= _timings.Deadline - TimeSpan.FromMilliseconds(1), $"Published after {between.TotalMilliseconds:F1} ms, before the deadline.");
        AssertOnTime(between, _timings.Deadline + _lateAfterTheDeadline);
    }

    [Fact]
    public void TheDeadline_IsCountedBeforeItsSnapshotReachesTheHandlers()
    {
        // A handler that reads the counters when it gets the snapshot sees the deadline counted (main's CI run 48532132958
        // read them a moment too early).
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        using Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);
        int countedWhenSeen = -1;
        using var seen = new ManualResetEventSlim();
        test.Provider.Changed += (_, snapshot) =>
        {
            if (snapshot == FocusClassification.FromWindow(_b))
            {
                countedWhenSeen = test.Diagnostics.CountOf(FocusDiagnostic.DeadlinePassed);
                seen.Set();
            }
        };

        test.MoveTo(_b);

        Assert.True(seen.Wait(_timeout, TestContext.Current.CancellationToken), "The deadline's snapshot was not published.");
        Assert.Equal(1, countedWhenSeen);
    }

    [Fact]
    public void ALateAnswer_ForTheSameFocus_IsPublishedWhenItComes()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        using Hang hang = test.Reader.Hang(TimeSpan.FromMilliseconds(150), _fieldB);

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromWindow(_b), test.Next());
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
    }

    [Fact]
    public void ALateAnswer_AfterTheFocusMovedOn_IsDropped_AndTheNewFocusIsClassifiedOnceTheReaderIsFree()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);
        test.Reader.Answer(_fieldA);
        test.MoveTo(_b);
        Assert.Equal(default, test.Next());
        hang.WaitUntilEntered();
        Assert.Equal(FocusClassification.FromWindow(_b), test.Next());

        test.MoveTo(_a);
        (FocusSnapshot whileStuck, long publishedAt) = test.NextTimed();
        long movedAt = test.LastMoveAt;
        hang.Dispose();

        TimeSpan took = Stopwatch.GetElapsedTime(movedAt, publishedAt);
        output.WriteLine($"While the reader was stuck, the focus change was published after {took.TotalMilliseconds:F2} ms.");
        Assert.Equal(default, whileStuck);
        AssertOnTime(took, TimeSpan.FromMilliseconds(20));
        List<FocusSnapshot> rest = test.Until(FocusClassification.FromElement(_a, _fieldA));
        Assert.DoesNotContain(FocusClassification.FromElement(_b, _fieldB), rest);
    }

    [Fact]
    public void AFocusChangeWithoutAWinEvent_IsFoundByPolling_AndCounted()
    {
        // Windows raises no foreground event when the foreground moves between threads that share their input state.
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        test.Reader.Answer(_fieldB);

        long movedAt = Stopwatch.GetTimestamp();
        test.Win32.Focus = _b;

        (FocusSnapshot unclassified, long foundAt) = test.NextTimed();
        TimeSpan took = Stopwatch.GetElapsedTime(movedAt, foundAt);
        output.WriteLine($"Found {took.TotalMilliseconds:F1} ms after the change.");
        Assert.Equal(default, unclassified);
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
        Assert.Equal(1, test.Diagnostics.CountOf(FocusDiagnostic.ChangeFoundByPolling));
        AssertOnTime(took, _timings.PollInterval + _lateAfterTheDeadline);
    }

    /// <summary>
    /// The count of a change found by polling is the publication's event, so it is counted before the handlers run, as
    /// <c>Publish</c> promises for the events it stands for (ticket 008: counted after the publication, a test that read
    /// the counter right after the snapshot found 0, 1 run in 100).
    /// </summary>
    [Fact]
    public void AFocusChangeFoundByPolling_IsCountedBeforeItsSnapshotIsPublished()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        test.Reader.Answer(_fieldB);
        var countedWhenPublished = new BlockingCollection<int>();
        test.Provider.Changed += (_, snapshot) =>
        {
            if (snapshot == default)
            {
                countedWhenPublished.Add(test.Diagnostics.CountOf(FocusDiagnostic.ChangeFoundByPolling));
            }
        };

        test.Win32.Focus = _b;

        Assert.True(countedWhenPublished.TryTake(out int counted, FocusTestTimes.Timeout), "The change was not found by polling.");
        Assert.Equal(1, counted);
    }

    [Fact]
    public void Polling_WithoutAChange_PublishesNothing()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);

        Thread.Sleep(_timings.PollInterval * 3);

        test.AssertNothingMore();
        Assert.Equal(1, test.Reader.Reads);
        Assert.Equal(0, test.Diagnostics.CountOf(FocusDiagnostic.ChangeFoundByPolling));
    }

    [Fact]
    public void TheSameFocusAgain_PublishesNothing()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);

        test.MoveTo(_a);

        test.AssertNothingMore();
        Assert.Equal(1, test.Reader.Reads);
    }

    [Fact]
    public void AnElementWithoutTheKeyboardFocus_IsReadAgain_UntilTheFieldHasIt()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        FocusedElement pane = Field(3) with { ControlType = Uia.PaneControlType, HasKeyboardFocus = false, HasTextPattern = false };
        test.Reader.Answer(pane);
        test.Reader.Answer(pane);
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        List<FocusSnapshot> published = test.Until(FocusClassification.FromElement(_b, _fieldB));
        Assert.DoesNotContain(published, snapshot => snapshot.Id == FocusClassification.FromElement(_b, pane).Id);
        Assert.Equal(4, test.Reader.Reads);
    }

    [Fact]
    public void AnElementThatNeverGetsTheKeyboardFocus_IsUnknown_OnceTheRetriesEnd()
    {
        var timings = _timings with { RetryFor = TimeSpan.FromMilliseconds(120) };
        using var test = FocusProviderHarness.Started(_a, _fieldA, timings);
        FocusedElement pane = Field(3) with { ControlType = Uia.PaneControlType, HasKeyboardFocus = false, HasTextPattern = false };
        test.Reader.AnswerAlways(pane);

        test.MoveTo(_b);

        List<FocusSnapshot> published = test.Until(FocusClassification.FromElement(_b, pane));
        Assert.Equal(PasswordStatus.Unknown, published[^1].PasswordStatus);
        // The start's read, then reads 25 ms apart for 120 ms; a pause follows the 15.6 ms system tick, so 4 to 9 in all.
        Assert.InRange(test.Reader.Reads, 3, 12);
    }

    [Fact]
    public void AFailedRead_IsReadAgain_AndCounted()
    {
        // UIA's first query to an application costs 14–72 ms (spike 016), against its 50 ms timeouts: on a busy machine it
        // fails, and the focus would stay unclassified until the next focus change (CI run 48526633828).
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        test.Reader.Fail();
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        _ = test.Until(FocusClassification.FromElement(_b, _fieldB));
        Assert.Equal(3, test.Reader.Reads);
        Assert.Equal(1, test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed));
    }

    [Fact]
    public void AReaderThatAlwaysFails_GivesTheSnapshotFromWin32Alone_OnceTheRetriesEnd()
    {
        var timings = _timings with { RetryFor = TimeSpan.FromMilliseconds(120) };
        using var test = FocusProviderHarness.Started(_a, _fieldA, timings);
        test.Reader.FailAlways();

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromWindow(_b), test.Next());
        test.AssertNothingMore();
        Assert.InRange(test.Reader.Reads, 3, 12);
        Assert.Equal(test.Reader.Reads - 1, test.Diagnostics.CountOf(FocusDiagnostic.ReadFailed));
    }

    [Fact]
    public void WithoutUia_EveryFocusGetsTheSnapshotFromWin32Alone_AndItIsCounted()
    {
        var win32 = new FakeWin32Reader(_a);
        var diagnostics = new RecordingDiagnosticsSink();
        using var provider = new WindowsFocusContextProvider(
            diagnostics, win32, () => throw new InvalidOperationException("No UIA."), _timings, hookWinEvents: false);

        // The start's snapshot is published by the provider's threads, which the constructor starts, so a handler added
        // after it may miss it (ticket 008: 1–3 runs in 100 waited 5 s for it): the engine reads Current once it has
        // subscribed (ticket 021), and so does this test, as the harness does.
        Assert.True(
            SpinWait.SpinUntil(() => provider.Current == FocusClassification.FromWindow(_a), FocusTestTimes.Timeout),
            $"The snapshot from Win32 alone was not published; the current snapshot is {provider.Current}.");
        Assert.Equal(1, diagnostics.CountOf(FocusDiagnostic.UiaUnavailable));
    }

    [Fact]
    public void WithoutAForegroundWindow_TheFocusIsNotClassified()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);

        test.MoveTo(Win32Focus.None);

        Assert.Equal(default, test.Next());
        test.AssertNothingMore();
        Assert.Equal(1, test.Reader.Reads);
    }

    [Fact]
    public void AHandlerThatThrows_IsCounted_AndTheOthersStillGetTheSnapshot()
    {
        using var test = FocusProviderHarness.Started(_a, _fieldA);
        test.Provider.Changed += (_, _) => throw new InvalidOperationException("A faulty handler.");
        test.Reader.Answer(_fieldB);

        test.MoveTo(_b);

        Assert.Equal(default, test.Next());
        Assert.Equal(FocusClassification.FromElement(_b, _fieldB), test.Next());
        // The faulty handler runs after the recorder's, so its fault is counted after the recorder has the snapshot.
        Assert.True(SpinWait.SpinUntil(() => test.Diagnostics.CountOf(FocusDiagnostic.HandlerFault) == 2, _timeout));
    }

    [Fact]
    public void Dispose_ReturnsSoon_WhileAReadIsStuck_AndNothingIsPublishedAfterwards()
    {
        var test = FocusProviderHarness.Started(_a, _fieldA);
        Hang hang = test.Reader.Hang(TimeSpan.FromSeconds(5), _fieldB);
        test.MoveTo(_b);
        hang.WaitUntilEntered();

        long start = Stopwatch.GetTimestamp();
        test.Provider.Dispose();
        TimeSpan took = Stopwatch.GetElapsedTime(start);
        int published = test.Recorder.Count;
        hang.Dispose();
        Thread.Sleep(100);

        output.WriteLine($"Dispose returned after {took.TotalMilliseconds:F2} ms.");
        Assert.True(took < TimeSpan.FromSeconds(2), $"Dispose took {took.TotalMilliseconds:F0} ms.");
        Assert.Equal(published, test.Recorder.Count);
        test.Dispose();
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
