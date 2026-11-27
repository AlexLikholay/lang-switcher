using System.Reflection;

namespace LangSwitcher.Updates.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.Updates");

        Assert.Equal("LangSwitcher.Updates", assembly.GetName().Name);
    }
}
