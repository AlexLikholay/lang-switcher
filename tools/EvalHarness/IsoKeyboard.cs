using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>
/// The physical places of the ISO alphanumeric block's keys, by scan code (ticket 080), for the synthetic typos' neighbouring
/// keys: OS-neutral and the same in every layout. Each row is staggered as on a keyboard: the digit row starts at 0, the Q
/// row at 1.5, the A row at 1.75 (with the ISO key right of <c>'</c> at its end) and the Z row at 1.25 (the ISO key left of
/// Z first). Two keys neighbour when they are side by side in a row, or in rows next to each other less than one key apart.
/// </summary>
internal static class IsoKeyboard
{
    private static readonly Dictionary<ScanCode, (int Row, double X)> _places = Places();

    /// <summary>The keys that neighbour a key; none for a key outside the block.</summary>
    /// <param name="code">The key's scan code.</param>
    internal static IReadOnlyList<ScanCode> Neighbours(ScanCode code)
    {
        if (!_places.TryGetValue(code, out (int Row, double X) place))
        {
            return [];
        }

        return [.. _places
            .Where(other => other.Key != code
                && ((other.Value.Row == place.Row && Math.Abs(other.Value.X - place.X) == 1)
                    || (Math.Abs(other.Value.Row - place.Row) == 1 && Math.Abs(other.Value.X - place.X) < 1)))
            .Select(other => other.Key)
            .OrderBy(other => other.MakeCode)];
    }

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
