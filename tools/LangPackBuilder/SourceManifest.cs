using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LangPackBuilder;

/// <summary>
/// A source manifest (CONTEXT; <c>data/sources/&lt;bcp47&gt;.json</c>, format in <c>data/sources/README.md</c>, ticket 043):
/// one language's pack version and language facts and its pinned upstream sources. One exists only when its JSON is well
/// formed and every source passes the licence policy (<see cref="LicensePolicy"/>), so the pipeline can rely on it.
/// </summary>
public sealed partial class SourceManifest
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private SourceManifest(
        string language,
        string packVersion,
        string script,
        string alphabet,
        string inWordChars,
        byte minVetoFreq,
        IReadOnlyDictionary<char, char> spellingVariants,
        string oneLetterWords,
        IReadOnlyDictionary<string, IReadOnlyList<string>> shortWords,
        IReadOnlyDictionary<string, IReadOnlyList<string>> sentenceStartWords,
        IReadOnlyDictionary<string, IReadOnlyList<string>> preferredTwins,
        IReadOnlyDictionary<string, IReadOnlyList<string>> dominantTwins,
        IReadOnlySet<string> notWords,
        IReadOnlyList<SourceEntry> sources)
    {
        Language = language;
        PackVersion = packVersion;
        Script = script;
        Alphabet = alphabet;
        InWordChars = inWordChars;
        MinVetoFreq = minVetoFreq;
        SpellingVariants = spellingVariants;
        OneLetterWords = oneLetterWords;
        ShortWords = shortWords;
        SentenceStartWords = sentenceStartWords;
        PreferredTwins = preferredTwins;
        DominantTwins = dominantTwins;
        NotWords = notWords;
        Sources = sources;
    }

    /// <summary>The pack's BCP-47 language.</summary>
    public string Language { get; }

    /// <summary>The pack's version, SemVer 2.0.</summary>
    public string PackVersion { get; }

    /// <summary>The manifest's <c>script</c> (CONTEXT: script).</summary>
    public string Script { get; }

    /// <summary>The manifest's <c>alphabet</c>: every letter of the language, lower and upper case.</summary>
    public string Alphabet { get; }

    /// <summary>The manifest's <c>inWordChars</c> (CONTEXT: in-word character); may be empty.</summary>
    public string InWordChars { get; }

    /// <summary>The manifest's <c>minVetoFreq</c>.</summary>
    public byte MinVetoFreq { get; }

    /// <summary>
    /// The manifest's <c>spellingVariants</c> (CONTEXT: spelling variant; ticket 058): each variant letter to the base
    /// letter it folds into, both lower-case letters of the alphabet; capital letters follow their lower case. May be empty.
    /// </summary>
    public IReadOnlyDictionary<char, char> SpellingVariants { get; }

    /// <summary>
    /// The manifest's <c>oneLetterWords</c> (ADR-0047, ticket 037), in the file's order: the only one-letter forms the
    /// lexicon keeps, each a lower-case letter of the alphabet; its capital letter follows it. May be empty.
    /// </summary>
    public string OneLetterWords { get; }

    /// <summary>
    /// The manifest's <c>shortWords</c> (ADR-0049, ADR-0081): each listed short word, one or two lower-case letters of the
    /// alphabet, to the other languages from whose layouts it may be typed, in the file's order. May be empty.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ShortWords { get; }

    /// <summary>
    /// The manifest's <c>sentenceStartWords</c> (ADR-0056, ticket 112), in the form of <see cref="ShortWords"/>, but each word of two letters or more (ADR-0069): the words that
    /// may convert on their own at a sentence start. No word is in both. May be empty.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> SentenceStartWords { get; }

    /// <summary>
    /// The manifest's <c>preferredTwins</c> (ADR-0063, ticket 120), in the form of <see cref="ShortWords"/> but each word of three
    /// letters or more: the words that win over the text the same keys type in another language of their script. May be empty.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> PreferredTwins { get; }

    /// <summary>
    /// The manifest's <c>dominantTwins</c> (ADR-0078, ticket 137), in the form of <see cref="PreferredTwins"/>: the words that win over that text
    /// anywhere in a message, not at a sentence start alone. No word is in both. May be empty.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> DominantTwins { get; }

    /// <summary>
    /// The manifest's <c>notWords</c> (ADR-0056, ADR-0060): symbols, units and abbreviations the sources hold as words, each two or
    /// three lower-case letters of the alphabet; the lexicon keeps them in no case. May be empty.
    /// </summary>
    public IReadOnlySet<string> NotWords { get; }

    /// <summary>The sources, in the order the file lists them: the order of the licence ledger.</summary>
    public IReadOnlyList<SourceEntry> Sources { get; }

    /// <summary>Reads a source manifest and checks it against its format and the licence policy.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="origin">The file's name or path, which every problem starts with.</param>
    /// <exception cref="BuildException">Every problem found, each naming the source it is about.</exception>
    public static SourceManifest Parse(string json, string origin)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(origin);
        ManifestJson? file;
        try
        {
            file = JsonSerializer.Deserialize<ManifestJson>(json, _options);
        }
        catch (JsonException exception)
        {
            throw new BuildException($"{origin}: not a valid source manifest: {exception.Message}", exception);
        }

        if (file is null)
        {
            throw new BuildException($"{origin}: not a valid source manifest: it is null.");
        }

        List<string> problems = [];
        foreach ((string field, string? value) in (ReadOnlySpan<(string, string?)>)[
            ("language", file.Language), ("packVersion", file.PackVersion), ("script", file.Script), ("alphabet", file.Alphabet)])
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                problems.Add($"{origin}: '{field}' is missing or empty.");
            }
        }

        if (file.InWordChars is null)
        {
            problems.Add($"{origin}: 'inWordChars' is missing (it may be empty).");
        }

        if (file.MinVetoFreq is not (>= byte.MinValue and <= byte.MaxValue))
        {
            problems.Add($"{origin}: 'minVetoFreq' is missing or not an integer from 0 to 255.");
        }

        Dictionary<char, char> variants = [];
        if (file.SpellingVariants is null)
        {
            problems.Add($"{origin}: 'spellingVariants' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            // Without an alphabet, which is a problem of its own, no letter could be checked.
            problems.AddRange(ProblemsOf(file.SpellingVariants, file.Alphabet, variants).Select(problem => $"{origin}: 'spellingVariants': {problem}."));
        }

        string oneLetterWords = "";
        if (file.OneLetterWords is null)
        {
            problems.Add($"{origin}: 'oneLetterWords' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            List<string> wordProblems = [.. OneLetterProblemsOf(file.OneLetterWords, file.Alphabet)];
            problems.AddRange(wordProblems.Select(problem => $"{origin}: 'oneLetterWords': {problem}."));
            if (wordProblems.Count == 0)
            {
                oneLetterWords = string.Concat(file.OneLetterWords);
            }
        }

        Dictionary<string, IReadOnlyList<string>> shortWords = new(StringComparer.Ordinal);
        if (file.ShortWords is null)
        {
            problems.Add($"{origin}: 'shortWords' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            problems.AddRange(ListProblemsOf(IsOneOrTwoLetters, "one or two lower-case letters", file.ShortWords, file.Alphabet, file.Language, shortWords).Select(problem => $"{origin}: 'shortWords': {problem}."));
        }

        Dictionary<string, IReadOnlyList<string>> sentenceStartWords = new(StringComparer.Ordinal);
        if (file.SentenceStartWords is null)
        {
            problems.Add($"{origin}: 'sentenceStartWords' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            problems.AddRange(ListProblemsOf(IsTwoLettersOrMore, "two lower-case letters or more", file.SentenceStartWords, file.Alphabet, file.Language, sentenceStartWords)
                .Concat(sentenceStartWords.Keys.Where(shortWords.ContainsKey).Select(word => $"'{word}' is in 'shortWords' too"))
                .Select(problem => $"{origin}: 'sentenceStartWords': {problem}."));
        }

        Dictionary<string, IReadOnlyList<string>> preferredTwins = new(StringComparer.Ordinal);
        if (file.PreferredTwins is null)
        {
            problems.Add($"{origin}: 'preferredTwins' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            problems.AddRange(ListProblemsOf(IsThreeLettersOrMore, "three lower-case letters or more", file.PreferredTwins, file.Alphabet, file.Language, preferredTwins)
                .Select(problem => $"{origin}: 'preferredTwins': {problem}."));
        }

        Dictionary<string, IReadOnlyList<string>> dominantTwins = new(StringComparer.Ordinal);
        if (file.DominantTwins is null)
        {
            problems.Add($"{origin}: 'dominantTwins' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            problems.AddRange(ListProblemsOf(IsThreeLettersOrMore, "three lower-case letters or more", file.DominantTwins, file.Alphabet, file.Language, dominantTwins)
                .Concat(dominantTwins.Keys.Where(preferredTwins.ContainsKey).Select(word => $"'{word}' is in 'preferredTwins' too"))
                .Select(problem => $"{origin}: 'dominantTwins': {problem}."));
        }

        HashSet<string> notWords = new(StringComparer.Ordinal);
        if (file.NotWords is null)
        {
            problems.Add($"{origin}: 'notWords' is missing (it may be empty).");
        }
        else if (!string.IsNullOrWhiteSpace(file.Alphabet))
        {
            problems.AddRange(file.NotWords
                .Select(word => word?.Length is not (2 or 3) || !AreLetters(word, file.Alphabet) ? $"'{word}' is not two or three lower-case letters of the alphabet"
                    : shortWords.ContainsKey(word!) || sentenceStartWords.ContainsKey(word!) ? $"'{word}' is in 'shortWords' or 'sentenceStartWords' too"
                    : preferredTwins.ContainsKey(word!) ? $"'{word}' is in 'preferredTwins' too"
                    : dominantTwins.ContainsKey(word!) ? $"'{word}' is in 'dominantTwins' too"
                    : !notWords.Add(word!) ? $"'{word}' is listed twice"
                    : null)
                .OfType<string>()
                .Select(problem => $"{origin}: 'notWords': {problem}."));
        }

        List<SourceEntry> sources = [];
        if (file.Sources is null or { Count: 0 })
        {
            problems.Add($"{origin}: it lists no sources.");
        }
        else
        {
            HashSet<string> names = new(StringComparer.Ordinal);
            for (int i = 0; i < file.Sources.Count; i++)
            {
                SourceJson? source = file.Sources[i];
                string label = string.IsNullOrWhiteSpace(source?.Name) ? $"source #{i + 1}" : $"source '{source.Name}'";
                if (source is null)
                {
                    problems.Add($"{origin}: {label} is null.");
                    continue;
                }

                List<string> clauses = [.. ProblemsOf(source)];
                problems.AddRange(clauses.Select(clause => $"{origin}: {label}: {clause}."));
                if (!string.IsNullOrWhiteSpace(source.Name) && !names.Add(source.Name))
                {
                    problems.Add($"{origin}: two sources are named '{source.Name}'.");
                }

                if (clauses.Count == 0)
                {
                    sources.Add(new SourceEntry(
                        source.Name!, source.Adapter!, source.Version!, FilesOf(source), source.License!, source.Attribution!));
                }
            }
        }

        if (problems.Count > 0)
        {
            throw new BuildException(problems);
        }

        return new SourceManifest(
            file.Language!, file.PackVersion!, file.Script!, file.Alphabet!, file.InWordChars!, (byte)file.MinVetoFreq!.Value, variants, oneLetterWords, shortWords, sentenceStartWords, preferredTwins, dominantTwins, notWords, sources);
    }

    /// <summary>The problems of the spelling variants; the pairs that have none go into <paramref name="variants"/>.</summary>
    private static IEnumerable<string> ProblemsOf(Dictionary<string, string?> pairs, string alphabet, Dictionary<char, char> variants)
    {
        foreach ((string variant, string? letter) in pairs)
        {
            string? problem = LetterProblemOf(variant, alphabet) ?? LetterProblemOf(letter, alphabet) ?? (variant == letter ? $"'{variant}' is its own variant" : null);
            if (problem is null)
            {
                variants.Add(variant[0], letter![0]);
            }
            else
            {
                yield return problem;
            }
        }

        foreach (char letter in variants.Values.Where(variants.ContainsKey).Distinct().Order())
        {
            yield return $"'{letter}' is both a variant and a base letter";
        }
    }

    /// <summary>The problems of the one-letter words: each one lower-case letter of the alphabet, none listed twice.</summary>
    private static IEnumerable<string> OneLetterProblemsOf(List<string?> words, string alphabet)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string? word in words)
        {
            if (LetterProblemOf(word, alphabet) is { } problem)
            {
                yield return problem;
            }
            else if (!seen.Add(word!))
            {
                yield return $"'{word}' is listed twice";
            }
        }
    }

    /// <summary>
    /// The problems of the short words (ADR-0049), the sentence-start words (ADR-0056) or the preferred twins (ADR-0063): each lower-case letters of the alphabet, as many as the list takes, listed for at least one
    /// language, none blank, none twice, never the pack's own; the words that have none go into <paramref name="words"/>.
    /// </summary>
    private static IEnumerable<string> ListProblemsOf(
        Func<string?, string, bool> isWord, string letters, Dictionary<string, List<string?>?> listed, string alphabet, string? language, Dictionary<string, IReadOnlyList<string>> words)
    {
        foreach ((string word, List<string?>? languages) in listed)
        {
            if (!isWord(word, alphabet))
            {
                yield return $"'{word}' is not {letters} of the alphabet";
                continue;
            }

            if (languages is null or { Count: 0 })
            {
                yield return $"'{word}' is listed for no language";
                continue;
            }

            string? problem = languages.Any(string.IsNullOrWhiteSpace) ? $"'{word}' is listed for a blank language"
                : languages.Contains(language, StringComparer.Ordinal) ? $"'{word}' is listed for the pack's own language"
                : languages.GroupBy(source => source, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1) is { } twice ? $"'{word}' lists '{twice.Key}' twice"
                : null;
            if (problem is not null)
            {
                yield return problem;
                continue;
            }

            words.Add(word, [.. languages.Select(source => source!)]);
        }
    }

    private static bool IsOneOrTwoLetters(string? word, string alphabet) => word?.Length is 1 or 2 && AreLetters(word, alphabet);

    private static bool IsTwoLettersOrMore(string? word, string alphabet) => word?.Length >= 2 && AreLetters(word, alphabet);

    private static bool IsThreeLettersOrMore(string? word, string alphabet) => word?.Length >= 3 && AreLetters(word, alphabet);

    private static bool AreLetters(string word, string alphabet) => word.All(letter => LetterProblemOf(letter.ToString(), alphabet) is null);

    private static string? LetterProblemOf(string? letter, string alphabet) =>
        letter?.Length != 1 ? $"'{letter}' is not one letter"
        : !char.IsLetter(letter[0]) || char.ToLowerInvariant(letter[0]) != letter[0] || !alphabet.Contains(letter[0], StringComparison.Ordinal)
            ? $"'{letter}' is not a lower-case letter of the alphabet"
            : null;

    private static IEnumerable<string> ProblemsOf(SourceJson source)
    {
        foreach ((string field, string? value) in ((string, string?)[])[
            ("name", source.Name), ("adapter", source.Adapter), ("version", source.Version), ("attribution", source.Attribution)])
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                yield return $"it has no {field}";
            }
        }

        if (source.Files is null)
        {
            foreach (string problem in ProblemsOf(source.Url, source.Sha256, "its"))
            {
                yield return problem;
            }
        }
        else if (source.Url is not null || source.Sha256 is not null)
        {
            yield return "it gives both 'files' and a 'url' or 'sha256'; give one or the other";
        }
        else if (source.Files.Count == 0)
        {
            yield return "its 'files' are empty";
        }
        else
        {
            for (int i = 0; i < source.Files.Count; i++)
            {
                foreach (string problem in ProblemsOf(source.Files[i]?.Url, source.Files[i]?.Sha256, $"its file #{i + 1}:"))
                {
                    yield return problem;
                }
            }
        }

        foreach (string problem in LicensePolicy.Problems(source.License, source.NonCommercial, source.NoDerivatives))
        {
            yield return problem;
        }
    }

    /// <summary>A file's problems, each starting with <paramref name="owner"/> (<c>its</c>, or <c>its file #n:</c>).</summary>
    private static IEnumerable<string> ProblemsOf(string? url, string? sha256, string owner)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            yield return $"{owner} URL is not an absolute HTTPS URL";
        }

        if (sha256 is null || !Sha256Hex().IsMatch(sha256))
        {
            yield return $"{owner} SHA-256 is not 64 lower-case hex digits";
        }
    }

    private static List<SourceFile> FilesOf(SourceJson source) => source.Files is null
        ? [new SourceFile(new Uri(source.Url!), source.Sha256!)]
        : [.. source.Files.Select(file => new SourceFile(new Uri(file!.Url!), file.Sha256!))];

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Hex();

    private sealed class ManifestJson
    {
        public string? Language { get; set; }

        public string? PackVersion { get; set; }

        public string? Script { get; set; }

        public string? Alphabet { get; set; }

        public string? InWordChars { get; set; }

        public int? MinVetoFreq { get; set; }

        public Dictionary<string, string?>? SpellingVariants { get; set; }

        public List<string?>? OneLetterWords { get; set; }

        public Dictionary<string, List<string?>?>? ShortWords { get; set; }

        public Dictionary<string, List<string?>?>? SentenceStartWords { get; set; }

        public Dictionary<string, List<string?>?>? PreferredTwins { get; set; }

        public Dictionary<string, List<string?>?>? DominantTwins { get; set; }

        public List<string?>? NotWords { get; set; }

        public List<SourceJson?>? Sources { get; set; }
    }

    private sealed class SourceJson
    {
        public string? Name { get; set; }

        public string? Adapter { get; set; }

        public string? Version { get; set; }

        public string? Url { get; set; }

        public string? Sha256 { get; set; }

        public string? License { get; set; }

        public string? Attribution { get; set; }

        public bool? NonCommercial { get; set; }

        public bool? NoDerivatives { get; set; }

        public List<FileJson?>? Files { get; set; }
    }

    private sealed class FileJson
    {
        public string? Url { get; set; }

        public string? Sha256 { get; set; }
    }
}
