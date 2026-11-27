using System.IO.MemoryMappedFiles;

// Deliberate violation used only by the negative test of rule 6: memory-mapped files.
namespace LangSwitcher.Architecture.Tests.Fixtures.MemoryMappedFiles;

public static class MapsMemory
{
    public static long Capacity()
    {
        using var file = MemoryMappedFile.CreateNew(null, 16);
        using MemoryMappedViewAccessor view = file.CreateViewAccessor();
        return view.Capacity;
    }
}

/// <summary>Clean: a plain array is not a mapped view.</summary>
public static class UsesArray
{
    public static int Capacity() => new byte[16].Length;
}
