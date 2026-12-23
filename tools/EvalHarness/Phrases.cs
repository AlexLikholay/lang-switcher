using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>What a run counts of the words of the chat phrases at one place, the first of a phrase or a later one (ticket 114).</summary>
internal sealed class PhraseWords
{
    /// <summary>The words whose keys type other text in the layout typed in than in their own.</summary>
    internal int Broken { get; set; }

    /// <summary>The broken words turned back into their own text.</summary>
    internal int Corrected { get; set; }

    /// <summary>The broken words that are correctable tokens (ADR-0023).</summary>
    internal int Correctable { get; set; }

    /// <summary>The correctable words corrected.</summary>
    internal int CorrectableCorrected { get; set; }
}

/// <summary>A word of a chat phrase that did not end as its own text (ticket 114).</summary>
/// <param name="Text">Its own text.</param>
/// <param name="IsFirst">Whether it is the first word of its phrase.</param>
/// <param name="Became">What the surface shows of it.</param>
/// <param name="Cause">
/// Why: <c>Converted</c> where the engine made it another text; else the first hard rule that keeps it from being correctable
/// (<see cref="Correctability"/>), or, of a correctable word, the engine's own reason (<see cref="NoActionReason"/>).
/// </param>
internal readonly record struct PhraseMiss(string Text, bool IsFirst, string Became, string Cause);

/// <summary>
/// The metrics of the chat phrases of one language typed in one layout (ticket 114): with its layout's keys while another is
/// current, or in its own layout, where <see cref="From"/> is <see cref="To"/> and every change is a false positive.
/// </summary>
/// <param name="from">The language of the layout typed in.</param>
/// <param name="to">The phrases' language.</param>
internal sealed class PhraseMetrics(string from, string to)
{
    /// <summary>The language of the layout typed in.</summary>
    internal string From { get; } = from;

    /// <summary>The phrases' language.</summary>
    internal string To { get; } = to;

    /// <summary>The phrases typed.</summary>
    internal int Phrases { get; set; }

    /// <summary>The phrases with a broken word.</summary>
    internal int PhrasesBroken { get; set; }

    /// <summary>The phrases with a broken word that ended as their own text, every word of them.</summary>
    internal int PhrasesCorrected { get; set; }

    /// <summary>The words typed.</summary>
    internal int Words { get; set; }

    /// <summary>The words changed into a text that is not their own.</summary>
    internal int Wrong { get; set; }

    /// <summary>The first word of each phrase.</summary>
    internal PhraseWords First { get; } = new();

    /// <summary>The words after the first.</summary>
    internal PhraseWords Later { get; } = new();

    /// <summary>The words that did not end as their own text, with their counts, in ordinal order.</summary>
    internal SortedDictionary<PhraseMiss, int> Misses { get; } = new(PhraseMissOrder.Instance);
}

/// <summary>Misses in ordinal order of their text, the first words of phrases first: a deterministic report.</summary>
internal sealed class PhraseMissOrder : IComparer<PhraseMiss>
{
    internal static PhraseMissOrder Instance { get; } = new();

    public int Compare(PhraseMiss x, PhraseMiss y)
    {
        int order = string.CompareOrdinal(x.Text, y.Text);
        order = order != 0 ? order : y.IsFirst.CompareTo(x.IsFirst);
        order = order != 0 ? order : string.CompareOrdinal(x.Became, y.Became);
        return order != 0 ? order : string.CompareOrdinal(x.Cause, y.Cause);
    }
}

/// <summary>
/// The chat phrases (CONTEXT, ticket 114; <c>data/eval/phrases</c>): each phrase is typed as a document of its own from session
/// start, in its own layout and with its layout's keys in each other installed one, as clean and broken text are
/// (<see cref="Evaluation"/>). A phrase begins a message, so its first word, which no context helps, is counted apart; and
/// each word that does not end as its own text is listed, as the set is small and authored.
/// </summary>
internal static class PhraseMode
{
    /// <summary>Types the phrases.</summary>
    /// <param name="phrases">The phrases, each of a language with an installed layout that types it.</param>
    /// <param name="setup">The layouts, packs, thresholds and threshold set.</param>
    /// <returns>The metrics, by the phrases' language (ordinal), then the installed order of the layout typed in.</returns>
    /// <exception cref="InvalidOperationException">No installed layout is of a phrase's language, or it cannot type the phrase.</exception>
    internal static IReadOnlyList<PhraseMetrics> Run(IReadOnlyList<CorpusDocument> phrases, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(phrases);
        ArgumentNullException.ThrowIfNull(setup);

        List<PhraseMetrics> runs = [];
        foreach (IGrouping<string, CorpusDocument> language in phrases.GroupBy(phrase => phrase.Language).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            LayoutInfo own = setup.Installed.FirstOrDefault(layout => layout.Language == language.Key)
                ?? throw new InvalidOperationException($"No installed layout is of the phrases' language {language.Key}.");
            foreach (LayoutInfo current in setup.Installed)
            {
                var metrics = new PhraseMetrics(current.Language, own.Language);
                foreach (CorpusDocument phrase in language)
                {
                    Play(metrics, phrase, current, own, setup);
                }

                runs.Add(metrics);
            }
        }

        return runs;
    }

    private static void Play(PhraseMetrics metrics, CorpusDocument phrase, LayoutInfo current, LayoutInfo own, EvalSetup setup)
    {
        List<TypedToken> tokens = [.. Corpus.Tokens(phrase.Text).Select(token => new TypedToken(
            token,
            Evaluation.KeysOf(token, own) ?? throw new InvalidOperationException($"The {own.Language} layout cannot type the phrase \"{phrase.Text}\"."),
            own))];
        bool clean = current == own;

        // The typo modes of clean and broken text; the timing of the phrases is not the run's.
        (string[] surface, _, TokenDecision[] decisions) = Evaluation.Play(tokens, current, clean, setup, new EvalTiming(), typoMode: clean ? TypoMode.Auto : TypoMode.Hint);
        bool broken = false;
        bool corrected = true;
        for (int i = 0; i < tokens.Count; i++)
        {
            (string text, Keystroke[] keys, _) = tokens[i];
            string asTyped = Evaluation.AsTyped(keys, current.Map);
            bool isOwn = surface[i] == text;
            bool wrong = !isOwn && surface[i] != asTyped;
            Correctability result = CorrectableClassifier.Classify(keys, current, own, setup.Installed, setup.Lexicons).Result;
            metrics.Words++;
            metrics.Wrong += wrong ? 1 : 0;
            corrected &= isOwn;
            if (!isOwn)
            {
                var miss = new PhraseMiss(text, i == 0, surface[i], CauseOf(wrong, result, decisions[i]));
                metrics.Misses[miss] = metrics.Misses.GetValueOrDefault(miss) + 1;
            }

            if (asTyped == text)
            {
                continue;
            }

            broken = true;
            PhraseWords words = i == 0 ? metrics.First : metrics.Later;
            words.Broken++;
            words.Corrected += isOwn ? 1 : 0;
            if (result == Correctability.Correctable)
            {
                words.Correctable++;
                words.CorrectableCorrected += isOwn ? 1 : 0;
            }
        }

        metrics.Phrases++;
        metrics.PhrasesBroken += broken ? 1 : 0;
        metrics.PhrasesCorrected += broken && corrected ? 1 : 0;
    }

    private static string CauseOf(bool wrong, Correctability result, TokenDecision decision) =>
        wrong ? "Converted" : result == Correctability.Correctable ? $"{decision.Reason}" : $"{result}";
}
