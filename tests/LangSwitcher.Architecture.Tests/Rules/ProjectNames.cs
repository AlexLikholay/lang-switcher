namespace LangSwitcher.Architecture.Tests.Rules;

/// <summary>Projects (and their assemblies) named by the rules of ARCHITECTURE §3 and ADR-0020.</summary>
internal static class ProjectNames
{
    public const string PlatformAbstractions = "LangSwitcher.Platform.Abstractions";
    public const string Core = "LangSwitcher.Core";
    public const string LanguagePacks = "LangSwitcher.LanguagePacks";
    public const string UserData = "LangSwitcher.UserData";
    public const string PlatformWindows = "LangSwitcher.Platform.Windows";
    public const string PlatformFake = "LangSwitcher.Platform.Fake";
    public const string Updates = "LangSwitcher.Updates";
    public const string App = "LangSwitcher.App";
    public const string LangPackBuilder = "LangPackBuilder";
    public const string EvalHarness = "EvalHarness";
    public const string LayoutMapDump = "LayoutMapDump";

    /// <summary>Top-level folder of the product projects ("product projects" in the rules).</summary>
    public const string ProductFolder = "src";

    /// <summary>Top-level folder of the tool projects.</summary>
    public const string ToolsFolder = "tools";
}
