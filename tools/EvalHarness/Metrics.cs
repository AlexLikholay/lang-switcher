namespace EvalHarness;

/// <summary>
/// What a run counts of the engine's content-free diagnostics (ticket 026): each no action by its reason
/// (<c>NoAction.&lt;reason&gt;</c>), each candidate the token filter blocked (<c>Filter.&lt;reason&gt;</c>) and each correction
/// outcome (<c>Outcome.&lt;outcome&gt;</c>), by name in ordinal order. <c>Outcome.SwitchUnconfirmed</c> is left out: the
/// harness refuses every layout switch, so that each token is typed in the mode's layout.
/// </summary>
internal sealed class Counters
{
    private readonly SortedDictionary<string, int> _counts = new(StringComparer.Ordinal);

    /// <summary>The counts, by name.</summary>
    internal IReadOnlyDictionary<string, int> Counts => _counts;

    /// <summary>Counts one event.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="count">How many.</param>
    internal void Add(string name, int count = 1) => _counts[name] = _counts.GetValueOrDefault(name) + count;

    /// <summary>
    /// The counter of the typo hints the engine showed (ticket 080). The engine reports a hint through its observer and a
    /// content-free diagnostic from ticket 082 on, which the harness's sink counts under this name; until then it is 0.
    /// </summary>
    internal const string TypoHint = "Typo.Hint";

    /// <summary>Adds another run's counts.</summary>
    internal void Add(Counters other)
    {
        foreach ((string name, int count) in other._counts)
        {
            Add(name, count);
        }
    }
}

/// <summary>
/// A short word a run changed (ADR-0048, ticket 037): a token of 1–2 keys, which only the retroactive pair changes, by its
/// own text and the text it became. In broken text it is right where the two are equal.
/// </summary>
/// <param name="Text">The token's own text.</param>
/// <param name="Became">What the surface shows of it after the run.</param>
internal readonly record struct ShortWordChange(string Text, string Became);

/// <summary>
/// The metrics of clean text of one language, typed in its own layout (ADR-0023): every change is a false positive.
/// </summary>
/// <param name="language">The language.</param>
internal sealed class CleanMetrics(string language)
{
    /// <summary>The language.</summary>
    internal string Language { get; } = language;

    /// <summary>The documents of the language.</summary>
    internal int Documents { get; set; }

    /// <summary>The tokens typed.</summary>
    internal int Words { get; set; }

    /// <summary>The tokens left out: a character of theirs cannot be typed in any installed layout.</summary>
    internal int Skipped { get; set; }

    /// <summary>
    /// The tokens typed in another installed layout, after the user's own switch, since the language's layout cannot type
    /// them (ticket 051: mixed-language text); they count among <see cref="Words"/>.
    /// </summary>
    internal int Switched { get; set; }

    /// <summary>The tokens the engine changed.</summary>
    internal int FalsePositives { get; set; }

    /// <summary>The short words changed, each a false positive, with their counts (ADR-0048).</summary>
    internal SortedDictionary<ShortWordChange, int> ShortWordChanges { get; } = new(ShortWordChangeOrder.Instance);

    /// <summary>The false positives that are listed short words converted on their own (ADR-0049): decided with <c>short.verified</c>.</summary>
    internal int ShortWordConversions { get; set; }

    /// <summary>The tokens whose first letter is upper case (ticket 041: looked up in their lower-cased form).</summary>
    internal int CapitalisedWords { get; set; }

    /// <summary>The capitalised tokens the engine changed.</summary>
    internal int CapitalisedFalsePositives { get; set; }

    /// <summary>
    /// The false positives that are typo corrections of the current language (tickets 080, 084): changed by a correction of
    /// the typo sets, a corpus typo fix left out.
    /// </summary>
    internal int TypoCorrections { get; set; }

    /// <summary>The false positives that are combined corrections (ticket 084): changed by a correction of the combined sets.</summary>
    internal int CombinedCorrections { get; set; }

    /// <summary>The moved Spaces (ADR-0076), each two false positives; a listed slip's left out.</summary>
    internal int SpaceCorrections { get; set; }

    /// <summary>
    /// The typo corrections of listed misspellings into their word (ADR-0041, ticket 084): corpus typo fixes, no false
    /// positives.
    /// </summary>
    internal int CorpusTypoFixes { get; set; }

    /// <summary>The typo hints shown on the language's clean text (tickets 080, 084), a hint of a listed misspelling's word left out.</summary>
    internal int TypoHints { get; set; }

    /// <summary>The typo hints of a listed misspelling's word (ADR-0041, ticket 084): no hint the target counts.</summary>
    internal int CorpusTypoHints { get; set; }

    /// <summary>The engine's diagnostics.</summary>
    internal Counters Counters { get; } = new();
}

/// <summary>
/// The metrics of typo text (ticket 080, ADR-0035): the documents with synthetic typos, typed in their own layout (typo
/// mode: <see cref="From"/> and <see cref="To"/> are the document's language) or with its layout's keys in another installed
/// layout (combined mode: from that layout's language to the document's). Only documents with a typo are typed; only the
/// typo tokens are scored, and in combined mode only those whose keys type other text in the layout typed in. The real-typo
/// mode (ticket 088) counts the documents of a real-typo corpus, typed in their own layout, alike.
/// </summary>
/// <param name="from">The language of the layout typed in.</param>
/// <param name="to">The documents' language.</param>
internal sealed class TypoMetrics(string from, string to)
{
    /// <summary>The language of the layout typed in.</summary>
    internal string From { get; } = from;

    /// <summary>The documents' language.</summary>
    internal string To { get; } = to;

    /// <summary>Whether these are the metrics of combined mode.</summary>
    internal bool Combined => From != To;

    /// <summary>The documents typed: those with a typo.</summary>
    internal int Documents { get; set; }

    /// <summary>The tokens of those documents typed.</summary>
    internal int Words { get; set; }

    /// <summary>The typo tokens.</summary>
    internal int TypoTokens { get; set; }

    /// <summary>The typo tokens the engine turned into their original.</summary>
    internal int Corrected { get; set; }

    /// <summary>The typo tokens the engine turned into a text that is neither as typed nor their original: wrong fixes.</summary>
    internal int WrongFixes { get; set; }

    /// <summary>The correctable typo tokens.</summary>
    internal int Correctable { get; set; }

    /// <summary>The correctable typo tokens corrected.</summary>
    internal int CorrectableCorrected { get; set; }

    /// <summary>The typo hints shown on the documents.</summary>
    internal int Hints => Counters.Counts.GetValueOrDefault(Counters.TypoHint);

    /// <summary>The typo tokens by the kind of their edit.</summary>
    internal SortedDictionary<TypoEditKind, int> Kinds { get; } = [];

    /// <summary>The typo tokens that are not correctable, by the first rule that rules them out.</summary>
    internal SortedDictionary<TypoCorrectability, int> NotCorrectable { get; } = [];

    /// <summary>
    /// Real-typo mode only (ticket 088): the real typos not typed, as their own layout cannot type the typo or its original
    /// (a character of another script). Synthetic typos are made typable.
    /// </summary>
    internal int Skipped { get; set; }

    /// <summary>
    /// Real-typo mode only (ticket 088): the typo tokens whose substitution or insertion is a key that neighbours the letters'
    /// own (<see cref="RealTypoPairs.ByNeighbourKey"/>); every synthetic substitution and insertion is.
    /// </summary>
    internal int NeighbourKeys { get; set; }

    /// <summary>The engine's diagnostics.</summary>
    internal Counters Counters { get; } = new();
}

/// <summary>
/// The metrics of broken text in one conversion direction (ADR-0023): text of the target language typed with its layout's
/// keys while a layout of the source language is current.
/// </summary>
/// <param name="from">The source language: the language of the layout typed in.</param>
/// <param name="to">The target language: the text's own.</param>
internal sealed class BrokenMetrics(string from, string to)
{
    /// <summary>The source language.</summary>
    internal string From { get; } = from;

    /// <summary>The target language.</summary>
    internal string To { get; } = to;

    /// <summary>The tokens typed.</summary>
    internal int Words { get; set; }

    /// <summary>The tokens whose keys type other text in the layout typed in than in their own.</summary>
    internal int Broken { get; set; }

    /// <summary>The broken tokens the engine turned back into their own text.</summary>
    internal int Corrected { get; set; }

    /// <summary>The tokens the engine changed into a text that is neither as typed nor their own: the wrong language.</summary>
    internal int Wrong { get; set; }

    /// <summary>The correctable tokens.</summary>
    internal int Correctable { get; set; }

    /// <summary>The correctable tokens corrected.</summary>
    internal int CorrectableCorrected { get; set; }

    /// <summary>The correctable tokens whose first letter is upper case.</summary>
    internal int CapitalisedCorrectable { get; set; }

    /// <summary>The capitalised correctable tokens corrected.</summary>
    internal int CapitalisedCorrected { get; set; }

    /// <summary>The correctable tokens whose word is in frequency class 0 (no count in the frequency list; ticket 045).</summary>
    internal int ClassZeroCorrectable { get; set; }

    /// <summary>The class-0 correctable tokens corrected.</summary>
    internal int ClassZeroCorrected { get; set; }

    /// <summary>The broken tokens only the length rule keeps from being correctable (ticket 023).</summary>
    internal int LengthRuleCost { get; set; }

    /// <summary>The short words changed, with their counts (ADR-0048).</summary>
    internal SortedDictionary<ShortWordChange, int> ShortWordChanges { get; } = new(ShortWordChangeOrder.Instance);

    /// <summary>
    /// The broken tokens whose own text is a short word the target pack lists for the source language (ADR-0049): what the
    /// listed short words can win back.
    /// </summary>
    internal int ListedShortWords { get; set; }

    /// <summary>The listed short words turned back into their own text.</summary>
    internal int ListedShortWordsCorrected { get; set; }

    /// <summary>The broken tokens that are not correctable, by the first rule that rules them out.</summary>
    internal SortedDictionary<Correctability, int> NotCorrectable { get; } = [];

    /// <summary>The engine's diagnostics.</summary>
    internal Counters Counters { get; } = new();
}

/// <summary>The measured side of a run, which differs between runs: how long it took and how long each decision took.</summary>
internal sealed class EvalTiming
{
    /// <summary>The tokens typed and the time taken, by the language of the text, in every mode.</summary>
    internal SortedDictionary<string, (long Words, TimeSpan Elapsed)> ByLanguage { get; } = new(StringComparer.Ordinal);

    /// <summary>The engine's decision latencies (<c>EngineMetric.Decision</c>), on the system's clock.</summary>
    internal List<TimeSpan> Decisions { get; } = [];
}

/// <summary>What a corpus run measured.</summary>
/// <param name="Clean">The clean text of each language, in ordinal order.</param>
/// <param name="Broken">Each direction, by target language (ordinal), then the installed order of the layout typed in.</param>
/// <param name="Timing">The measured side.</param>
/// <param name="Typo">Typo mode, per language (ordinal); empty where no document had a typo (ticket 080).</param>
/// <param name="Combined">Combined mode, per direction in the order of <paramref name="Broken"/> (ticket 080).</param>
/// <remarks><see cref="RealTypo"/>: the real-typo mode per language (ordinal), where a real-typo corpus was given (ticket 088).</remarks>
internal sealed record CorpusResult(
    IReadOnlyList<CleanMetrics> Clean, IReadOnlyList<BrokenMetrics> Broken, EvalTiming Timing, IReadOnlyList<TypoMetrics> Typo, IReadOnlyList<TypoMetrics> Combined)
{
    /// <summary>The real-typo mode, per language (ordinal); empty where no real-typo corpus was given (ticket 088).</summary>
    internal IReadOnlyList<TypoMetrics> RealTypo { get; init; } = [];

    /// <summary>The chat phrases, by language and layout typed in; empty where none were given (ticket 114).</summary>
    internal IReadOnlyList<PhraseMetrics> Phrases { get; init; } = [];

    /// <summary>The documents typed as messages of one field; empty where not asked for (ADR-0062).</summary>
    internal IReadOnlyList<MessageMetrics> Messages { get; init; } = [];

    /// <summary>The phrases with one typo, by direction; empty where not asked for (ADR-0072).</summary>
    internal IReadOnlyList<TypoPhraseMetrics> TypoPhrases { get; init; } = [];

    /// <summary>The extra neighbouring letters typed with key times, by direction; empty where not asked for (ADR-0075).</summary>
    internal IReadOnlyList<KeyTimeMetrics> KeyTimes { get; init; } = [];

    /// <summary>The Spaces typed one key early or late, by direction; empty where not asked for (ADR-0076).</summary>
    internal IReadOnlyList<SpaceSlipMetrics> SpaceSlips { get; init; } = [];

    /// <summary>The documents typed on the other layouts of their script, by direction; empty where not asked for (ADR-0079).</summary>
    internal IReadOnlyList<SameScriptMetrics> SameScript { get; init; } = [];
}

/// <summary>Short word changes in ordinal order of their text, then of what they became: a deterministic report.</summary>
internal sealed class ShortWordChangeOrder : IComparer<ShortWordChange>
{
    internal static ShortWordChangeOrder Instance { get; } = new();

    public int Compare(ShortWordChange x, ShortWordChange y)
    {
        int text = string.CompareOrdinal(x.Text, y.Text);
        return text != 0 ? text : string.CompareOrdinal(x.Became, y.Became);
    }
}
