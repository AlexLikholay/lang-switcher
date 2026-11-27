using System.Reflection;

namespace LangSwitcher.Platform.Windows.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.Platform.Windows");

        Assert.Equal("LangSwitcher.Platform.Windows", assembly.GetName().Name);
    }
}
