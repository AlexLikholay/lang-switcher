using System.Collections.ObjectModel;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="ILayoutService"/> on Windows. Ticket 010 provides <see cref="Installed"/>; the current layout and
/// switching arrive with ticket 013, change notifications with ticket 073.
/// </summary>
public sealed class WindowsLayoutService : ILayoutService
{
    /// <summary>Builds the maps of the layouts installed now.</summary>
    public WindowsLayoutService() => Installed = ReadInstalled();

    /// <inheritdoc/>
    /// <remarks>
    /// One entry per installed HKL, in the order Windows lists them. A layout in which a dead key was pending while
    /// its map was built gets an empty map, so the engine stays silent for it (decision of 2026-11-29, ticket 010).
    /// </remarks>
    public IReadOnlyList<LayoutInfo> Installed { get; }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: ticket 013 implements it.</exception>
    public LayoutId Current => throw new NotSupportedException("Reading the current layout arrives with ticket 013.");

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: ticket 013 implements it.</exception>
    public Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout) =>
        throw new NotSupportedException("Switching layouts arrives with ticket 013.");

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: ticket 073 implements it.</exception>
    public event EventHandler<LayoutChanged>? Changed
    {
        add => throw new NotSupportedException("Layout change notifications arrive with ticket 073.");
        remove => throw new NotSupportedException("Layout change notifications arrive with ticket 073.");
    }

    private static ReadOnlyCollection<LayoutInfo> ReadInstalled()
    {
        IReadOnlyList<Hkl> handles = Hkl.Installed();
        IReadOnlyDictionary<ushort, string> variantKlids = handles.Any(hkl => hkl.IsVariant)
            ? KeyboardLayoutRegistry.VariantKlids()
            : ReadOnlyDictionary<ushort, string>.Empty;

        LayoutInfo[] layouts =
        [
            .. handles.Select(hkl => new LayoutInfo(
                KeyboardLayoutIds.LayoutIdOf(hkl, KeyboardLayoutIds.KlidOf(hkl, variantKlids)),
                LanguageTags.PackLanguageOf(hkl.LanguageId),
                LayoutMapBuilder.Build(new ToUnicodeExTranslator(hkl)) ?? new LayoutMap([]))),
        ];
        return Array.AsReadOnly(layouts);
    }
}
