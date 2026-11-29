using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The input events of a keyboard source on their way from the hook thread to their one consumer, the engine (ticket
/// 011). Queueing takes no lock and never waits: <see cref="ConcurrentQueue{T}"/> appends with interlocked operations
/// (it locks only to add a segment, while more than 32 events wait), and waking the consumer is one exchange. A
/// keystroke is queued as a value and becomes an event only when the consumer reads it, so the hook allocates nothing
/// for it.
/// </summary>
internal sealed class InputEventQueue : IAsyncEnumerable<InputEvent>
{
    private readonly ConcurrentQueue<Entry> _entries = new();

    /// <summary>What the consumer waits on while nothing is queued; whoever queues takes it and completes it.</summary>
    private TaskCompletionSource? _consumerWaiting;

    private volatile bool _completed;
    private int _hasConsumer;

    /// <summary>Queues a keystroke.</summary>
    internal void Enqueue(Keystroke keystroke) => Add(new Entry(keystroke, Event: null));

    /// <summary>Queues any other event.</summary>
    internal void Enqueue(InputEvent inputEvent) => Add(new Entry(default, inputEvent));

    /// <summary>Ends the events once the queued ones are read. Call it after the last event was queued.</summary>
    internal void Complete()
    {
        _completed = true;
        WakeConsumer();
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">Another consumer is reading the events.</exception>
    public async IAsyncEnumerator<InputEvent> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        // A second consumer would take the first one's wake-up and leave it waiting.
        if (Interlocked.Exchange(ref _hasConsumer, 1) != 0)
        {
            throw new InvalidOperationException("The input events have one consumer, the engine.");
        }

        try
        {
            while (true)
            {
                while (_entries.TryDequeue(out Entry entry))
                {
                    yield return entry.Event ?? new KeystrokeEvent(entry.Keystroke);
                }

                if (_completed && _entries.IsEmpty)
                {
                    yield break;
                }

                // Publish the wait, then look again: an event queued in between has not seen it.
                var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _ = Interlocked.Exchange(ref _consumerWaiting, waiting);
                if (_entries.IsEmpty && !_completed)
                {
                    await waiting.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            Volatile.Write(ref _hasConsumer, 0);
        }
    }

    private void Add(Entry entry)
    {
        _entries.Enqueue(entry);
        WakeConsumer();
    }

    /// <summary>Wakes a waiting consumer; its continuation runs on the thread pool, never on the hook thread.</summary>
    private void WakeConsumer() => Interlocked.Exchange(ref _consumerWaiting, null)?.TrySetResult();

    /// <summary>A queued keystroke, or another event.</summary>
    private readonly record struct Entry(Keystroke Keystroke, InputEvent? Event);
}
