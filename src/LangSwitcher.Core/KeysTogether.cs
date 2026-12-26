using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// Two keys pressed together (CONTEXT, ADR-0075, ticket 129): a finger that hits a key with its neighbour types an extra letter, and the two keys go down
/// almost at once. Read from the times of one token's keys, which stay in the token buffer; nothing of them is kept.
/// </summary>
internal static class KeysTogether
{
    /// <summary>The longest time between the two keys going down, in milliseconds.</summary>
    internal const long WithinMs = 20;

    /// <summary>
    /// Finds the two neighbouring keys of a core that went down together. There are none where two other consecutive keys went down as fast, as from a
    /// program, a remote session or a stalled system, or where the times go back.
    /// </summary>
    /// <param name="core">The key-downs of the core.</param>
    /// <param name="word">What they type: one character each, or its places do not tell the keys.</param>
    /// <returns>The index of the first of the two; −1 with none.</returns>
    internal static int PairIn(ReadOnlySpan<Keystroke> core, string word)
    {
        if (word.Length != core.Length)
        {
            return -1;
        }

        int pair = -1;
        for (int i = 0; i + 1 < core.Length; i++)
        {
            long apart = core[i + 1].TimestampMs - core[i].TimestampMs;
            if (apart > WithinMs)
            {
                continue;
            }

            if (apart < 0 || pair >= 0)
            {
                return -1;
            }

            pair = i;
        }

        return pair >= 0 && IsoKeyboard.AreNeighbours(core[pair].Code, core[pair + 1].Code) ? pair : -1;
    }

    /// <summary>Whether a typo candidate takes out a letter of the pair, one whose key neighbours another's beside it and that doubles none.</summary>
    /// <param name="candidate">The typo candidate.</param>
    /// <param name="edit">Its edit term.</param>
    /// <param name="pair">The pair, from <see cref="PairIn"/>.</param>
    internal static bool Explains(TypoCandidate candidate, double edit, int pair) =>
        pair >= 0
        && candidate.Edit == TypoEdit.Insertion
        && edit == TypoEditTerm.ExtraNeighbouringLetter
        && (candidate.Position == pair || candidate.Position == pair + 1);
}
