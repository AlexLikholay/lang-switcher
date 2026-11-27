using LangSwitcher.Architecture.Tests.Inspection;
using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

/// <summary>
/// Guards against rules that hold vacuously: every "references only / never" rule would pass on an empty graph, and
/// every API rule on an assembly that was not loaded.
/// </summary>
public sealed class InspectionTests
{
    private static readonly string[] _productProjects =
    [
        ProjectNames.PlatformAbstractions,
        ProjectNames.Core,
        ProjectNames.LanguagePacks,
        ProjectNames.UserData,
        ProjectNames.PlatformWindows,
        ProjectNames.PlatformFake,
        ProjectNames.Updates,
        ProjectNames.App,
    ];

    private static readonly string[] _toolProjects = [ProjectNames.LangPackBuilder, ProjectNames.EvalHarness, ProjectNames.LayoutMapDump];

    [Fact]
    public void SolutionGraph_HasExactlyTheProjectsOfArchitectureSection3()
    {
        ProjectGraph graph = ProjectGraph.Solution;

        Assert.Equal(_productProjects.Order(StringComparer.Ordinal), graph.InFolder(ProjectNames.ProductFolder).Select(p => p.Name));
        Assert.Equal(_toolProjects.Order(StringComparer.Ordinal), graph.InFolder(ProjectNames.ToolsFolder).Select(p => p.Name));
    }

    [Fact]
    public void SolutionGraph_SeesTheReferencesOfOsNeutralWindowsOnlyAndToolProjects()
    {
        ProjectGraph graph = ProjectGraph.Solution;

        Assert.Contains(new DeclaredReference(ReferenceKind.Project, ProjectNames.PlatformAbstractions), graph[ProjectNames.Core].References);
        Assert.Contains(new DeclaredReference(ReferenceKind.Project, ProjectNames.PlatformWindows), graph[ProjectNames.App].References);
        Assert.Contains(new DeclaredReference(ReferenceKind.Project, ProjectNames.PlatformWindows), graph[ProjectNames.LayoutMapDump].References);
    }

    [Fact]
    public void EveryProductAssemblyIsLoadedForInspection()
    {
        foreach (string assemblyName in _productProjects)
        {
            CodeUnderTest code = CodeUnderTest.ProductAssembly(assemblyName);

            Assert.Equal(assemblyName, code.Architecture.Assemblies.Single().Name);
        }
    }

    [Fact]
    public void WindowsOnlyAssembliesAreInspectedFromTheirBuildOutput()
    {
        Assert.Equal([ProjectNames.App, ProjectNames.PlatformWindows], SubjectAssemblies.WindowsOnly.Order(StringComparer.Ordinal));
    }
}
