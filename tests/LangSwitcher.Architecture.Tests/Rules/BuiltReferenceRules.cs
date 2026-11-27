using LangSwitcher.Architecture.Tests.Inspection;

namespace LangSwitcher.Architecture.Tests.Rules;

/// <summary>
/// Rules 1 and 2 on the built assemblies. Development-only packages (analyzers, source generators) do not count as
/// references in the project graph; this backstop makes sure no package or build step adds a runtime dependency, which
/// the evaluated project graph alone would not see (for example a reference added by a package's build targets).
/// </summary>
internal static class BuiltReferenceRules
{
    /// <summary>
    /// Assemblies of the .NET shared framework (Microsoft.NETCore.App) this test runs on, which the net10.0 product
    /// assemblies are compiled against.
    /// </summary>
    private static readonly Lazy<HashSet<string>> _sharedFramework = new(() =>
        Directory.EnumerateFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "*.dll")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase));

    public static ArchitectureRule<CodeUnderTest> Rule1 { get; } = new(
        "Rule 1 (built assembly): Platform.Abstractions references no assembly outside the .NET shared framework",
        code => OnlyFrameworkReferences(code));

    public static ArchitectureRule<CodeUnderTest> Rule2 { get; } = new(
        "Rule 2 (built assembly): Core references no assembly outside the .NET shared framework except Platform.Abstractions",
        code => OnlyFrameworkReferences(code, ProjectNames.PlatformAbstractions));

    private static IReadOnlyList<string> OnlyFrameworkReferences(CodeUnderTest code, params string[] allowedAssemblies) =>
    [
        .. code.ReferencedAssemblies()
            .Where(name => !_sharedFramework.Value.Contains(name) && !allowedAssemblies.Contains(name))
            .Select(name => $"{code.Name} references assembly {name}, which is not part of the .NET shared framework"),
    ];
}
