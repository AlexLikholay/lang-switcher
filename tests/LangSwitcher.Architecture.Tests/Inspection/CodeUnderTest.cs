using System.Collections.Concurrent;
using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.Loader;
using Mono.Cecil;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using ArchitectureModel = ArchUnitNET.Domain.Architecture;

namespace LangSwitcher.Architecture.Tests.Inspection;

/// <summary>
/// Code an API rule inspects: a whole product assembly, or one fixture namespace of this test assembly. Assemblies
/// are read as metadata (ArchUnitNET and Mono.Cecil), never loaded for execution, so Windows-only ones work on Linux.
/// </summary>
internal sealed class CodeUnderTest
{
    private static readonly ConcurrentDictionary<string, Lazy<ArchitectureModel>> _architectures = new(StringComparer.Ordinal);

    private readonly string _assemblyPath;

    /// <summary>When set, only types in this namespace or below are inspected.</summary>
    private readonly string? _namespace;

    private CodeUnderTest(string name, string assemblyPath, string? @namespace)
    {
        Name = name;
        _assemblyPath = assemblyPath;
        _namespace = @namespace;
    }

    /// <summary>Assembly name, or the fixture namespace.</summary>
    public string Name { get; }

    /// <summary>A built product assembly.</summary>
    public static CodeUnderTest ProductAssembly(string assemblyName) =>
        new(assemblyName, SubjectAssemblies.PathOf(assemblyName), null);

    /// <summary>
    /// The deliberate-violation fixtures in one namespace of this test assembly, optionally standing for the product
    /// assembly <paramref name="standsFor"/> (for rules that treat one assembly differently, such as rule 7).
    /// </summary>
    public static CodeUnderTest Fixture(string @namespace, string? standsFor = null) =>
        new(standsFor ?? @namespace, typeof(CodeUnderTest).Assembly.Location, @namespace);

    /// <summary>This whole test assembly: a fixture for assembly-level checks, as it references xUnit, ArchUnitNET and Mono.Cecil.</summary>
    public static CodeUnderTest TestAssembly() =>
        new(typeof(CodeUnderTest).Assembly.GetName().Name!, typeof(CodeUnderTest).Assembly.Location, null);

    /// <summary>The single assembly this code lives in, as ArchUnitNET models it.</summary>
    public ArchitectureModel Architecture => _architectures
        .GetOrAdd(_assemblyPath, path => new Lazy<ArchitectureModel>(() => new ArchLoader()
            .LoadFilteredDirectory(Path.GetDirectoryName(path)!, Path.GetFileName(path), SearchOption.TopDirectoryOnly)
            .Build()))
        .Value;

    /// <summary>
    /// Evaluates an ArchUnitNET rule over this code's types and returns the description of each violation. Product
    /// assemblies may have no types yet (M0 skeleton), so a rule over an empty set holds; the inspection tests make
    /// sure every assembly is actually loaded.
    /// </summary>
    public IReadOnlyList<string> Evaluate(Func<GivenTypesConjunction, IArchRule> rule)
    {
        ArchitectureModel architecture = Architecture;
        GivenTypesConjunction types = _namespace is null
            ? Types().That().ResideInAssembly(architecture.Assemblies.Single().FullName)
            : Types().That().ResideInNamespaceOrBelow(_namespace);

        return [.. rule(types).Evaluate(architecture).Where(result => !result.Passed).Select(result => result.Description)];
    }

    /// <summary>Runs <paramref name="check"/> on every type of this code read with Mono.Cecil, nested ones included.</summary>
    public IReadOnlyList<string> Inspect(Func<TypeDefinition, IEnumerable<string>> check)
    {
        using ModuleDefinition module = ReadModule();
        return [.. module.GetTypes().Where(IsInScope).SelectMany(check)];
    }

    /// <summary>The names of the assemblies this code's assembly references (its AssemblyRef table).</summary>
    public IReadOnlyList<string> ReferencedAssemblies()
    {
        using ModuleDefinition module = ReadModule();
        return [.. module.AssemblyReferences.Select(reference => reference.Name)];
    }

    public override string ToString() => Name;

    private ModuleDefinition ReadModule() => ModuleDefinition.ReadModule(
        _assemblyPath,
        new ReaderParameters { ReadingMode = ReadingMode.Immediate, ReadSymbols = false });

    private bool IsInScope(TypeDefinition type) =>
        _namespace is null || MetadataNames.IsInNamespace(MetadataNames.NamespaceOf(type), _namespace);
}
