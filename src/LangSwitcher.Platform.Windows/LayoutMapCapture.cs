using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>A layout map captured for a layout-map snapshot.</summary>
/// <param name="Layout">The keyboard under its own language; its id is the KLID.</param>
/// <param name="Name">The English name of the keyboard, e.g. "Ukrainian (Enhanced)".</param>
internal sealed record CapturedLayout(LayoutInfo Layout, string Name);

/// <summary>
/// Captures the layout maps of keyboards by KLID for layout-map snapshots (tools/LayoutMapDump, ADR-0020): each one
/// under its own language, loaded for the capture if it is not installed. The installed layout list stays as it was.
/// </summary>
internal static class LayoutMapCapture
{
    /// <summary>Captures the maps of the given keyboards, in the given order.</summary>
    /// <exception cref="ArgumentException">A KLID is not the canonical KLID of a keyboard Windows has.</exception>
    /// <exception cref="InvalidOperationException">A dead key is pending, or the installed layout list changed.</exception>
    internal static IReadOnlyList<CapturedLayout> Capture(IReadOnlyList<string> klids)
    {
        ArgumentNullException.ThrowIfNull(klids);

        IReadOnlyList<Hkl> installed = Hkl.Installed();
        var captured = new List<CapturedLayout>(klids.Count);
        foreach (string klid in klids)
        {
            using TemporaryKeyboardLayout layout = TemporaryKeyboardLayout.Load(klid);
            LayoutMap map = LayoutMapBuilder.Build(new ToUnicodeExTranslator(layout.Hkl))
                ?? throw new InvalidOperationException(
                    $"A dead key is pending, so the map of keyboard {klid} would come out combined with it. Complete it (for example with Space) and capture again.");
            var info = new LayoutInfo(new LayoutId(klid), LanguageTags.PackLanguageOf(layout.Hkl.LanguageId), map);
            captured.Add(new CapturedLayout(info, KeyboardLayoutRegistry.LayoutTextOf(klid) ?? klid));
        }

        if (!installed.SequenceEqual(Hkl.Installed()))
        {
            throw new InvalidOperationException(
                "The installed layout list changed during the capture; a layout loaded for it may stay loaded until you sign out.");
        }

        return captured;
    }
}
