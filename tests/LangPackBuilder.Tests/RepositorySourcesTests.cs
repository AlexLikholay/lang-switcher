using LangPackBuilder.Tests.TestSupport;

namespace LangPackBuilder.Tests;

/// <summary>
/// The committed <c>data/sources/</c> (ticket 043), copied next to the tests: every source manifest passes the licence
/// policy with the builder's adapters, and README.md lists every host they download from (input for human task H3).
/// </summary>
public sealed class RepositorySourcesTests
{
    private static readonly string _directory = Path.Combine(AppContext.BaseDirectory, "sources");

    [Fact]
    public void TheReadme_IsCopied() => Assert.True(File.Exists(Path.Combine(_directory, "README.md")));

    [Fact]
    public void EveryCommittedSourceManifest_PassesThePolicy()
    {
        foreach (string path in Directory.EnumerateFiles(_directory, "*.json"))
        {
            SourceManifest manifest = SourceManifest.Parse(File.ReadAllText(path), path);
            Assert.Empty(SourceAdapters.Generic.Problems(manifest, path));
        }
    }

    [Fact]
    public void TheReadme_ListsEveryHostOfTheCommittedSources()
    {
        string readme = File.ReadAllText(Path.Combine(_directory, "README.md"));

        foreach (string path in Directory.EnumerateFiles(_directory, "*.json"))
        {
            foreach (SourceEntry source in SourceManifest.Parse(File.ReadAllText(path), path).Sources)
            {
                Assert.Contains($"`{source.Url.Host}`", readme, StringComparison.Ordinal);
            }
        }
    }
}
