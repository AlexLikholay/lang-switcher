using LangSwitcher.Tests.Shared;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// Tests that hold a wall-clock budget (ticket 005). xUnit runs a collection without parallelization after the parallel
/// ones, one test at a time, so none of them measures while another test of this project loads the CPU or the memory
/// bus: the lexicon benchmark's 5M-form build ran beside the character model's queries before (p99 32.2 µs against 20 on
/// <c>windows-latest</c>). Ticket 009: and no other test project runs beside them (<see cref="TestRunLock.Alone"/>):
/// <c>dotnet test</c> ran UserData.Tests, Core.Tests or EvalHarness.Tests beside the benchmarks.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection : ICollectionFixture<TimingCollection.SessionAlone>
{
    public const string Name = "Timing";

    /// <summary>Holds the test session alone while the collection runs.</summary>
    public sealed class SessionAlone : IDisposable
    {
        private readonly IDisposable _hold = TestRunLock.Alone();

        public void Dispose() => _hold.Dispose();
    }
}
