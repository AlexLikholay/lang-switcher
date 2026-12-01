using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// The installed layouts of the tests: layout-map snapshots of real Windows keyboards (ticket 010), copied next to the
/// tests, so that key sequences render as Windows renders them, on any OS. Each layout's id is its KLID.
/// </summary>
internal static class Layouts
{
    private static readonly string _directory = Path.Combine(AppContext.BaseDirectory, "layouts");

    /// <summary>US (<c>00000409</c>), language <c>en</c>.</summary>
    internal static LayoutInfo Us { get; } = Load("00000409");

    /// <summary>Russian (<c>00000419</c>), language <c>ru</c>.</summary>
    internal static LayoutInfo Russian { get; } = Load("00000419");

    /// <summary>Ukrainian (<c>00000422</c>), language <c>uk</c>. It has no apostrophe.</summary>
    internal static LayoutInfo Ukrainian { get; } = Load("00000422");

    /// <summary>Ukrainian (Enhanced) (<c>00020422</c>), language <c>uk</c>: the apostrophe is on the key left of 1, US's backtick.</summary>
    internal static LayoutInfo UkrainianEnhanced { get; } = Load("00020422");

    private static LayoutInfo Load(string klid) => LayoutMapSnapshot.Load(_directory, klid).ToLayoutInfo();
}
