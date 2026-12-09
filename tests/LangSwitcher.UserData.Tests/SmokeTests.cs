using System.Reflection;

namespace LangSwitcher.UserData.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.UserData");

        Assert.Equal("LangSwitcher.UserData", assembly.GetName().Name);
    }
}
