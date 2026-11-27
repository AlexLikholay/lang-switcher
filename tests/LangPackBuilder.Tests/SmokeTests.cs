using System.Reflection;

namespace LangPackBuilder.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssemblyUnderTestLoads()
    {
        Assembly assembly = Assembly.Load("LangPackBuilder");

        Assert.Equal("LangPackBuilder", assembly.GetName().Name);
    }
}
