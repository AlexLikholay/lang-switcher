using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>A stub <see cref="ITextInjector"/> with a fixed outcome; records every plan with its closing and thread.</summary>
internal sealed class StubTextInjector : ITextInjector
{
    /// <summary>The outcome of every plan.</summary>
    internal InjectionStatus Status { get; init; } = InjectionStatus.Applied;

    /// <summary>Complete each plan on a thread-pool thread instead of synchronously.</summary>
    internal bool CompletesOnOtherThreads { get; init; }

    /// <summary>Runs inside every <see cref="ApplyAsync"/> call, before it completes (ticket 015: lets time pass).</summary>
    internal Action? WhileApplying { get; init; }

    /// <summary>Every <see cref="ApplyAsync"/> call, with its thread.</summary>
    internal ConcurrentQueue<(ReplacementPlan Plan, GateEpoch? HeldGate, int ThreadId)> Applied { get; } = new();

    /// <summary>The threads the plans completed on.</summary>
    internal ConcurrentQueue<int> CompletionThreads { get; } = new();

    /// <summary>The plans of <see cref="Applied"/>, in order.</summary>
    internal ReplacementPlan[] Plans => [.. Applied.Select(call => call.Plan)];

    public async Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
    {
        Applied.Enqueue((plan, heldGate, Environment.CurrentManagedThreadId));
        WhileApplying?.Invoke();
        if (CompletesOnOtherThreads)
        {
            await Task.Delay(1).ConfigureAwait(false);
        }

        CompletionThreads.Enqueue(Environment.CurrentManagedThreadId);

        // A press and a release for each Backspace, each UTF-16 unit of the text and the boundary (ticket 013).
        int events = 2 * (plan.Backspaces + plan.Text.Length + (plan.Boundary == BoundaryKind.None ? 0 : 1));
        return Status switch
        {
            InjectionStatus.Applied => new InjectionResult(Status, events, events),
            InjectionStatus.Partial => new InjectionResult(Status, events, 1),
            _ => new InjectionResult(Status, events, 0),
        };
    }
}
