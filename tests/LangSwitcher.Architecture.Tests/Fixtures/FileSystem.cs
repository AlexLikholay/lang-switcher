// Deliberate violations used only by the negative test of rule 6: file-system APIs.
namespace LangSwitcher.Architecture.Tests.Fixtures.FileSystem;

public static class ReadsFile
{
    public static string Read() => File.ReadAllText("typed.txt");
}

public static class EnumeratesDirectory
{
    public static int Count() => Directory.EnumerateFiles(".").Count();
}

public static class OpensFileStream
{
    public static Stream Open() => new FileStream("typed.txt", FileMode.Open);
}

public static class BuildsPath
{
    public static string Build() => Path.Combine("data", "typed.txt");
}

public static class WritesTextFile
{
    public static void Write()
    {
        using var writer = new StreamWriter("typed.txt");
        writer.Write('x');
    }
}

/// <summary>Clean: in-memory streams are not file-system APIs.</summary>
public static class UsesMemoryStream
{
    public static long Length()
    {
        using var stream = new MemoryStream([1, 2, 3]);
        return stream.Length;
    }
}
