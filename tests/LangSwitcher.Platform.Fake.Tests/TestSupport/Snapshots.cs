using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake.Tests.TestSupport;

/// <summary>
/// Layouts of the committed layout-map snapshots (ticket 010), copied next to the tests: real Windows keyboards on any
/// OS. Each layout's id is its KLID.
/// </summary>
internal static class Snapshots
{
    private static readonly string _directory = Path.Combine(AppContext.BaseDirectory, "layouts");
    private static readonly ConcurrentDictionary<string, LayoutInfo> _loaded = new(StringComparer.Ordinal);

    /// <summary>US (<c>00000409</c>), language <c>en</c>.</summary>
    internal static LayoutInfo Us => Load("00000409");

    /// <summary>Russian (<c>00000419</c>), language <c>ru</c>.</summary>
    internal static LayoutInfo Russian => Load("00000419");

    /// <summary>Ukrainian (<c>00000422</c>), language <c>uk</c>.</summary>
    internal static LayoutInfo Ukrainian => Load("00000422");

    /// <summary>The KLIDs of every committed snapshot (en, ru and uk keyboards).</summary>
    internal static IEnumerable<string> Klids =>
        Directory.GetFiles(_directory, "*.json").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal);

    /// <summary>The layout of a committed snapshot.</summary>
    /// <param name="klid">Its KLID.</param>
    internal static LayoutInfo Load(string klid) => _loaded.GetOrAdd(klid, id => LayoutMapSnapshot.Load(_directory, id).ToLayoutInfo());
}
