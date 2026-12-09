namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// Tests that hold a wall-clock budget (ticket 005). xUnit runs a collection without parallelization after the parallel
/// ones, one test at a time, so none of them measures while another test of this project loads the CPU or the memory
/// bus: the lexicon benchmark's 5M-form build ran beside the character model's queries before (p99 32.2 µs against 20 on
/// <c>windows-latest</c>).
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection
{
    public const string Name = "Timing";
}
