namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Tests that hold a wall-clock budget (ticket 008, as LanguagePacks' timing tests since ticket 005). xUnit runs a
/// collection without parallelization after the parallel ones, one test at a time, so none of them measures while
/// another test of this project loads the CPU: <c>NonBlockingTests</c> measured beside the migration, transfer and
/// concurrency tests (four threads of <c>Parallel.For</c> on a runner of four CPUs) before.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection
{
    public const string Name = "Timing";
}
