using System.Runtime.CompilerServices;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// Operations of the fake platform that take fake time (a switch latency, a verification delay, a timeout). Each one
/// completes when its time has passed, with its continuations posted rather than run inside the call that moved the
/// clock, as a real platform's completion would come; the keyboard source runs time on after its script until none on
/// its clock is pending (ticket 020).
/// </summary>
internal static class FakeOperations
{
    private static readonly ConditionalWeakTable<FakeTimeProvider, StrongBox<int>> _pending = new();

    /// <summary>Whether an operation on a clock waits for fake time.</summary>
    /// <param name="time">The clock.</param>
    /// <returns><see langword="true"/> while an operation on it is pending.</returns>
    internal static bool ArePending(FakeTimeProvider time) => _pending.TryGetValue(time, out StrongBox<int>? count) && count.Value > 0;

    /// <summary>Answers after a delay of fake time; at once, synchronously, when there is no delay.</summary>
    /// <typeparam name="T">The type of the answer.</typeparam>
    /// <param name="time">The clock.</param>
    /// <param name="delay">How long the operation takes.</param>
    /// <param name="answer">Computes the answer (and does the operation's work) when the delay has passed.</param>
    /// <returns>The answer.</returns>
    internal static Task<T> After<T>(FakeTimeProvider time, TimeSpan delay, Func<T> answer)
    {
        if (delay <= TimeSpan.Zero)
        {
            return Task.FromResult(answer());
        }

        StrongBox<int> pending = _pending.GetValue(time, _ => new StrongBox<int>());
        pending.Value++;
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        ITimer? timer = null;
        timer = time.CreateTimer(
            _ =>
            {
                timer?.Dispose();
                pending.Value--;
                try
                {
                    result.SetResult(answer());
                }
                catch (Exception e)
                {
                    // The operation fails, not the code that moved the clock.
                    result.SetException(e);
                }
            },
            state: null,
            delay,
            Timeout.InfiniteTimeSpan);
        return result.Task;
    }
}
