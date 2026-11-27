using Mono.Cecil;

namespace LangSwitcher.Architecture.Tests.Inspection;

internal static class MetadataNames
{
    /// <summary>The namespace of a type; for a nested type, that of its outermost declaring type (Cecil leaves it empty).</summary>
    public static string NamespaceOf(TypeReference type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type.Namespace;
    }

    /// <summary>The full name in reflection format, nested types joined with '+', as <see cref="Type.FullName"/> prints it.</summary>
    public static string FullNameOf(TypeReference type) => type.FullName.Replace('/', '+');

    /// <summary>Whether <paramref name="namespaceName"/> is <paramref name="root"/> or one of its sub-namespaces.</summary>
    public static bool IsInNamespace(string namespaceName, string root) =>
        namespaceName == root || namespaceName.StartsWith(root + ".", StringComparison.Ordinal);
}
