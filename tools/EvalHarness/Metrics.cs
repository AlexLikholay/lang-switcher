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

    /// <summary>The tokens whose first letter is upper case (ticket 041: looked up in their lower-cased form).</summary>
    internal int CapitalisedWords { get; set; }

    /// <summary>The capitalised tokens the engine changed.</summary>
    internal int CapitalisedFalsePositives { get; set; }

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
internal sealed record CorpusResult(IReadOnlyList<CleanMetrics> Clean, IReadOnlyList<BrokenMetrics> Broken, EvalTiming Timing);
