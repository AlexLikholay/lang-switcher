using Xunit.Sdk;
using Xunit.v3;

// ArchUnitNET keeps static caches of loaded architectures and rule evaluations; run these quick tests one at a time
// rather than rely on those caches being safe for concurrent use.
[assembly: Parallelization(Mode = ParallelMode.None)]
