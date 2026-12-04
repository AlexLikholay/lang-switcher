namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>Synthetic word forms for the lexicon's tests and benchmarks (ticket 041), from a seed.</summary>
internal static class SyntheticWords
{
    private const string Cyrillic = "абвгґдеєёжзиіїйклмнопрстуфхцчшщъыьэюя";
    private const string Letters = Cyrillic + "abcdefghijklmnopqrstuvwxyz";

    /// <summary>Endings of a few noun, adjective and verb paradigms, so that forms share suffixes as inflected forms do.</summary>
    private static readonly string[][] _paradigms =
    [
        ["", "а", "у", "ом", "е", "ы", "ов", "ам", "ами", "ах"],
        ["а", "ы", "е", "у", "ой", "ою", "", "ам", "ами", "ах"],
        ["ый", "ого", "ому", "ым", "ом", "ая", "ой", "ую", "ое", "ые", "ых", "ыми"],
        ["ать", "аю", "аешь", "ает", "аем", "аете", "ают", "ал", "ала", "ало", "али", "ай", "айте"],
        ["ити", "ю", "иш", "ить", "имо", "ите", "ять", "ив", "ила", "ило", "или"],
    ];

    /// <summary>A lower-case word of 1 to 14 characters, Cyrillic or Latin, sometimes with an apostrophe or a hyphen inside.</summary>
    public static string Random(Random random)
    {
        int length = random.Next(1, 15);
        Span<char> word = stackalloc char[length];
        for (int i = 0; i < length; i++)
        {
            word[i] = Letters[random.Next(Letters.Length)];
        }

        if (length > 2 && random.Next(10) == 0)
        {
            word[random.Next(1, length - 1)] = random.Next(2) == 0 ? '\'' : '-';
        }

        return new string(word);
    }

    /// <summary>Distinct random words in ascending ordinal order, each with a random class.</summary>
    public static IEnumerable<(string Word, byte FrequencyClass)> Sorted(int seed, int count)
    {
        Random random = new(seed);
        SortedSet<string> words = new(StringComparer.Ordinal);
        while (words.Count < count)
        {
            words.Add(Random(random));
        }

        return words.Select(word => (word, (byte)random.Next(256))).ToList();
    }

    /// <summary>
    /// Cyrillic forms in ascending ordinal order: random stems of 3 to 8 letters, each inflected by one paradigm; a form's
    /// class is its stem's, less a little for rarer endings, as frequency classes of inflected forms tend to be.
    /// </summary>
    public static IEnumerable<(string Word, byte FrequencyClass)> Paradigms(int seed, int stems)
    {
        Random random = new(seed);
        Dictionary<string, byte> forms = new(StringComparer.Ordinal);
        for (int stem = 0; stem < stems; stem++)
        {
            int length = random.Next(3, 9);
            char[] letters = new char[length];
            for (int i = 0; i < length; i++)
            {
                letters[i] = Cyrillic[random.Next(Cyrillic.Length)];
            }

            string root = new(letters);
            int stemClass = random.Next(1, 24);
            string[] endings = _paradigms[random.Next(_paradigms.Length)];
            for (int ending = 0; ending < endings.Length; ending++)
            {
                forms.TryAdd(root + endings[ending], (byte)Math.Max(0, stemClass - (ending / 3)));
            }
        }

        return forms.OrderBy(form => form.Key, StringComparer.Ordinal).Select(form => (form.Key, form.Value)).ToList();
    }
}
