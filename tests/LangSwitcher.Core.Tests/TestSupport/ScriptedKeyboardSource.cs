using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A stub <see cref="IKeyboardSource"/> that replays a script of input events to the engine, then ends them (so the
/// engine stops), waits for cancellation or fails. Records every opening and arming with its thread.
/// </summary>
/// <param name="script">The input events, in order.</param>
internal sealed class ScriptedKeyboardSource(IReadOnlyList<InputEvent> script) : IKeyboardSource
{
    /// <summary>Deliver each event from a thread-pool thread, as the hook's queue does, instead of synchronously.</summary>
    internal bool DeliversFromOtherThreads { get; init; }

    /// <summary>After the script, keep the events open until the engine cancels them, instead of ending them.</summary>
    internal bool WaitsForCancellationAfterTheScript { get; init; }

    /// <summary>After the script, fail with this exception instead of ending the events.</summary>
    internal Exception? FailsAfterTheScript { get; init; }

    /// <summary>Every <see cref="OpenGate"/> call, with its thread.</summary>
    internal ConcurrentQueue<(GateRelease Release, int ThreadId)> Openings { get; } = new();

    /// <summary>Every <see cref="SetArming"/> call, with its thread.</summary>
    internal ConcurrentQueue<(GateArming Arming, int ThreadId)> Armings { get; } = new();

    /// <summary>The threads the events were delivered from.</summary>
    internal ConcurrentQueue<int> DeliveryThreads { get; } = new();

    /// <summary>Whether the engine stopped reading the events (they ended, failed or were cancelled).</summary>
    internal bool EventsDisposed { get; private set; }

    public IAsyncEnumerable<InputEvent> Events => Deliver();

    /// <summary>The releases of <see cref="Openings"/>, in order.</summary>
    internal GateRelease[] Releases => [.. Openings.Select(opening => opening.Release)];

    public void SetArming(GateArming arming) => Armings.Enqueue((arming, Environment.CurrentManagedThreadId));

    public void OpenGate(GateRelease release) => Openings.Enqueue((release, Environment.CurrentManagedThreadId));

    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings)
    {
    }

    private async IAsyncEnumerable<InputEvent> Deliver([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            foreach (InputEvent inputEvent in script)
            {
                if (DeliversFromOtherThreads)
                {
                    await Task.Delay(1, cancellationToken).ConfigureAwait(false);
                }

                DeliveryThreads.Enqueue(Environment.CurrentManagedThreadId);
                yield return inputEvent;
            }

            if (FailsAfterTheScript is not null)
            {
                throw FailsAfterTheScript;
            }

            if (WaitsForCancellationAfterTheScript)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            EventsDisposed = true;
        }
    }
}
