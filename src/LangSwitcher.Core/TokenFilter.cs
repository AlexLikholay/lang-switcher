using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The token filter (ARCHITECTURE §5.4 step 3, ADR-0005, ADR-0022, ticket 022): a hard rule before scoring that keeps
/// tokens that look like code, URLs, e-mail addresses, paths, identifiers or abbreviations from being converted. It
/// judges one token typed in the current layout for each candidate layout in turn, on cores (CONTEXT: interpretation).
/// <list type="bullet">
/// <item>
/// The shape rules judge the as-typed core: the core of the current layout's own interpretation, rendered there. A token
/// fails them when that core is camelCase or PascalCase (a lowercase letter right before an uppercase one, or two
/// uppercase letters right before a lowercase one), is in ALL CAPS and 2 to 4 characters long (no lowercase letter, at
/// least one uppercase one), or has letters of more than one script: a letter's script is that of the packs whose
/// alphabet has it, and a letter no pack knows does not count. A shape rule blocks every candidate (decisions of
/// 2026-12-01).
/// </item>
/// <item>
/// The character rules judge, for each candidate, the cores of both interpretations rendered in the current layout,
/// each character with the key that typed it: the as-typed core, and the candidate's core keys. A code-like character
/// (a digit, <c>@</c>, one of the characters of a <c>://</c>, <c>\</c>, <c>/</c>, <c>_</c>, a <c>.</c> inside its
/// core) blocks the candidate only if its key types a non-letter there: a character outside the alphabet and the in-word
/// characters of the candidate's pack (ADR-0022). The as-typed core counts too, so a digit, which segmentation never
/// splits off there, blocks a candidate that types punctuation with its key and so leaves it out of its own core
/// (Russian (Typewriter) types <c>№</c> with the 1 key: <c>ghbdtn1</c>; decision of 2026-12-01).
/// </item>
/// </list>
/// A rejection carries the reason of the first rule that blocks the candidate, in the order of
/// <see cref="TokenFilterReason"/>. The filter is a view of the token's keys: valid while they are.
/// </summary>
internal readonly ref struct TokenFilter
{
    private readonly ReadOnlySpan<Keystroke> _keys;
    private readonly LayoutMap _current;

    /// <summary>The current layout's own interpretation, whose core is the as-typed core.</summary>
    private readonly Interpretation _own;

    /// <summary>The shape rules' verdict on the as-typed core; <see langword="null"/> when it passes them.</summary>
    private readonly TokenFilterReason? _shape;

    /// <summary>Prepares the filter for a token typed in the current layout, judging its as-typed core by the shape rules.</summary>
    /// <param name="keys">The token's key sequence.</param>
    /// <param name="current">The map of the current layout, in which the keys were typed.</param>
    /// <param name="languages">The packs of the installed layouts' languages: their alphabets tell each letter's script.</param>
    /// <exception cref="ArgumentException">A key types nothing in the current layout, or is a dead key there.</exception>
    internal TokenFilter(ReadOnlySpan<Keystroke> keys, LayoutMap current, IEnumerable<ILanguageInfo> languages)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(languages);
        _own = Segmentation.Interpret(keys, current)
            ?? throw new ArgumentException("A key types nothing in the current layout, or is a dead key there.", nameof(keys));
        _keys = keys;
        _current = current;
        _shape = JudgeShape(Rendering.Render(keys[_own.Core], current)!, [.. languages]);
    }

    /// <summary>
    /// Judges a candidate layout: the shape rules' verdict, else the character rules on the as-typed core and on the
    /// candidate's core.
    /// </summary>
    /// <param name="candidate">The candidate's map.</param>
    /// <param name="candidateLanguage">The pack of the candidate's language: its alphabet and in-word characters are its letters.</param>
    /// <returns>Why the candidate is blocked; <see langword="null"/> when it passes the filter.</returns>
    /// <exception cref="ArgumentException">
    /// A key types nothing in the candidate layout, or is a dead key there: such a layout is no candidate.
    /// </exception>
    internal TokenFilterReason? Judge(LayoutMap candidate, ILanguageInfo candidateLanguage)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(candidateLanguage);
        Interpretation reading = Segmentation.Interpret(_keys, candidate)
            ?? throw new ArgumentException("A key types nothing in the candidate layout, or is a dead key there.", nameof(candidate));
        if (_shape is { } shape)
        {
            return shape;
        }

        return First(
            JudgeCharacters(_keys[_own.Core], candidate, candidateLanguage),
            JudgeCharacters(_keys[reading.Core], candidate, candidateLanguage));
    }

    /// <summary>Of two verdicts, the reason of the rule that comes first; <see langword="null"/> when neither blocks.</summary>
    private static TokenFilterReason? First(TokenFilterReason? one, TokenFilterReason? other) =>
        one is null || (other is not null && other < one) ? other : one;

    /// <summary>The shape rules, in the order of <see cref="TokenFilterReason"/>.</summary>
    private static TokenFilterReason? JudgeShape(string core, IReadOnlyList<ILanguageInfo> packs)
    {
        Rune[] characters = [.. core.EnumerateRunes()];
        if (IsCamelOrPascalCase(characters))
        {
            return TokenFilterReason.CamelCase;
        }

        if (characters.Length is >= 2 and <= 4 && IsAllCaps(core))
        {
            return TokenFilterReason.AllCaps;
        }

        return HasMixedScripts(core, packs) ? TokenFilterReason.MixedScripts : null;
    }

    /// <summary>
    /// camelCase or PascalCase: a lowercase letter right before an uppercase one (<c>getValue</c>, <c>GetValue</c>,
    /// <c>iPhone</c>), or two uppercase letters right before a lowercase one (<c>HTTPServer</c>). Only characters next to
    /// each other count, so <c>Нью-Йорк</c> and <c>O'Brien</c> are neither.
    /// </summary>
    /// <param name="characters">A core's characters.</param>
    /// <returns>Whether it is in one of them.</returns>
    internal static bool IsCamelOrPascalCase(Rune[] characters)
    {
        for (int i = 0; i + 1 < characters.Length; i++)
        {
            if (Rune.IsLower(characters[i]) && Rune.IsUpper(characters[i + 1]))
            {
                return true;
            }

            if (i + 2 < characters.Length
                && Rune.IsUpper(characters[i])
                && Rune.IsUpper(characters[i + 1])
                && Rune.IsLower(characters[i + 2]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// ALL CAPS, letters or not: no lowercase letter, at least one uppercase one. The shape rule blocks it at 2 to 4
    /// characters; the decision policy decides on a longer one with the unverified threshold set (ADR-0023, ticket 024).
    /// </summary>
    /// <param name="text">A core.</param>
    /// <returns>Whether it is in ALL CAPS.</returns>
    internal static bool IsAllCaps(string text)
    {
        bool anyUppercase = false;
        foreach (Rune character in text.EnumerateRunes())
        {
            if (Rune.IsLower(character))
            {
                return false;
            }

            anyUppercase |= Rune.IsUpper(character);
        }

        return anyUppercase;
    }

    /// <summary>
    /// Letters of more than one script: no one script's packs know every letter of the core that a pack knows. A letter's
    /// scripts are those of the packs whose alphabet has it; a letter no pack knows does not count.
    /// </summary>
    private static bool HasMixedScripts(string core, IReadOnlyList<ILanguageInfo> packs)
    {
        // The scripts that know every letter so far; none until a letter that some pack knows.
        HashSet<string>? scripts = null;
        foreach (char character in core)
        {
            var scriptsOfLetter = new HashSet<string>(StringComparer.Ordinal);
            foreach (ILanguageInfo pack in packs)
            {
                if (pack.Alphabet.Contains(character))
                {
                    _ = scriptsOfLetter.Add(pack.Script);
                }
            }

            if (scriptsOfLetter.Count == 0)
            {
                continue;
            }

            if (scripts is null)
            {
                scripts = scriptsOfLetter;
            }
            else
            {
                scripts.IntersectWith(scriptsOfLetter);
            }

            if (scripts.Count == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The character rules for a candidate, on the keys of a core rendered in the current layout.</summary>
    private TokenFilterReason? JudgeCharacters(ReadOnlySpan<Keystroke> core, LayoutMap candidate, ILanguageInfo language)
    {
        // The core rendered in the current layout, each character with the index of the key that typed it.
        var characters = new List<(Rune Character, int Key)>();
        for (int key = 0; key < core.Length; key++)
        {
            foreach (Rune character in TextOf(core[key], _current).EnumerateRunes())
            {
                characters.Add((character, key));
            }
        }

        TokenFilterReason? reason = null;
        for (int i = 0; i < characters.Count; i++)
        {
            if (RuleOf(characters, i) is { } rule && !IsLetter(TextOf(core[characters[i].Key], candidate), language))
            {
                reason = First(reason, rule);
            }
        }

        return reason;
    }

    /// <summary>The character rule a character of a core falls under; <see langword="null"/> when it is not code-like.</summary>
    private static TokenFilterReason? RuleOf(List<(Rune Character, int Key)> characters, int index)
    {
        if (IsInUrlSeparator(characters, index))
        {
            return TokenFilterReason.Url;
        }

        Rune character = characters[index].Character;
        if (Rune.IsDigit(character))
        {
            return TokenFilterReason.Digit;
        }

        return character.Value switch
        {
            '@' => TokenFilterReason.At,
            '\\' => TokenFilterReason.Backslash,
            '/' => TokenFilterReason.Slash,
            '_' => TokenFilterReason.Underscore,
            '.' when index > 0 && index < characters.Count - 1 => TokenFilterReason.InnerDot,
            _ => null,
        };
    }

    /// <summary>Whether a character of a core is one of the three characters of a <c>://</c>.</summary>
    private static bool IsInUrlSeparator(List<(Rune Character, int Key)> characters, int index)
    {
        for (int start = Math.Max(0, index - 2); start <= index && start + 2 < characters.Count; start++)
        {
            if (characters[start].Character.Value == ':'
                && characters[start + 1].Character.Value == '/'
                && characters[start + 2].Character.Value == '/')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a key's text is a letter of a language (ADR-0022): every character of it is in the pack's alphabet or among
    /// its in-word characters.
    /// </summary>
    private static bool IsLetter(string text, ILanguageInfo language)
    {
        foreach (char character in text)
        {
            if (!language.Alphabet.Contains(character) && !language.InWordChars.Contains(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What a key types in a layout that renders it (the interpretations checked it).</summary>
    private static string TextOf(Keystroke key, LayoutMap map) => map.Lookup(key.Code, key.Modifiers)!.Value.Text;
}
