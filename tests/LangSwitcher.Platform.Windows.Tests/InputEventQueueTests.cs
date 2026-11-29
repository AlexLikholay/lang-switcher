using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>The hand-over of input events from the hook thread to their one consumer (ticket 011).</summary>
public sealed class InputEventQueueTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private static readonly Keystroke _a = new(new ScanCode(0x1E, IsExtended: false), KeyKind.Printable, ModifierState.None, KeyDirection.Down, 10);
    private static readonly Keystroke _b = new(new ScanCode(0x30, IsExtended: false), KeyKind.Printable, ModifierState.Shift, KeyDirection.Up, 20);

    [Fact]
    public async Task Events_ComeOutInTheOrderTheyWereQueued()
    {
        var queue = new InputEventQueue();
        var foreign = new ForeignInput();
        queue.Enqueue(_a);
        queue.Enqueue(foreign);
        queue.Enqueue(_b);
        queue.Complete();

        List<InputEvent> events = await ReadAllAsync(queue);

        Assert.Equal([new KeystrokeEvent(_a), foreign, new KeystrokeEvent(_b)], events);
    }

    [Fact]
    public async Task HeldKeys_ComeOutAsTheirEventsWithTheirEpochs()
    {
        var queue = new InputEventQueue();
        var space = new Keystroke(new ScanCode(0x39, IsExtended: false), KeyKind.Space, ModifierState.None, KeyDirection.Down, 30);
        var backspace = new Keystroke(new ScanCode(0x0E, IsExtended: false), KeyKind.Backspace, ModifierState.Shift, KeyDirection.Down, 40);
        queue.EnqueueBoundaryHeld(space, new GateEpoch(7));
        queue.Enqueue(_a);
        queue.EnqueueUndoRequested(backspace, new GateEpoch(8));
        queue.Complete();

        List<InputEvent> events = await ReadAllAsync(queue);

        Assert.Equal(
            [new BoundaryHeld(space, new GateEpoch(7)), new KeystrokeEvent(_a), new UndoRequested(backspace, new GateEpoch(8))],
            events);
    }

    [Fact]
    public async Task Events_WaitForTheNextEvent()
    {
        var queue = new InputEventQueue();
        await using IAsyncEnumerator<InputEvent> events = queue.GetAsyncEnumerator(TestContext.Current.CancellationToken);

        ValueTask<bool> next = events.MoveNextAsync();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        bool completedEarly = next.IsCompleted;
        queue.Enqueue(_a);

        Assert.False(completedEarly);
        Assert.True(await next.AsTask().WaitAsync(_timeout, TestContext.Current.CancellationToken));
        Assert.Equal(new KeystrokeEvent(_a), events.Current);
    }

    [Fact]
    public async Task Complete_EndsTheEventsAfterTheQueuedOnes()
    {
        var queue = new InputEventQueue();
        await using IAsyncEnumerator<InputEvent> events = queue.GetAsyncEnumerator(TestContext.Current.CancellationToken);
        queue.Enqueue(_a);
        queue.Complete();

        bool first = await events.MoveNextAsync();
        InputEvent current = events.Current;
        bool second = await events.MoveNextAsync();

        Assert.Equal((true, new KeystrokeEvent(_a), false), (first, current, second));
    }

    [Fact]
    public async Task Complete_WakesAWaitingConsumer()
    {
        var queue = new InputEventQueue();
        await using IAsyncEnumerator<InputEvent> events = queue.GetAsyncEnumerator(TestContext.Current.CancellationToken);
        ValueTask<bool> next = events.MoveNextAsync();

        queue.Complete();

        Assert.False(await next.AsTask().WaitAsync(_timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Events_HaveOneConsumer()
    {
        var queue = new InputEventQueue();
        await using IAsyncEnumerator<InputEvent> first = queue.GetAsyncEnumerator(TestContext.Current.CancellationToken);
        ValueTask<bool> waiting = first.MoveNextAsync();
        await using IAsyncEnumerator<InputEvent> second = queue.GetAsyncEnumerator(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await second.MoveNextAsync());

        queue.Enqueue(_a);
        Assert.True(await waiting.AsTask().WaitAsync(_timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Events_CanBeReadAgainAfterTheConsumerStopped()
    {
        var queue = new InputEventQueue();
        queue.Enqueue(_a);
        queue.Enqueue(_b);
        queue.Complete();
        await using (IAsyncEnumerator<InputEvent> first = queue.GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            Assert.True(await first.MoveNextAsync());
        }

        List<InputEvent> rest = await ReadAllAsync(queue);

        Assert.Equal([new KeystrokeEvent(_b)], rest);
    }

    [Fact]
    public async Task Events_FromAnotherThreadAllArriveInOrder()
    {
        const int Count = 100_000;
        var queue = new InputEventQueue();
        var producer = new Thread(() =>
        {
            for (int i = 0; i < Count; i++)
            {
                queue.Enqueue(_a with { TimestampMs = i });
            }

            queue.Complete();
        });

        producer.Start();
        List<InputEvent> events = await ReadAllAsync(queue);
        producer.Join();

        Assert.Equal(Enumerable.Range(0, Count).Select(i => (long)i), events.Select(e => ((KeystrokeEvent)e).Keystroke.TimestampMs));
    }

    private static async Task<List<InputEvent>> ReadAllAsync(InputEventQueue queue)
    {
        var events = new List<InputEvent>();
        await foreach (InputEvent inputEvent in queue.WithCancellation(TestContext.Current.CancellationToken))
        {
            events.Add(inputEvent);
        }

        return events;
    }
}
