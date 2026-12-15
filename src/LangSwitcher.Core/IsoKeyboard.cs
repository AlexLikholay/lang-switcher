using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The physical places of the ISO alphanumeric block's keys, by scan code (ticket 080; moved to Core by ticket 082), for the
/// edit term of typo candidates (ARCHITECTURE §5.7 step 3) and EvalHarness's synthetic typos: OS-neutral and the same in
/// every layout. Each row is staggered as on a keyboard: the digit row starts at 0, the Q
/// row at 1.5, the A row at 1.75 (with the ISO key right of <c>'</c> at its end) and the Z row at 1.25 (the ISO key left of
/// Z first). Two keys neighbour when they are side by side in a row, or in rows next to each other less than one key apart.
/// </summary>
internal static class IsoKeyboard
{
    private static readonly Dictionary<ScanCode, (int Row, double X)> _places = Places();

    /// <summary>The keys that neighbour a key; none for a key outside the block.</summary>
    /// <param name="code">The key's scan code.</param>
    internal static IReadOnlyList<ScanCode> Neighbours(ScanCode code) =>
        [.. _places.Keys.Where(other => AreNeighbours(code, other)).OrderBy(other => other.MakeCode)];

    /// <summary>Whether two keys neighbour: side by side in a row, or in rows next to each other less than one key apart.</summary>
    /// <param name="first">A key's scan code.</param>
    /// <param name="second">Another key's scan code.</param>
    /// <returns><see langword="false"/> for a key outside the block, and for a key and itself.</returns>
    internal static bool AreNeighbours(ScanCode first, ScanCode second) =>
        first != second
        && _places.TryGetValue(first, out (int Row, double X) place)
        && _places.TryGetValue(second, out (int Row, double X) other)
        && ((other.Row == place.Row && Math.Abs(other.X - place.X) == 1)
            || (Math.Abs(other.Row - place.Row) == 1 && Math.Abs(other.X - place.X) < 1));

    private static Dictionary<ScanCode, (int Row, double X)> Places()
    {
        Dictionary<ScanCode, (int Row, double X)> places = [];
        void Row(int row, double start, params byte[] codes)
        {
            for (int i = 0; i < codes.Length; i++)
            {
                places[new ScanCode(codes[i], IsExtended: false)] = (row, start + i);
            }
        }

        Row(0, 0, [0x29, .. Range(0x02, 0x0D)]); // ` 1 … =
        Row(1, 1.5, Range(0x10, 0x1B)); // q … ]
        Row(2, 1.75, [.. Range(0x1E, 0x28), 0x2B]); // a … ' and the ISO key right of it
        Row(3, 1.25, [0x56, .. Range(0x2C, 0x35)]); // the ISO key left of z, z … /
        return places;
    }

    private static byte[] Range(byte first, byte last) => [.. Enumerable.Range(first, last - first + 1).Select(code => (byte)code)];
}
