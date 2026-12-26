using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The edit term of a typo candidate's score (ARCHITECTURE §5.7 step 3, ADR-0035, tickets 082 and 117), in the layout map of its
/// layout: how likely the edit is, from its kind and the keys' places in the ISO block (<see cref="IsoKeyboard"/>), with no
/// language data. A value for each kind, in units of the frequency class, against a letter left out, 0 (ADR-0074): between the counts of the
/// real-typo corpora per possible edit and an even mix of slips of the hand. A letter the layout does not type is far from every key (the conservative
/// term). The weight <c>w5</c> scales it (<see cref="ScoringWeights.Edit"/>).
/// </summary>
/// <param name="map">The layout's map.</param>
internal sealed class TypoEditTerm(LayoutMap map)
{
    /// <summary>A missing half of a double letter: <c>програма</c> for <c>программа</c>.</summary>
    internal const double MissingHalfOfADouble = 3;

    /// <summary>Any other letter left out, a letter doubled, and two neighbouring letters swapped.</summary>
    internal const double Plausible = 0;

    /// <summary>A letter typed with a key that neighbours the right one's.</summary>
    internal const double WrongNeighbouringLetter = -2;

    /// <summary>An extra letter whose key neighbours one's beside it.</summary>
    internal const double ExtraNeighbouringLetter = -2.5;

    /// <summary>Any other wrong letter.</summary>
    internal const double WrongDistantLetter = -4;

    /// <summary>Any other extra letter.</summary>
    internal const double ExtraDistantLetter = -6;

    /// <summary>The key of each character the layout types, in any modifier state; the first entry in the map's order.</summary>
    private readonly Dictionary<char, ScanCode> _keys = KeysOf(map);

    /// <summary>The layout map the term reads.</summary>
    internal LayoutMap Map { get; } = map;

    /// <summary>The term of a typo candidate of an as-typed core.</summary>
    /// <param name="asTypedCore">The as-typed core, or a candidate layout's rendering of it.</param>
    /// <param name="candidate">The typo candidate: its word in the core's case, its edit and where it is in the core.</param>
    /// <returns>The value of its kind of edit.</returns>
    internal double Of(string asTypedCore, TypoCandidate candidate)
    {
        int at = candidate.Position;
        return candidate.Edit switch
        {
            TypoEdit.Substitution => Neighbour(asTypedCore[at], candidate.Word[at]) ? WrongNeighbouringLetter : WrongDistantLetter,
            TypoEdit.Insertion => IsDoubled(asTypedCore, at) ? Plausible
                : NeighboursALetterBeside(asTypedCore, at) ? ExtraNeighbouringLetter
                : ExtraDistantLetter,
            TypoEdit.Deletion => IsDoubled(candidate.Word, at) ? MissingHalfOfADouble : Plausible,
            _ => Plausible,
        };
    }

    /// <summary>Whether a letter is one of a double letter.</summary>
    private static bool IsDoubled(string word, int at) =>
        (at > 0 && word[at - 1] == word[at]) || (at + 1 < word.Length && word[at + 1] == word[at]);

    private bool NeighboursALetterBeside(string core, int at) =>
        (at > 0 && Neighbour(core[at], core[at - 1])) || (at + 1 < core.Length && Neighbour(core[at], core[at + 1]));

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
