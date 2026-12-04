using System.Globalization;
using System.Text;

namespace LangPackBuilder;

/// <summary>
/// A Hunspell affix file (<c>.aff</c>) and the expansion of its dictionary (<c>.dic</c>) into every word form Hunspell
/// accepts outside compounds (ticket 044; ARCHITECTURE §7.3: no morphology at run time, ADR-0012).
/// </summary>
/// <remarks>
/// Supported: <c>SET</c>, <c>FLAG</c> (char, <c>long</c>, <c>num</c>, <c>UTF-8</c>), <c>PFX</c>/<c>SFX</c> with strip
/// strings, conditions and the cross product, continuation classes of suffixes (a second suffix),
/// <c>NEEDAFFIX</c>/<c>PSEUDOROOT</c>, <c>FORBIDDENWORD</c>, <c>ONLYINCOMPOUND</c>, <c>IGNORE</c>, <c>FULLSTRIP</c>.
/// Directives that only shape suggestions, tokenisation or the checker's input are accepted and listed in
/// <see cref="FormNeutralDirectives"/>. Any other directive fails the build: an unknown rule could add or remove forms, and
/// a wrong lexicon is worse than none (the governing principle).
/// </remarks>
public sealed class HunspellAffixFile
{
    /// <summary>
    /// Directives without effect on the word forms outside compounds: suggestions, tokenisation, the checker's input and
    /// case, and the compound rules (compounds are never made).
    /// </summary>
    private static readonly HashSet<string> FormNeutral = new(StringComparer.Ordinal)
    {
        "TRY", "KEY", "REP", "MAP", "PHONE", "BREAK", "WORDCHARS", "ICONV", "OCONV", "KEEPCASE", "NOSUGGEST", "WARN",
        "CHECKSHARPS", "MAXNGRAMSUGS", "MAXCPDSUGS", "MAXDIFF", "ONLYMAXDIFF", "NOSPLITSUGS", "SUGSWITHDOTS", "LANG", "NAME",
        "VERSION", "HOME",

        // Ticket 045 (en_US): these only define compound words, which the expander never makes (ordinals such as 21st
        // there); the forms outside compounds are the same with or without them. COMPOUNDFLAG and the others still fail.
        "COMPOUNDRULE", "COMPOUNDMIN",
    };

    private readonly Dictionary<int, AffixClass> _prefixes = [];
    private readonly Dictionary<int, AffixClass> _suffixes = [];
    private readonly SortedSet<string> _formNeutral = new(StringComparer.Ordinal);
    private FlagType _flagType = FlagType.Char;
    private int? _needAffix;
    private int? _forbiddenWord;
    private int? _onlyInCompound;
    private string _ignore = "";
    private bool _fullStrip;

    static HunspellAffixFile() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private HunspellAffixFile(Encoding encoding) => Encoding = encoding;

    private enum FlagType
    {
        Char,
        Long,
        Num,
        Utf8,
    }

    /// <summary>The encoding of the affix file and its dictionary (<c>SET</c>; ISO 8859-1 without it).</summary>
    public Encoding Encoding { get; }

    /// <summary>The directives of the file that have no effect on the word forms, each once, in ordinal order.</summary>
    public IReadOnlyList<string> FormNeutralDirectives => [.. _formNeutral];

    /// <summary>Reads an affix file.</summary>
    /// <param name="bytes">The file's bytes.</param>
    /// <param name="origin">The file's name or path, for the problems.</param>
    /// <exception cref="BuildException">The file is malformed or has a directive that may change the forms and is not supported.</exception>
    public static HunspellAffixFile Parse(byte[] bytes, string origin)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        HunspellAffixFile file = new(EncodingOf(bytes, origin));
        file.Read(Decode(bytes, file.Encoding, origin).Split('\n'), origin);
        return file;
    }

    /// <summary>
    /// The word forms of the dictionary, in any order, repeats allowed, read as they are enumerated: one entry at a time,
    /// never the whole expansion in memory. An entry marked <c>FORBIDDENWORD</c> gives no form, and its word is no form
    /// whichever entry gives it (as Hunspell 1.7.2 checks it; its other forms remain where another entry gives them), so with
    /// <c>FORBIDDENWORD</c> the dictionary is read twice, first for the forbidden words.
    /// </summary>
    /// <param name="openDictionary">Opens the dictionary; called once per pass.</param>
    /// <param name="origin">The dictionary's name or path, for the problems.</param>
    /// <exception cref="BuildException">The dictionary is malformed (on enumeration).</exception>
    public IEnumerable<string> Expand(Func<Stream> openDictionary, string origin)
    {
        ArgumentNullException.ThrowIfNull(openDictionary);
        HashSet<string> forbidden = new(StringComparer.Ordinal);
        if (_forbiddenWord is int forbiddenFlag)
        {
            foreach ((string word, int[] flags) in Entries(openDictionary, origin))
            {
                if (flags.Contains(forbiddenFlag))
                {
                    forbidden.Add(word);
                }
            }
        }

        foreach ((string word, int[] flags) in Entries(openDictionary, origin))
        {
            if ((_forbiddenWord is int f && flags.Contains(f)) || (_onlyInCompound is int c && flags.Contains(c)))
            {
                continue;
            }

            if (!(_needAffix is int n && flags.Contains(n)) && !forbidden.Contains(word))
            {
                yield return word;
            }

            foreach (string form in AffixedForms(word, flags))
            {
                if (!forbidden.Contains(form))
                {
                    yield return form;
                }
            }
        }
    }

    /// <summary>
    /// Every form of a word with at least one affix: a suffix, a second suffix of its continuation classes, a prefix, and a
    /// prefix with the suffixed forms where every affix is a cross product (its condition tested on the suffixed form). An
    /// affix marked <c>ONLYINCOMPOUND</c> gives no form; one marked <c>NEEDAFFIX</c> only with another affix (Hunspell
    /// ignores <c>FORBIDDENWORD</c> on an affix).
    /// </summary>
    private IEnumerable<string> AffixedForms(string word, int[] flags)
    {
        List<(AffixRule Rule, bool Cross)> prefixes = [];
        foreach (int flag in flags)
        {
            if (_prefixes.TryGetValue(flag, out AffixClass? prefixClass))
            {
                foreach (AffixRule rule in prefixClass.Rules.Where(r => !Excluded(r)))
                {
                    prefixes.Add((rule, prefixClass.Cross));
                    if (Apply(rule, word, prefix: true) is string form && !NeedsAffix(rule))
                    {
                        yield return form;
                    }
                }
            }
        }

        foreach (int flag in flags)
        {
            if (!_suffixes.TryGetValue(flag, out AffixClass? suffixClass))
            {
                continue;
            }

            foreach (AffixRule rule in suffixClass.Rules.Where(r => !Excluded(r)))
            {
                if (Apply(rule, word, prefix: false) is not string suffixed)
                {
                    continue;
                }

                if (!NeedsAffix(rule))
                {
                    yield return suffixed;
                }

                foreach (string form in WithPrefixes(suffixed, suffixClass.Cross, prefixes))
                {
                    yield return form;
                }

                foreach (int next in rule.Continuation)
                {
                    if (!_suffixes.TryGetValue(next, out AffixClass? outerClass))
                    {
                        continue;
                    }

                    foreach (AffixRule outer in outerClass.Rules.Where(r => !Excluded(r)))
                    {
                        if (Apply(outer, suffixed, prefix: false) is not string twice)
                        {
                            continue;
                        }

                        if (!NeedsAffix(outer))
                        {
                            yield return twice;
                        }

                        foreach (string form in WithPrefixes(twice, suffixClass.Cross && outerClass.Cross, prefixes))
                        {
                            yield return form;
                        }
                    }
                }
            }
        }
    }

    private IEnumerable<string> WithPrefixes(string suffixed, bool cross, List<(AffixRule Rule, bool Cross)> prefixes)
    {
        if (!cross)
        {
            yield break;
        }

        foreach ((AffixRule rule, bool prefixCross) in prefixes)
        {
            if (prefixCross && Apply(rule, suffixed, prefix: true) is string form)
            {
                yield return form;
            }
        }
    }

    private bool NeedsAffix(AffixRule rule) => _needAffix is int flag && rule.Continuation.Contains(flag);

    private bool Excluded(AffixRule rule) => _onlyInCompound is int only && rule.Continuation.Contains(only);

    /// <summary>
    /// The rule applied to the word, or null where it does not apply: the word is longer than the strip string (or as long,
    /// with <c>FULLSTRIP</c>), starts (prefix) or ends (suffix) with it, and matches the condition there.
    /// </summary>
    private string? Apply(AffixRule rule, string word, bool prefix)
    {
        bool longEnough = word.Length > rule.Strip.Length || (_fullStrip && word.Length == rule.Strip.Length);
        if (!longEnough || !rule.Condition.Matches(word, prefix))
        {
            return null;
        }

        if (prefix)
        {
            return word.StartsWith(rule.Strip, StringComparison.Ordinal) ? rule.Append + word[rule.Strip.Length..] : null;
        }

        return word.EndsWith(rule.Strip, StringComparison.Ordinal) ? word[..^rule.Strip.Length] + rule.Append : null;
    }

    /// <summary>The dictionary's entries: the count on the first line, then a word per line with its flags.</summary>
    private IEnumerable<(string Word, int[] Flags)> Entries(Func<Stream> openDictionary, string origin)
    {
        using StreamReader reader = new(openDictionary(), Strict(Encoding), detectEncodingFromByteOrderMarks: false);
        string? first = ReadLine(reader, origin, 1);
        if (first is null || !int.TryParse(first.TrimStart('﻿').Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _))
        {
            throw new BuildException($"{origin}, line 1: expected the number of entries.");
        }

        int number = 1;
        while (ReadLine(reader, origin, ++number) is string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            (string word, string flags) = SplitEntry(line);
            word = RemoveIgnored(word);
            if (word.Length > 0)
            {
                yield return (word, ParseFlags(flags, origin, number));
            }
        }
    }

    private static string? ReadLine(StreamReader reader, string origin, int number)
    {
        try
        {
            return reader.ReadLine();
        }
        catch (DecoderFallbackException)
        {
            throw new BuildException($"{origin}, line {number}: not valid {reader.CurrentEncoding.WebName}.");
        }
    }

    /// <summary>
    /// A dictionary line's word and flags: morphological fields (after a tab, or after a space before a field such as
    /// <c>po:noun</c>) are dropped; the flags follow the first slash that is not escaped as <c>\/</c>.
    /// </summary>
    private static (string Word, string Flags) SplitEntry(string line)
    {
        int tab = line.IndexOf('\t', StringComparison.Ordinal);
        string entry = tab >= 0 ? line[..tab] : line;
        for (int i = 0; i + 3 < entry.Length; i++)
        {
            if (entry[i] == ' ' && char.IsAsciiLetter(entry[i + 1]) && char.IsAsciiLetter(entry[i + 2]) && entry[i + 3] == ':')
            {
                entry = entry[..i];
                break;
            }
        }

        entry = entry.TrimEnd();
        for (int i = 1; i < entry.Length; i++)
        {
            if (entry[i] == '/' && entry[i - 1] != '\\')
            {
                return (entry[..i].Replace("\\/", "/", StringComparison.Ordinal), entry[(i + 1)..]);
            }
        }

        return (entry.Replace("\\/", "/", StringComparison.Ordinal), "");
    }

    private void Read(string[] lines, string origin)
    {
        List<(AffixRule Rule, bool IsPrefix)> rules = [];
        for (int i = 0; i < lines.Length; i++)
        {
            string[] fields = Fields(lines[i]);
            if (fields.Length == 0 || fields[0].StartsWith('#'))
            {
                continue;
            }

            string at = $"{origin}, line {i + 1}";
            switch (fields[0])
            {
                case "SET":
                    break;
                case "FLAG":
                    _flagType = fields.Length > 1 ? fields[1] switch
                    {
                        "long" => FlagType.Long,
                        "num" => FlagType.Num,
                        "UTF-8" => FlagType.Utf8,
                        _ => throw new BuildException($"{at}: the flag type {fields[1]} is not supported."),
                    } : throw new BuildException($"{at}: expected FLAG <type>.");
                    break;
                case "PFX" or "SFX":
                    i = ReadClass(lines, i, fields, origin, rules);
                    break;
                case "NEEDAFFIX" or "PSEUDOROOT":
                    _needAffix = SingleFlag(fields, at);
                    break;
                case "FORBIDDENWORD":
                    _forbiddenWord = SingleFlag(fields, at);
                    break;
                case "ONLYINCOMPOUND":
                    _onlyInCompound = SingleFlag(fields, at);
                    break;
                case "IGNORE":
                    _ignore = fields.Length > 1 ? fields[1] : throw new BuildException($"{at}: expected IGNORE <characters>.");
                    break;
                case "FULLSTRIP":
                    _fullStrip = true;
                    break;
                case string directive when FormNeutral.Contains(directive):
                    _formNeutral.Add(directive);
                    break;
                default:
                    throw new BuildException($"{at}: the directive {fields[0]} is not supported; it may change the word forms.");
            }
        }

        foreach ((AffixRule rule, bool isPrefix) in rules)
        {
            if (isPrefix && rule.Continuation.Any(f => _prefixes.ContainsKey(f) || _suffixes.ContainsKey(f)))
            {
                throw new BuildException($"{origin}, line {rule.Line}: continuation classes of a prefix are not supported.");
            }

            if (!isPrefix && rule.Continuation.Any(_prefixes.ContainsKey))
            {
                throw new BuildException($"{origin}, line {rule.Line}: a prefix in a suffix's continuation classes is not supported.");
            }
        }

        // IGNORE may come after the affixes it applies to.
        if (_ignore.Length > 0)
        {
            foreach (AffixClass affixClass in _prefixes.Values.Concat(_suffixes.Values))
            {
                for (int r = 0; r < affixClass.Rules.Count; r++)
                {
                    AffixRule rule = affixClass.Rules[r];
                    affixClass.Rules[r] = rule with { Strip = RemoveIgnored(rule.Strip), Append = RemoveIgnored(rule.Append) };
                }
            }
        }
    }

    /// <summary>Reads an affix class, its header at <paramref name="header"/> and its rules after it; returns the last line read.</summary>
    private int ReadClass(string[] lines, int header, string[] fields, string origin, List<(AffixRule Rule, bool IsPrefix)> rules)
    {
        string kind = fields[0];
        string at = $"{origin}, line {header + 1}";
        if (fields.Length < 4 || fields[2] is not ("Y" or "N")
            || !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out int count)
            || TryFlag(fields[1]) is not int flag)
        {
            throw new BuildException($"{at}: expected {kind} <flag> <Y or N> <count>.");
        }

        Dictionary<int, AffixClass> classes = kind == "PFX" ? _prefixes : _suffixes;
        if (classes.ContainsKey(flag))
        {
            throw new BuildException($"{at}: {kind} {fields[1]} is declared twice.");
        }

        AffixClass affixClass = new(fields[2] == "Y", []);
        classes[flag] = affixClass;
        int line = header;
        while (affixClass.Rules.Count < count)
        {
            if (++line >= lines.Length)
            {
                throw new BuildException($"{at}: {kind} {fields[1]} declares {count} rules, {affixClass.Rules.Count} follow.");
            }

            string[] rule = Fields(lines[line]);
            if (rule.Length == 0 || rule[0].StartsWith('#'))
            {
                continue;
            }

            string ruleAt = $"{origin}, line {line + 1}";
            if (rule.Length < 4 || rule[0] != kind || TryFlag(rule[1]) != flag)
            {
                throw new BuildException($"{ruleAt}: expected a rule of {kind} {fields[1]}.");
            }

            int slash = rule[3].IndexOf('/', StringComparison.Ordinal);
            string append = slash >= 0 ? rule[3][..slash] : rule[3];
            int[] continuation = slash >= 0 ? ParseFlags(rule[3][(slash + 1)..], origin, line + 1) : [];
            string condition = rule.Length > 4 ? rule[4] : ".";
            AffixRule parsed = new(
                Zero(rule[2]),
                Zero(append),
                AffixCondition.Parse(condition) ?? throw new BuildException($"{ruleAt}: the condition '{condition}' is malformed."),
                continuation,
                line + 1);
            affixClass.Rules.Add(parsed);
            rules.Add((parsed, kind == "PFX"));
        }

        return line;
    }

    private static string Zero(string text) => text == "0" ? "" : text;

    private int SingleFlag(string[] fields, string at) =>
        fields.Length > 1 && TryFlag(fields[1]) is int flag ? flag : throw new BuildException($"{at}: expected {fields[0]} <flag>.");

    /// <summary>One flag as an affix class or a flag directive names it; null where it is malformed.</summary>
    private int? TryFlag(string text)
    {
        switch (_flagType)
        {
            case FlagType.Char:
                byte[] bytes = Encoding.GetBytes(text);
                return bytes.Length > 0 ? bytes[0] : null;
            case FlagType.Long:
                byte[] pair = Encoding.GetBytes(text);
                return pair.Length == 2 ? (pair[0] << 8) | pair[1] : null;
            case FlagType.Num:
                return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number is > 0 and <= 65535 ? number : null;
            default:
                return text.Length == 1 ? text[0] : null;
        }
    }

    /// <summary>The flags of a dictionary entry or a continuation: bytes (char), byte pairs (long), numbers or characters.</summary>
    private int[] ParseFlags(string text, string origin, int line)
    {
        if (text.Length == 0)
        {
            return [];
        }

        switch (_flagType)
        {
            case FlagType.Char:
                return [.. Encoding.GetBytes(text).Select(b => (int)b)];
            case FlagType.Long:
                byte[] bytes = Encoding.GetBytes(text);
                if (bytes.Length % 2 != 0)
                {
                    throw new BuildException($"{origin}, line {line}: the long flags '{text}' are not pairs.");
                }

                return [.. Enumerable.Range(0, bytes.Length / 2).Select(i => (bytes[2 * i] << 8) | bytes[(2 * i) + 1])];
            case FlagType.Num:
                return [.. text.Split(',').Select(n => int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out int flag) && flag is > 0 and <= 65535
                    ? flag
                    : throw new BuildException($"{origin}, line {line}: the numeric flags '{text}' are malformed."))];
            default:
                return [.. text.Select(c => (int)c)];
        }
    }

    private string RemoveIgnored(string text) =>
        _ignore.Length == 0 || text.IndexOfAny(_ignore.ToCharArray()) < 0 ? text : string.Concat(text.Where(c => !_ignore.Contains(c, StringComparison.Ordinal)));

    private static string[] Fields(string line) => line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The encoding named by <c>SET</c> (ISO 8859-1 without it); the directive is ASCII, so it is found in Latin-1.</summary>
    private static Encoding EncodingOf(byte[] bytes, string origin)
    {
        string[] lines = Encoding.Latin1.GetString(bytes).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string[] fields = Fields(lines[i].TrimStart('ï', '»', '¿'));
            if (fields.Length >= 2 && fields[0] == "SET")
            {
                string? name = fields[1].ToUpperInvariant() switch
                {
                    "UTF-8" => "utf-8",
                    "KOI8-R" => "koi8-r",
                    "KOI8-U" => "koi8-u",
                    "MICROSOFT-CP1251" => "windows-1251",
                    string iso when iso.StartsWith("ISO8859-", StringComparison.Ordinal) => "iso-8859-" + iso["ISO8859-".Length..],
                    _ => null,
                };
                string unsupported = $"{origin}, line {i + 1}: the encoding {fields[1]} is not supported.";
                try
                {
                    return Strict(Encoding.GetEncoding(name ?? throw new BuildException(unsupported)));
                }
                catch (ArgumentException)
                {
                    throw new BuildException(unsupported);
                }
            }
        }

        return Strict(Encoding.Latin1);
    }

    private static Encoding Strict(Encoding encoding) =>
        Encoding.GetEncoding(encoding.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    private static string Decode(byte[] bytes, Encoding encoding, string origin)
    {
        ReadOnlySpan<byte> body = bytes.AsSpan();
        ReadOnlySpan<byte> preamble = encoding.GetPreamble();
        if (body.StartsWith(preamble) && preamble.Length > 0)
        {
            body = body[preamble.Length..];
        }
        else if (body.StartsWith("﻿"u8))
        {
            body = body[3..];
        }

        try
        {
            return encoding.GetString(body);
        }
        catch (DecoderFallbackException)
        {
            throw new BuildException($"{origin}: not valid {encoding.WebName}.");
        }
    }

    /// <summary>The rules of one <c>PFX</c> or <c>SFX</c> flag, and whether they combine with the other kind.</summary>
    private sealed record AffixClass(bool Cross, List<AffixRule> Rules);

    /// <summary>One affix rule: strip, append (both may be empty), condition, continuation flags, and its line.</summary>
    private sealed record AffixRule(string Strip, string Append, AffixCondition Condition, int[] Continuation, int Line);
}
