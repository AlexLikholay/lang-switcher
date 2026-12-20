using System.Collections.Concurrent;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Work posted to the hook thread around its end (ticket 013): an injection waits for its posted work, so that work must
/// run or be refused, never dropped. The tests install a global hook: run them in an unlocked session (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class HookThreadTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void WorkPostedBeforeTheThreadStops_RunsBeforeTheHandlerStops()
    {
        using var timer = new HighResolutionTimer();
        var handler = new RecordingHandler();
        HookThread hook = HookThread.Start(handler, timer);
        try
        {
            // Inside OnTimer the thread posts work, then its own WM_QUIT, as Dispose would right after a Post: the
            // thread sees the quit before it gets to the work.
            handler.DuringTimer = () =>
            {
                handler.Posted = hook.Post(() => handler.Calls.Enqueue("work"));
                _ = NativeMethods.PostThreadMessage(NativeMethods.GetCurrentThreadId(), NativeMethods.QuitMessage, 0, 0);
            };

            Assert.True(timer.Start(TimeSpan.FromMilliseconds(1)));
            Assert.True(handler.Stopped.Wait(_timeout, TestContext.Current.CancellationToken), "The hook thread did not stop.");

            Assert.True(handler.Posted);
            Assert.Equal(["warm-up", "timer", "work", "stopping"], handler.Calls);
        }
        finally
        {
            hook.Dispose();
        }
    }

    [Fact]
    public void TheHandlersTick_ComesEvery250Ms()
    {
        var handler = new RecordingHandler();
        using HookThread hook = HookThread.Start(handler);

        Assert.True(SpinWait.SpinUntil(() => handler.Ticks >= 2, _timeout), "No tick came.");
        Assert.Equal(TimeSpan.FromMilliseconds(250), HookThread.TickInterval);
    }

    [Fact]
    public void Post_AfterDispose_IsRefused_AndTheWorkNeverRuns()
    {
        var handler = new RecordingHandler();
        HookThread hook = HookThread.Start(handler);
        hook.Dispose();
        bool ran = false;

        bool posted = hook.Post(() => ran = true);

        Assert.False(posted);
        Assert.False(ran);
        Assert.Equal(["warm-up", "stopping"], handler.Calls);
    }

    /// <summary>Records the hook thread's calls to its handler; passes every key on.</summary>
    private sealed class RecordingHandler : IHookThreadHandler
    {
        private int _ticks;

        internal ConcurrentQueue<string> Calls { get; } = new();

        internal ManualResetEventSlim Stopped { get; } = new();

        /// <summary>Runs inside the next <see cref="OnTimer"/>.</summary>
        internal Action? DuringTimer { get; set; }

        internal bool Posted { get; set; }

        public HookAction OnKeyEvent(in LowLevelKeyEvent keyEvent) => HookAction.Pass;

        public void OnTimer()
        {
            Calls.Enqueue("timer");
            Action? during = DuringTimer;
            DuringTimer = null;
            during?.Invoke();
        }

        public void OnFault() => Calls.Enqueue("fault");

        /// <summary>Counted apart from <see cref="Calls"/>: they come whenever the thread runs long enough.</summary>
        internal int Ticks => Volatile.Read(ref _ticks);

        public void OnMouseButtonDown()
        {
        }

        public void OnMouseButtonsUp()
        {
        }

        public void OnTick() => Interlocked.Increment(ref _ticks);

        public void OnInputMissed() => Calls.Enqueue("missed");

        public void WarmUp() => Calls.Enqueue("warm-up");

        public void OnStopping()
        {
            Calls.Enqueue("stopping");
            Stopped.Set();
        }
    }
}
