using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>The last manual layouts of the tests (CONTEXT: last manual layout, per script; ticket 025), by script.</summary>
internal static class ManualLayouts
{
    /// <summary>None: the user has switched to no layout by themselves yet.</summary>
    internal static IReadOnlyDictionary<string, LayoutId> None { get; } = new Dictionary<string, LayoutId>(StringComparer.Ordinal);

    /// <summary>The layouts given, each the last manual layout of its language's script (<see cref="TestLanguages"/>).</summary>
    /// <param name="layouts">Layouts of en, ru or uk, at most one of each script.</param>
    /// <returns>The last manual layouts.</returns>
    internal static IReadOnlyDictionary<string, LayoutId> Of(params LayoutInfo[] layouts) =>
        layouts.ToDictionary(layout => TestLanguages.For(layout.Language)!.Script, layout => layout.Id, StringComparer.Ordinal);
}
