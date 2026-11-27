using System.Reflection;

namespace LangSwitcher.Platform.Fake.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.Platform.Fake");

        Assert.Equal("LangSwitcher.Platform.Fake", assembly.GetName().Name);
    }
}
