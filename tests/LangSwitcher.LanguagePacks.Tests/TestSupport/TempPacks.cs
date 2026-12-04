namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>A temporary directory for pack files, removed with everything in it when disposed.</summary>
internal sealed class TempPacks : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("lspack-tests-").FullName;

    public string Save(byte[] pack, string name = "uk.lspack")
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, pack);
        return path;
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
