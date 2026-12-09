using System.Runtime.ExceptionServices;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>A thread of its own that a test gives the engine, as the host does (ARCHITECTURE §4.1).</summary>
internal sealed class EngineThread
{
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

    private readonly Thread _thread;
    private Exception? _failure;

    private EngineThread(Engine engine, CancellationToken cancellationToken)
    {
        _thread = new Thread(() =>
        {
            try
            {
                engine.Run(cancellationToken);
            }
            catch (Exception e)
            {
                _failure = e;
            }
        })
        {
            IsBackground = true,
            Name = "Engine (test)",
        };
    }

    /// <summary>The managed id of the engine thread.</summary>
    internal int ManagedThreadId => _thread.ManagedThreadId;

    /// <summary>Runs the engine on a new thread.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="cancellationToken">Stops the engine.</param>
    internal static EngineThread Start(Engine engine, CancellationToken cancellationToken = default)
    {
        var thread = new EngineThread(engine, cancellationToken);
        thread._thread.Start();
        return thread;
    }

    /// <summary>Runs the engine on a new thread until it stops, and rethrows what <see cref="Engine.Run"/> threw.</summary>
    /// <param name="engine">The engine.</param>
    /// <returns>The managed id of the engine thread.</returns>
    internal static int RunUntilStopped(Engine engine)
    {
        EngineThread thread = Start(engine);
        thread.Join();
        return thread.ManagedThreadId;
    }

    /// <summary>Waits until <see cref="Engine.Run"/> returns, and rethrows what it threw.</summary>
    /// <remarks>
    /// When it does not stop in time, the message gives the thread pool's state (ticket 006: once in 100 runs on
    /// <c>windows-latest</c>, beside the other tests): the stubs complete their port calls and deliver their events on pool
    /// threads, so a starved pool would hold the engine up.
    /// </remarks>
    internal void Join()
    {
        Assert.True(
            _thread.Join(_stopTimeout),
            $"The engine did not stop within {_stopTimeout}. Thread pool: {ThreadPool.ThreadCount} threads, "
            + $"{ThreadPool.PendingWorkItemCount} work items pending, {ThreadPool.CompletedWorkItemCount} completed.");
        if (_failure is not null)
        {
            ExceptionDispatchInfo.Capture(_failure).Throw();
        }
    }
}
