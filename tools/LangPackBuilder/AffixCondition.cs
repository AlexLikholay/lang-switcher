namespace LangPackBuilder;

/// <summary>
/// The condition of a Hunspell affix rule (ticket 044): a sequence of characters, <c>.</c> (any character) and bracket
/// sets (<c>[абв]</c>, or <c>[^абв]</c> for any other character), matched against the start of the word for a prefix and
/// against its end for a suffix. A word shorter than the condition does not match.
/// </summary>
internal sealed class AffixCondition
{
    private readonly Element[] _elements;

    private AffixCondition(Element[] elements) => _elements = elements;

    /// <summary>The condition, or null where a bracket set is not closed or empty.</summary>
    public static AffixCondition? Parse(string text)
    {
        List<Element> elements = [];
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '.')
            {
                elements.Add(new Element(null, Negated: false));
            }
            else if (text[i] == '[')
            {
                int close = text.IndexOf(']', i + 1);
                bool negated = close > i + 1 && text[i + 1] == '^';
                int start = negated ? i + 2 : i + 1;
                if (close < 0 || close == start)
                {
                    return null;
                }

                elements.Add(new Element(text[start..close], negated));
                i = close;
            }
            else if (text[i] == ']')
            {
                return null;
            }
            else
            {
                elements.Add(new Element(text[i].ToString(), Negated: false));
            }
        }

        return new AffixCondition([.. elements]);
    }

    /// <summary>Whether the start (prefix) or the end (suffix) of the word matches.</summary>
    public bool Matches(string word, bool prefix)
    {
        if (word.Length < _elements.Length)
        {
            return false;
        }

        int offset = prefix ? 0 : word.Length - _elements.Length;
        for (int i = 0; i < _elements.Length; i++)
        {
            if (!_elements[i].Matches(word[offset + i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <param name="Characters">The characters of a set or a literal; null for any character.</param>
    /// <param name="Negated">A <c>[^…]</c> set: any character but these.</param>
    private readonly record struct Element(string? Characters, bool Negated)
    {
        public bool Matches(char c) => Characters is null || Characters.Contains(c, StringComparison.Ordinal) != Negated;
    }
}
