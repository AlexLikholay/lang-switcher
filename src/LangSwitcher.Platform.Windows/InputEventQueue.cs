using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Where the hook thread puts the input events for the engine (tickets 011, 012). Keystrokes and held keys are queued
/// as values, so that the hook allocates nothing for them; called on the hook thread only.
/// </summary>
internal interface IInputEventWriter
{
    /// <summary>Queues a keystroke.</summary>
    void Enqueue(Keystroke keystroke);

    /// <summary>Queues a held boundary: <see cref="BoundaryHeld"/>.</summary>
    void EnqueueBoundaryHeld(Keystroke keystroke, GateEpoch epoch);

    /// <summary>Queues a held undo Backspace: <see cref="UndoRequested"/>.</summary>
    void EnqueueUndoRequested(Keystroke keystroke, GateEpoch epoch);

    /// <summary>Queues any other event.</summary>
    void Enqueue(InputEvent inputEvent);
}

/// <summary>
/// The input events of a keyboard source on their way from the hook thread to their one consumer, the engine (ticket
/// 011). Queueing takes no lock and never waits: <see cref="ConcurrentQueue{T}"/> appends with interlocked operations
/// (it locks only to add a segment, while more than 32 events wait), and waking the consumer is one exchange. A
/// keystroke, a held boundary and an undo request are queued as values and become events only when the consumer reads
/// them, so the hook allocates nothing for them.
/// </summary>
internal sealed class InputEventQueue : IAsyncEnumerable<InputEvent>, IInputEventWriter
{
    private readonly ConcurrentQueue<Entry> _entries = new();

    /// <summary>What the consumer waits on while nothing is queued; whoever queues takes it and completes it.</summary>
    private TaskCompletionSource? _consumerWaiting;

    private volatile bool _completed;
    private int _hasConsumer;

    private enum EntryKind
    {
        Keystroke,
        BoundaryHeld,
        UndoRequested,
        Event,
    }

    /// <inheritdoc/>
    public void Enqueue(Keystroke keystroke) => Add(new Entry(EntryKind.Keystroke, keystroke, Epoch: 0, Event: null));

    /// <inheritdoc/>
    public void EnqueueBoundaryHeld(Keystroke keystroke, GateEpoch epoch) =>
        Add(new Entry(EntryKind.BoundaryHeld, keystroke, epoch.Value, Event: null));

    /// <inheritdoc/>
    public void EnqueueUndoRequested(Keystroke keystroke, GateEpoch epoch) =>
        Add(new Entry(EntryKind.UndoRequested, keystroke, epoch.Value, Event: null));

    /// <inheritdoc/>
    public void Enqueue(InputEvent inputEvent) => Add(new Entry(EntryKind.Event, default, Epoch: 0, inputEvent));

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
                    yield return entry.ToEvent();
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

    /// <summary>A queued keystroke, held key or other event.</summary>
    private readonly record struct Entry(EntryKind Kind, Keystroke Keystroke, long Epoch, InputEvent? Event)
    {
        internal InputEvent ToEvent() => Kind switch
        {
            EntryKind.Keystroke => new KeystrokeEvent(Keystroke),
            EntryKind.BoundaryHeld => new BoundaryHeld(Keystroke, new GateEpoch(Epoch)),
            EntryKind.UndoRequested => new UndoRequested(Keystroke, new GateEpoch(Epoch)),
            _ => Event!,
        };
    }
}
