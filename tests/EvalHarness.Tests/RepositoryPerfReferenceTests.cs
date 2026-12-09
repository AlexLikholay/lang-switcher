using System.Text.Json;
using System.Text.RegularExpressions;

namespace EvalHarness.Tests;

/// <summary>
/// The committed perf reference (ADR-0039, ticket 054), copied next to the tests: the commit that CI measures in the same job
/// as the commit under test, named in full, with the reason it was chosen. It replaces ticket 053's baseline file.
/// </summary>
public sealed partial class RepositoryPerfReferenceTests
{
    [Fact]
    public void TheReference_NamesAFullCommit_AndWhy()
    {
        using JsonDocument reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "perf", "reference.json")));
        JsonElement root = reference.RootElement;

        Assert.Equal(["format", "commit", "reason"], root.EnumerateObject().Select(property => property.Name));
        Assert.Equal(1, root.GetProperty("format").GetInt32());
        Assert.Matches(FullCommit(), root.GetProperty("commit").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("reason").GetString()));
    }

    [Fact]
    public void TheBaselineFileOfTicket053_IsGone()
    {
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "perf", "baseline.json")));
    }

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex FullCommit();
}
