using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The keys that type a listed short word of one letter (ADR-0081, ticket 140) where the current layout types something else: <c>ы</c> and <c>э</c> on the Russian layout, for uk's <c>і</c> and <c>є</c>.
/// The input gate holds a boundary after one key for these alone (<see cref="GateArming.OneKeyWords"/>).
/// </summary>
internal static class OneKeyWords
{
    /// <summary>The keys of a layout.</summary>
    /// <param name="lexicons">The packs, whose lists name the words.</param>
    /// <param name="enabledLanguages">The languages enabled in the settings: only their words are corrected to.</param>
    /// <param name="current">The current layout.</param>
    /// <param name="installed">The installed layouts.</param>
    /// <returns>The keys, each once, in the order of the scan codes; <see langword="null"/> where there is none.</returns>
    internal static IReadOnlyList<ScanCode>? Of(ILexiconProvider lexicons, IReadOnlyCollection<string> enabledLanguages, LayoutInfo current, IReadOnlyList<LayoutInfo> installed)
    {
        SortedDictionary<ushort, ScanCode> keys = [];
        foreach (LayoutInfo layout in installed)
        {
            if (!enabledLanguages.Contains(layout.Language) || lexicons.LanguageInfoFor(layout.Language) is not { } facts)
            {
                continue;
            }

            HashSet<string> words = [.. facts.ShortWords.Where(word => word.Value.Contains(current.Language)).Select(word => word.Key)];
            foreach (LayoutMapEntry entry in layout.Map.Entries)
            {
                if (words.Contains(entry.Text))
                {
                    keys[entry.Code.Value] = entry.Code;
                }
            }
        }

        return keys.Count == 0 ? null : [.. keys.Values];
    }
}
