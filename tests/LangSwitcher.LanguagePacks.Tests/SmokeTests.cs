using System.Reflection;

namespace LangSwitcher.LanguagePacks.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangSwitcher.LanguagePacks");

        Assert.Equal("LangSwitcher.LanguagePacks", assembly.GetName().Name);
    }
}
