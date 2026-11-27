using System.Reflection;

namespace LangSwitcher.Architecture.Tests.Inspection;

/// <summary>Locates the built product assemblies that the API rules inspect.</summary>
internal static class SubjectAssemblies
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> _windowsOnly = new(LoadWindowsOnly);

    /// <summary>Names of the Windows-only (net10.0-windows) assemblies, inspected from their own build output.</summary>
    public static IReadOnlyCollection<string> WindowsOnly => [.. _windowsOnly.Value.Keys];

    /// <summary>
    /// The file of a product assembly: a Windows-only one from its build output (recorded at build time by
    /// ArchitectureSubjects.targets), any other from this test's output directory, where it is copied as a reference.
    /// </summary>
    public static string PathOf(string assemblyName)
    {
        string path = _windowsOnly.Value.TryGetValue(assemblyName, out string? built)
            ? built
            : Path.Combine(AppContext.BaseDirectory, assemblyName + ".dll");

        return File.Exists(path)
            ? path
            : throw new FileNotFoundException(
                $"No built assembly for '{assemblyName}'. LangSwitcher.Architecture.Tests must reference every src project "
                + "(Windows-only ones with ReferenceOutputAssembly=false).",
                path);
    }

    private static IReadOnlyDictionary<string, string> LoadWindowsOnly()
    {
        const string ResourceName = "WindowsOnlyAssemblies.txt";
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' is missing; it is written by ArchitectureSubjects.targets.");
        using var reader = new StreamReader(stream);

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            if (line.Length > 0)
            {
                paths[Path.GetFileNameWithoutExtension(line)] = line;
            }
        }

        return paths;
    }
}
