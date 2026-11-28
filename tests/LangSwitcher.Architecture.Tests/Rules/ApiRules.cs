using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Conditions;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using LangSwitcher.Architecture.Tests.Inspection;
using Mono.Cecil;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using GenericParameter = Mono.Cecil.GenericParameter;

namespace LangSwitcher.Architecture.Tests.Rules;

/// <summary>
/// Rules 6–8 of ticket 002, on compiled assemblies. Dependency rules use ArchUnitNET, which sees every type a type
/// uses in signatures, fields, attributes and method bodies (lambdas included). The P/Invoke and public-signature rules
/// read metadata with Mono.Cecil: <c>[DllImport]</c> is a metadata flag rather than an attribute, and "visible
/// signature" needs effective visibility and the full structure of each signature, which ArchUnitNET does not model.
/// </summary>
internal static class ApiRules
{
    /// <summary>File-system entry points of the BCL: everything that opens, enumerates, watches or names files.</summary>
    private static readonly string[] _fileSystemTypes =
    [
        "System.IO.Directory",
        "System.IO.DirectoryInfo",
        "System.IO.DriveInfo",
        "System.IO.File",
        "System.IO.FileInfo",
        "System.IO.FileStream",
        "System.IO.FileStreamOptions",
        "System.IO.FileSystemInfo",
        "System.IO.FileSystemWatcher",
        "System.IO.Path",
        "System.IO.RandomAccess",
        "System.IO.StreamReader",
        "System.IO.StreamWriter",
        "System.IO.Compression.ZipFile",
        "System.IO.Compression.ZipFileExtensions",
        "Microsoft.Win32.SafeHandles.SafeFileHandle",
    ];

    private static readonly string[] _fileSystemNamespaces = ["System.IO.Enumeration", "System.IO.IsolatedStorage"];

    /// <summary>
    /// APIs that run code on another thread. Core has no threads of its own: it runs on the engine actor loop it is
    /// given (ARCHITECTURE §3, §4.1), so pool work items, timers and parallel loops count as creating threads.
    /// </summary>
    private static readonly string[] _threadTypes =
    [
        "System.Threading.Thread",
        "System.Threading.ThreadPool",
        "System.Threading.Timer",
        "System.Threading.Tasks.Parallel",
        "System.Threading.Tasks.TaskFactory",
        "System.Threading.Tasks.TaskFactory`1",
    ];

    private static readonly string[] _threadNamespaces = ["System.Timers"];

    /// <summary>Methods of <see cref="Task"/> that queue work to the thread pool.</summary>
    private static readonly string[] _threadStartingTaskMethods = ["Run", "Start"];

    private static readonly string[] _windowsNamespaces = ["Microsoft.Win32", "Windows", "System.Windows"];

    /// <summary>OS calls that need no P/Invoke declaration of Core's own; the Windows namespaces are added to them.</summary>
    private static readonly string[] _osCallTypes =
    [
        "System.Diagnostics.Process",
        "System.Runtime.InteropServices.Marshal",
        "System.Runtime.InteropServices.NativeLibrary",
    ];

    /// <summary>
    /// Every BCL channel that could carry typed text out of Core: console, trace listeners, event sources, metrics and
    /// activities. Core reports diagnostics only through the IDiagnosticsSink port of Platform.Abstractions (ticket 004; ADR-0011).
    /// </summary>
    private static readonly string[] _outputTypes =
    [
        "System.Console",
        "System.Diagnostics.Activity",
        "System.Diagnostics.ActivitySource",
        "System.Diagnostics.DiagnosticListener",
        "System.Diagnostics.DiagnosticSource",
        "System.Diagnostics.Trace",
        "System.Diagnostics.TraceSource",
    ];

    private static readonly string[] _outputNamespaces = ["System.Diagnostics.Metrics", "System.Diagnostics.Tracing"];

    /// <summary>Native-sized integers: how window, layout and other OS handles travel (HWND, HKL, WPARAM).</summary>
    private static readonly string[] _nativeIntegerTypes = ["System.IntPtr", "System.UIntPtr"];

    /// <summary>Namespaces whose types may not appear in visible signatures: Windows APIs and native interop (handles).</summary>
    private static readonly string[] _forbiddenSignatureNamespaces = [.. _windowsNamespaces, "System.Runtime.InteropServices"];

    public static ArchitectureRule<CodeUnderTest> Rule6Networking { get; } = new(
        "Rule 6: Core uses no System.Net.*",
        code => code.Evaluate(UsesNoSystemNet));

    public static ArchitectureRule<CodeUnderTest> Rule6FileSystem { get; } = new(
        "Rule 6: Core uses no file-system APIs",
        code => code.Evaluate(types => types.Should()
            .NotDependOnAny(TypesNamed(_fileSystemTypes, _fileSystemNamespaces))
            .WithoutRequiringPositiveResults()));

    public static ArchitectureRule<CodeUnderTest> Rule6MemoryMappedFiles { get; } = new(
        "Rule 6: Core uses no memory-mapped-file APIs",
        code => code.Evaluate(types => types.Should()
            .NotDependOnAny(TypesNamed([], ["System.IO.MemoryMappedFiles"]))
            .WithoutRequiringPositiveResults()));

    public static ArchitectureRule<CodeUnderTest> Rule6Threads { get; } = new(
        "Rule 6: Core does not create threads",
        code => code.Evaluate(types => types.Should()
            .NotDependOnAny(TypesNamed(_threadTypes, _threadNamespaces))
            .AndShould().FollowCustomCondition(StartsNoTask, "not call Task.Run or Task.Start")
            .WithoutRequiringPositiveResults()));

    public static ArchitectureRule<CodeUnderTest> Rule6PInvoke { get; } = new(
        "Rule 6: Core has no P/Invoke (DllImport/LibraryImport)",
        code => code.Inspect(PInvokeMethods));

    public static ArchitectureRule<CodeUnderTest> Rule6OsCalls { get; } = new(
        "Rule 6 (extended): Core makes no OS calls outside P/Invoke either: no NativeLibrary, Marshal, Process "
        + "or Microsoft.Win32.*, Windows.*, System.Windows.* types",
        code => code.Evaluate(types => types.Should()
            .NotDependOnAny(TypesNamed(_osCallTypes, _windowsNamespaces))
            .WithoutRequiringPositiveResults()));

    public static ArchitectureRule<CodeUnderTest> Rule6Output { get; } = new(
        "Rule 6 (extended): Core writes no console, trace or telemetry output",
        code => code.Evaluate(types => types.Should()
            .NotDependOnAny(TypesNamed(_outputTypes, _outputNamespaces))
            .WithoutRequiringPositiveResults()));

    /// <summary>Applies to every src assembly given; the one named <see cref="ProjectNames.Updates"/> is exempt.</summary>
    public static ArchitectureRule<IReadOnlyList<CodeUnderTest>> Rule7 { get; } = new(
        "Rule 7: only Updates uses System.Net.* among src assemblies",
        assemblies => [.. assemblies.Where(code => code.Name != ProjectNames.Updates).SelectMany(code => code.Evaluate(UsesNoSystemNet))]);

    public static ArchitectureRule<CodeUnderTest> Rule8 { get; } = new(
        "Rule 8: public/protected signatures expose no native handles (IntPtr/nint, UIntPtr/nuint, pointers, "
        + "System.Runtime.InteropServices.* types) and no types from Microsoft.Win32.*, Windows.* or System.Windows.*",
        code => code.Inspect(VisibleSignatureViolations));

    private static IArchRule UsesNoSystemNet(GivenTypesConjunction types) => types.Should()
        .NotDependOnAny(TypesNamed([], ["System.Net"]))
        .WithoutRequiringPositiveResults();

    /// <summary>Referenced types (not only loaded ones) with one of these full names or in one of these namespaces or below.</summary>
    private static IObjectProvider<IType> TypesNamed(IEnumerable<string> fullNames, IEnumerable<string> namespaces)
    {
        GivenTypesThat that = Types(includeReferenced: true).That();
        GivenTypesConjunction? selection = null;
        foreach (string fullName in fullNames)
        {
            selection = selection is null ? that.HaveFullName(fullName) : selection.Or().HaveFullName(fullName);
        }

        foreach (string namespaceName in namespaces)
        {
            selection = selection is null ? that.ResideInNamespaceOrBelow(namespaceName) : selection.Or().ResideInNamespaceOrBelow(namespaceName);
        }

        return selection ?? throw new ArgumentException("No type names or namespaces given.");
    }

    private static ConditionResult StartsNoTask(IType type)
    {
        string[] calls =
        [
            .. type.Dependencies
                .OfType<MethodCallDependency>()
                .Where(call => call.TargetMember.DeclaringType.FullName == "System.Threading.Tasks.Task")
                .Select(call => MethodName(call.TargetMember))
                .Where(_threadStartingTaskMethods.Contains)
                .Distinct()
                .Order(StringComparer.Ordinal)
                .Select(method => $"System.Threading.Tasks.Task.{method}"),
        ];

        return new ConditionResult(type, calls.Length == 0, "does call " + string.Join(" and ", calls));
    }

    /// <summary>The bare name of a method member ("Run" for "Run`1(System.Func`1&lt;!!0&gt;)").</summary>
    private static string MethodName(IMember member) => member.Name.Split('(', '`')[0];

    private static IEnumerable<string> PInvokeMethods(TypeDefinition type)
    {
        foreach (MethodDefinition method in type.Methods)
        {
            CustomAttribute? libraryImport = method.CustomAttributes
                .FirstOrDefault(a => a.AttributeType.FullName == "System.Runtime.InteropServices.LibraryImportAttribute");

            if (libraryImport is not null)
            {
                yield return $"{MetadataNames.FullNameOf(type)}.{method.Name} is a P/Invoke: [LibraryImport(\"{libraryImport.ConstructorArguments[0].Value}\")]";
            }
            else if (method.IsPInvokeImpl)
            {
                yield return $"{MetadataNames.FullNameOf(type)}.{method.Name} is a P/Invoke: [DllImport(\"{method.PInvokeInfo?.Module.Name}\")]";
            }
        }
    }

    /// <summary>
    /// Forbidden types in the signatures visible outside the assembly: base type, interfaces and generic constraints of
    /// visible types; type, parameter and constraint types of their public, protected and protected internal members.
    /// </summary>
    private static IEnumerable<string> VisibleSignatureViolations(TypeDefinition type)
    {
        if (!IsVisible(type))
        {
            yield break;
        }

        string name = MetadataNames.FullNameOf(type);
        var exposures = new List<(string Where, TypeReference Type)>();

        if (type.BaseType is not null)
        {
            exposures.Add(("its base type", type.BaseType));
        }

        exposures.AddRange(type.Interfaces.Select(i => ("an interface", i.InterfaceType)));
        exposures.AddRange(Constraints(type.GenericParameters));

        foreach (FieldDefinition field in type.Fields.Where(f => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly))
        {
            exposures.Add(($"field {field.Name}", field.FieldType));
        }

        foreach (PropertyDefinition property in type.Properties.Where(p => IsVisible(p.GetMethod) || IsVisible(p.SetMethod)))
        {
            exposures.Add(($"property {property.Name}", property.PropertyType));
            exposures.AddRange(property.Parameters.Select(p => ($"property {property.Name}", p.ParameterType)));
        }

        foreach (EventDefinition @event in type.Events.Where(e => IsVisible(e.AddMethod) || IsVisible(e.RemoveMethod)))
        {
            exposures.Add(($"event {@event.Name}", @event.EventType));
        }

        foreach (MethodDefinition method in type.Methods.Where(m => IsVisible(m) && !m.IsGetter && !m.IsSetter && !m.IsAddOn && !m.IsRemoveOn))
        {
            // A delegate's runtime-provided constructor is (object, IntPtr) by definition; its Invoke signature is checked.
            if (method.IsConstructor && method.IsRuntime && type.BaseType?.FullName == "System.MulticastDelegate")
            {
                continue;
            }

            exposures.Add(($"method {method.Name} (return type)", method.ReturnType));
            exposures.AddRange(method.Parameters.Select(p => ($"method {method.Name} (parameter {p.Name})", p.ParameterType)));
            exposures.AddRange(Constraints(method.GenericParameters).Select(c => ($"method {method.Name} ({c.Where})", c.Type)));
        }

        foreach ((string where, TypeReference exposed) in exposures)
        {
            foreach (string forbidden in ForbiddenTypesIn(exposed).Distinct())
            {
                yield return $"{name} exposes {forbidden} in {where}";
            }
        }
    }

    private static IEnumerable<(string Where, TypeReference Type)> Constraints(IEnumerable<GenericParameter> parameters) =>
        parameters.SelectMany(p => p.Constraints.Select(c => ($"the constraint on {p.Name}", c.ConstraintType)));

    private static bool IsVisible(TypeDefinition type) => type.IsNested
        ? (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamilyOrAssembly) && IsVisible(type.DeclaringType)
        : type.IsPublic;

    private static bool IsVisible(MethodDefinition? method) =>
        method is not null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);

    /// <summary>Forbidden types anywhere in a type reference: generic arguments, element types, pointers.</summary>
    private static IEnumerable<string> ForbiddenTypesIn(TypeReference type)
    {
        switch (type)
        {
            case GenericInstanceType generic:
                return ForbiddenTypesIn(generic.ElementType).Concat(generic.GenericArguments.SelectMany(ForbiddenTypesIn));
            case FunctionPointerType:
                return ["a function pointer"];
            case PointerType pointer:
                return [MetadataNames.FullNameOf(pointer), .. ForbiddenTypesIn(pointer.ElementType)];
            case TypeSpecification specification:
                // Arrays, by-ref, pinned and modified types; modreq/modopt markers (e.g. InAttribute) are not part of the API.
                return ForbiddenTypesIn(specification.ElementType);
            case GenericParameter:
                return [];
            default:
                return IsForbidden(type) ? [MetadataNames.FullNameOf(type)] : [];
        }
    }

    private static bool IsForbidden(TypeReference type)
    {
        string namespaceName = MetadataNames.NamespaceOf(type);
        return _nativeIntegerTypes.Contains(type.FullName)
            || _forbiddenSignatureNamespaces.Any(root => MetadataNames.IsInNamespace(namespaceName, root));
    }
}
