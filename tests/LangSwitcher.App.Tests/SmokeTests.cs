using System.Reflection;

namespace LangSwitcher.App.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.App");

        Assert.Equal("LangSwitcher.App", assembly.GetName().Name);
    }
}
