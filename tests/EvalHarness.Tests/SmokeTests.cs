using System.Reflection;

namespace EvalHarness.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("EvalHarness");

        Assert.Equal("EvalHarness", assembly.GetName().Name);
    }
}
