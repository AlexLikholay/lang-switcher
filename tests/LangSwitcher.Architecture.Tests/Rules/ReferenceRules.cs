using LangSwitcher.Architecture.Tests.Inspection;

namespace LangSwitcher.Architecture.Tests.Rules;

/// <summary>
/// Rules 1–5 and 9 of ticket 002, on the references declared by the src and tools projects. Project references are
/// followed transitively, as SDK projects do: a project references everything its references reference.
/// </summary>
internal static class ReferenceRules
{
    private static readonly string[] _referencedOnlyByApp =
        [ProjectNames.PlatformWindows, ProjectNames.LanguagePacks, ProjectNames.UserData, ProjectNames.Updates];

    public static ArchitectureRule<ProjectGraph> Rule1 { get; } = new(
        "Rule 1: Platform.Abstractions references no project and no third-party package",
        graph => [.. OnlyReferences(graph, ProjectNames.PlatformAbstractions, allowedProjects: [], allowOtherReferences: false)]);

    public static ArchitectureRule<ProjectGraph> Rule2 { get; } = new(
        "Rule 2: Core references only Platform.Abstractions",
        graph =>
        [
            .. OnlyReferences(graph, ProjectNames.Core, allowedProjects: [ProjectNames.PlatformAbstractions], allowOtherReferences: false),
        ]);

    /// <summary>Packages and other non-product references are allowed ("among product projects").</summary>
    public static ArchitectureRule<ProjectGraph> Rule3 { get; } = new(
        "Rule 3: LanguagePacks and UserData reference only Core (+ transitively Platform.Abstractions) among product projects",
        graph =>
        [
            .. OnlyReferences(graph, ProjectNames.LanguagePacks, allowedProjects: [ProjectNames.Core, ProjectNames.PlatformAbstractions], allowOtherReferences: true),
            .. OnlyReferences(graph, ProjectNames.UserData, allowedProjects: [ProjectNames.Core, ProjectNames.PlatformAbstractions], allowOtherReferences: true),
        ]);

    public static ArchitectureRule<ProjectGraph> Rule4 { get; } = new(
        "Rule 4: Platform.Windows references only Platform.Abstractions; never Core",
        graph =>
        [
            .. OnlyReferences(graph, ProjectNames.PlatformWindows, allowedProjects: [ProjectNames.PlatformAbstractions], allowOtherReferences: false),
        ]);

    /// <summary>Applies to the product (src) projects; tools are covered by rule 9 (ARCHITECTURE §3 graph).</summary>
    public static ArchitectureRule<ProjectGraph> Rule5 { get; } = new(
        "Rule 5: only App references Platform.Windows, LanguagePacks, UserData and Updates; App never references Platform.Fake",
        graph =>
        [
            .. graph.InFolder(ProjectNames.ProductFolder)
                .Where(project => project.Name != ProjectNames.App)
                .SelectMany(project => NeverReferences(graph, project.Name, _referencedOnlyByApp)),
            .. NeverReferences(graph, ProjectNames.App, ProjectNames.PlatformFake),
        ]);

    public static ArchitectureRule<ProjectGraph> Rule9 { get; } = new(
        "Rule 9: LangPackBuilder and EvalHarness do not reference Platform.Windows",
        graph =>
        [
            .. NeverReferences(graph, ProjectNames.LangPackBuilder, ProjectNames.PlatformWindows),
            .. NeverReferences(graph, ProjectNames.EvalHarness, ProjectNames.PlatformWindows),
        ]);

    /// <summary>
    /// <paramref name="project"/> depends on no project outside <paramref name="allowedProjects"/>; unless
    /// <paramref name="allowOtherReferences"/>, it also declares no package and no plain assembly reference.
    /// </summary>
    private static IEnumerable<string> OnlyReferences(
        ProjectGraph graph,
        string project,
        IReadOnlyCollection<string> allowedProjects,
        bool allowOtherReferences)
    {
        foreach (ProjectDependency dependency in graph.DependenciesOf(project))
        {
            if (!allowedProjects.Contains(dependency.Name))
            {
                yield return $"{project} references {dependency.Describe()}";
            }
        }

        if (allowOtherReferences)
        {
            yield break;
        }

        foreach (DeclaredReference reference in graph[project].References.Where(r => r.Kind != ReferenceKind.Project))
        {
            yield return $"{project} references {reference.Describe()}";
        }
    }

    private static IEnumerable<string> NeverReferences(ProjectGraph graph, string project, params string[] forbiddenProjects) =>
        graph.DependenciesOf(project)
            .Where(dependency => forbiddenProjects.Contains(dependency.Name))
            .Select(dependency => $"{project} references {dependency.Describe()}");
}
