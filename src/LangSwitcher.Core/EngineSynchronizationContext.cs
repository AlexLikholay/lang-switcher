using System.Collections.Concurrent;

namespace LangSwitcher.Core;

/// <summary>
/// The single-threaded continuation context of the engine thread (CONTEXT: engine thread, ticket 014): work posted
/// from any thread, such as the continuation of an awaited port call, runs on the thread that pumps the context, in the
/// order it was posted. Core creates no thread (ARCHITECTURE §3): the host's thread pumps it.
/// </summary>
internal sealed class EngineSynchronizationContext : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _work = new();

    // One permit per posted callback, and one when the pumped task completes. Never disposed: a port call that
    // completes after the engine stopped may still post here, from any thread, and must not fail there.
    private readonly SemaphoreSlim _pending = new(initialCount: 0);

    /// <inheritdoc/>
    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        _work.Enqueue((d, state));
        _ = _pending.Release();
    }

    /// <summary>Not supported: no thread waits for the engine thread, so that nothing can block on a busy engine.</summary>
    /// <param name="d">The callback.</param>
    /// <param name="state">Its state.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void Send(SendOrPostCallback d, object? state) =>
        throw new NotSupportedException("Work is posted to the engine thread, never sent: nothing waits for the engine.");

    /// <summary>The context itself: a copy that posted elsewhere would run engine work off the engine thread.</summary>
    /// <returns>This context.</returns>
    public override SynchronizationContext CreateCopy() => this;

    /// <summary>Runs the posted work on the calling thread until <paramref name="task"/> has completed.</summary>
    /// <param name="task">The work's own task: the engine loop, whose continuations are posted here.</param>
    /// <exception cref="Exception">Whatever a posted callback throws (an async method's continuation throws nothing).</exception>
    internal void RunUntilCompleted(Task task)
    {
        if (task.IsCompleted)
        {
            return;
        }

        task.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(() => _ = _pending.Release());
        while (true)
        {
            _pending.Wait();
            if (_work.TryDequeue(out (SendOrPostCallback Callback, object? State) work))
            {
                work.Callback(work.State);
            }
            else if (task.IsCompleted)
            {
                // Every Post queues its work before its permit, so a permit without work is the task's.
                return;
            }
        }
    }
}
