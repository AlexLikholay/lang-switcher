using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The edit term of a typo candidate's score (ARCHITECTURE §5.7 step 3, ADR-0035, ticket 082), in the layout map of the
/// current layout: how plausible the edit is, from its kind and the keys' places in the ISO block (<see cref="IsoKeyboard"/>),
/// with no language data. 0 for a plausible edit; −1 for a substitution whose typed key does not neighbour the word's
/// letter's key, and for an extra letter that is neither a doubled letter nor typed with a key that neighbours a letter
/// beside it. A letter left out and two letters swapped have no key to judge: plausible. A letter the layout does not type
/// is far from every key (the conservative term). The weight <c>w5</c> scales it (<see cref="ScoringWeights.Edit"/>).
/// </summary>
/// <param name="map">The current layout's map.</param>
internal sealed class TypoEditTerm(LayoutMap map)
{
    /// <summary>The term of a plausible edit.</summary>
    internal const double Plausible = 0;

    /// <summary>The term of an edit with a distant key.</summary>
    internal const double Distant = -1;

    /// <summary>The key of each character the layout types, in any modifier state; the first entry in the map's order.</summary>
    private readonly Dictionary<char, ScanCode> _keys = KeysOf(map);

    /// <summary>The layout map the term reads.</summary>
    internal LayoutMap Map { get; } = map;

    /// <summary>The term of a typo candidate of an as-typed core.</summary>
    /// <param name="asTypedCore">The as-typed core.</param>
    /// <param name="candidate">The typo candidate: its word in the core's case, its edit and where it is in the core.</param>
    /// <returns><see cref="Plausible"/> or <see cref="Distant"/>.</returns>
    internal double Of(string asTypedCore, TypoCandidate candidate)
    {
        int at = candidate.Position;
        return candidate.Edit switch
        {
            TypoEdit.Substitution => Neighbour(asTypedCore[at], candidate.Word[at]) ? Plausible : Distant,
            TypoEdit.Insertion => IsPlausibleExtra(asTypedCore, at) ? Plausible : Distant,
            _ => Plausible,
        };
    }

    /// <summary>An extra letter is plausible when it doubles a letter beside it or its key neighbours one's.</summary>
    private bool IsPlausibleExtra(string core, int at)
    {
        char extra = core[at];
        foreach (int beside in (ReadOnlySpan<int>)[at - 1, at + 1])
        {
            if (beside >= 0 && beside < core.Length && (core[beside] == extra || Neighbour(extra, core[beside])))
            {
                return true;
            }
        }

        return false;
    }

    private bool Neighbour(char first, char second) =>
        _keys.TryGetValue(first, out ScanCode a) && _keys.TryGetValue(second, out ScanCode b) && IsoKeyboard.AreNeighbours(a, b);

    private static Dictionary<char, ScanCode> KeysOf(LayoutMap map)
    {
        Dictionary<char, ScanCode> keys = [];
        foreach (LayoutMapEntry entry in map.Entries)
        {
            if (!entry.IsDeadKey && entry.Text.Length == 1)
            {
                _ = keys.TryAdd(entry.Text[0], entry.Code);
            }
        }

        return keys;
    }
}
