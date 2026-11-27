using System.Reflection;

namespace LangSwitcher.Architecture.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void AssembliesUnderTestLoad()
    {
        string[] names =
        [
            "LangSwitcher.Platform.Abstractions",
            "LangSwitcher.Core",
            "LangSwitcher.LanguagePacks",
            "LangSwitcher.UserData",
            "LangSwitcher.Platform.Fake",
            "LangSwitcher.Updates",
        ];

        Assert.All(names, name => Assert.Equal(name, Assembly.Load(name).GetName().Name));
    }
}
