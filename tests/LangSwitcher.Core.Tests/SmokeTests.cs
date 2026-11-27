using System.Reflection;

namespace LangSwitcher.Core.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.Core");

        Assert.Equal("LangSwitcher.Core", assembly.GetName().Name);
    }
}
