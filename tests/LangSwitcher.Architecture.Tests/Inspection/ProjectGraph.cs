using System.Reflection;

namespace LangSwitcher.Architecture.Tests.Inspection;

/// <summary>Kind of a reference declared in a project file.</summary>
internal enum ReferenceKind
{
    Project,
    Package,
    Assembly,
}

/// <summary>
/// A reference as declared in a project file, after MSBuild evaluation. SDK-implicit packages and development-only
/// packages (<c>PrivateAssets="all"</c>: analyzers, source generators) are excluded: they add no dependency to the
/// built assembly, which BuiltReferenceRules checks separately.
/// </summary>
internal sealed record DeclaredReference(ReferenceKind Kind, string Name)
{
    public string Describe() => $"{Kind.ToString().ToLowerInvariant()} {Name}";
}

/// <summary>A project of a graph: its name, top-level folder (<c>src</c> or <c>tools</c>) and declared references.</summary>
internal sealed record ProjectNode(string Name, string Folder, IReadOnlyList<DeclaredReference> References);

/// <summary>A project that a project depends on, directly or through the projects listed in <see cref="Via"/>.</summary>
internal sealed record ProjectDependency(string Name, IReadOnlyList<string> Via)
{
    public string Describe() => Via.Count == 0 ? $"project {Name}" : $"project {Name} (via {string.Join(" -> ", Via)})";
}

/// <summary>
/// The declared project graph, as MSBuild evaluated it at build time (ArchitectureSubjects.targets). Evaluation
/// includes items added by Directory.Build.props/targets and honours conditions, so what is checked is what builds.
/// </summary>
internal sealed class ProjectGraph
{
    private static readonly Lazy<ProjectGraph> _solution = new(() => Load("solution", "SolutionProjectGraph.tsv"));
    private static readonly Lazy<ProjectGraph> _fixture = new(() => Load("fixture", "FixtureProjectGraph.tsv"));

    private readonly string _source;
    private readonly Dictionary<string, ProjectNode> _projects;

    private ProjectGraph(string source, Dictionary<string, ProjectNode> projects)
    {
        _source = source;
        _projects = projects;
    }

    /// <summary>The <c>src</c> and <c>tools</c> projects of the solution.</summary>
    public static ProjectGraph Solution => _solution.Value;

    /// <summary>The deliberate-violation fixture under <c>Fixtures/ProjectGraph</c>.</summary>
    public static ProjectGraph Fixture => _fixture.Value;

    public ProjectNode this[string name] => _projects.TryGetValue(name, out ProjectNode? node)
        ? node
        : throw new InvalidOperationException(
            $"Project '{name}' is not in the {_source} project graph (projects: {string.Join(", ", _projects.Keys.Order(StringComparer.Ordinal))}).");

    public IEnumerable<ProjectNode> InFolder(string folder) =>
        _projects.Values.Where(p => p.Folder == folder).OrderBy(p => p.Name, StringComparer.Ordinal);

    /// <summary>
    /// Every project <paramref name="name"/> depends on, directly or transitively (SDK project references are
    /// transitive), each with the shortest chain of intermediate projects. An assembly reference whose name is a
    /// project of this graph counts as a dependency on that project.
    /// </summary>
    public IReadOnlyList<ProjectDependency> DependenciesOf(string name)
    {
        var result = new List<ProjectDependency>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { this[name].Name };
        var queue = new Queue<(string Name, IReadOnlyList<string> Via)>();
        queue.Enqueue((name, []));

        while (queue.Count > 0)
        {
            (string current, IReadOnlyList<string> via) = queue.Dequeue();
            if (!_projects.TryGetValue(current, out ProjectNode? node))
            {
                continue;
            }

            IEnumerable<string> next = node.References
                .Where(r => r.Kind == ReferenceKind.Project || (r.Kind == ReferenceKind.Assembly && _projects.ContainsKey(r.Name)))
                .Select(r => r.Name);

            foreach (string dependency in next)
            {
                if (!visited.Add(dependency))
                {
                    continue;
                }

                result.Add(new ProjectDependency(dependency, via));
                queue.Enqueue((dependency, [.. via, dependency]));
            }
        }

        return result;
    }

    public override string ToString() => $"the {_source} project graph";

    private static ProjectGraph Load(string source, string resourceName)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' is missing; it is written by ArchitectureSubjects.targets.");
        using var reader = new StreamReader(stream);
        return Parse(source, reader);
    }

    /// <summary>
    /// Parses the manifest written by ArchitectureSubjects.targets: a <c>#root</c> line with the graph root, then one
    /// tab-separated line per item: kind (<c>Self</c>, <c>Project</c>, <c>Package</c>, <c>Assembly</c>), the full path
    /// of the declaring project, the item identity (a full path for projects), and its <c>IsImplicitlyDefined</c> and
    /// <c>PrivateAssets</c> values.
    /// </summary>
    private static ProjectGraph Parse(string source, TextReader reader)
    {
        string? root = null;
        var references = new Dictionary<string, List<DeclaredReference>>(StringComparer.Ordinal);
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);

        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            if (line.Length == 0)
            {
                continue;
            }

            string[] fields = line.Split('\t');
            if (fields[0] == "#root")
            {
                root = fields[1];
                continue;
            }

            if (root is null || fields.Length < 3)
            {
                throw new FormatException($"Unexpected line in {source}: '{line}'.");
            }

            string projectName = Path.GetFileNameWithoutExtension(fields[1]);
            string relativePath = Path.GetRelativePath(root, fields[1]).Replace('\\', '/');
            if (paths.TryGetValue(projectName, out string? knownPath) && knownPath != relativePath)
            {
                throw new InvalidOperationException($"Two projects named '{projectName}' in {source}: {knownPath} and {relativePath}.");
            }

            paths[projectName] = relativePath;
            List<DeclaredReference> declared = references.TryGetValue(projectName, out List<DeclaredReference>? list)
                ? list
                : references[projectName] = [];

            bool isImplicit = fields.Length > 3 && string.Equals(fields[3].Trim(), "true", StringComparison.OrdinalIgnoreCase);
            bool isDevelopmentOnly = fields.Length > 4 && string.Equals(fields[4].Trim(), "all", StringComparison.OrdinalIgnoreCase);
            switch (fields[0])
            {
                case "Self":
                    break;
                case "Project":
                    declared.Add(new DeclaredReference(ReferenceKind.Project, Path.GetFileNameWithoutExtension(fields[2])));
                    break;
                case "Package" when !isImplicit && !isDevelopmentOnly:
                    declared.Add(new DeclaredReference(ReferenceKind.Package, fields[2]));
                    break;
                case "Package":
                    break;
                case "Assembly":
                    declared.Add(new DeclaredReference(ReferenceKind.Assembly, fields[2].Split(',')[0].Trim()));
                    break;
                default:
                    throw new FormatException($"Unknown reference kind '{fields[0]}' in {source}.");
            }
        }

        // Project file names may differ in case from a reference's path on Windows: use each project's own name.
        var canonical = references.Keys.ToDictionary(name => name, StringComparer.OrdinalIgnoreCase);
        DeclaredReference Canonicalize(DeclaredReference reference) =>
            reference.Kind != ReferenceKind.Package && canonical.TryGetValue(reference.Name, out string? name)
                ? reference with { Name = name }
                : reference;

        var projects = references.ToDictionary(
            entry => entry.Key,
            entry => new ProjectNode(entry.Key, paths[entry.Key].Split('/')[0], [.. entry.Value.Select(Canonicalize)]),
            StringComparer.Ordinal);
        return new ProjectGraph(source, projects);
    }
}
