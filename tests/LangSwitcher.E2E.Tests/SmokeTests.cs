using System.Reflection;

namespace LangSwitcher.E2E.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssembliesUnderTestLoad()
    {
        string[] names =
        [
            "LangSwitcher.App",
            "LangSwitcher.Platform.Windows",
            "LangSwitcher.Core",
        ];

        Assert.All(names, name => Assert.Equal(name, Assembly.Load(name).GetName().Name));
    }
}
