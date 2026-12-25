using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness;

/// <summary>What a run counts of the phrases with one typo of one language, typed with its layout's keys in another layout (ADR-0072).</summary>
/// <param name="from">The language of the layout typed in.</param>
/// <param name="to">The phrases' language.</param>
internal sealed class TypoPhraseMetrics(string from, string to)
{
    /// <summary>The language of the layout typed in.</summary>
    internal string From { get; } = from;

    /// <summary>The phrases' language.</summary>
    internal string To { get; } = to;

    /// <summary>The phrases typed, each with one typo.</summary>
    internal int Phrases { get; set; }

    /// <summary>The phrases that ended as their own text, the typo included.</summary>
    internal int PhrasesCorrected { get; set; }

    /// <summary>The typo words turned into their originals.</summary>
    internal int TypoCorrected { get; set; }

    /// <summary>The typo words turned into another text: wrong fixes.</summary>
    internal int WrongFixes { get; set; }

    /// <summary>The words of 1–2 characters before the typo word.</summary>
    internal int ShortBefore { get; set; }

    /// <summary>Those of <see cref="ShortBefore"/> that ended as their own text.</summary>
    internal int ShortBeforeCorrected { get; set; }

    /// <summary>The words without a typo.</summary>
    internal int OtherWords { get; set; }

    /// <summary>The words without a typo changed into a text that is not their own.</summary>
    internal int OtherWrong { get; set; }
}

/// <summary>
/// The typo-phrase mode (CONTEXT, ADR-0072, ticket 116): runs of <see cref="WordsPerPhrase"/> words of the documents, one word of each
/// with a synthetic typo (<see cref="TypoGenerator"/>), typed with their own layout's keys in each other installed layout, each in a field
/// of its own from session start, in the typo mode <c>auto</c>. Unlike combined mode, which scores the typo words of whole documents, it
/// shows what a typo does to the words around it before the context helps.
/// </summary>
internal static class TypoPhraseMode
{
    /// <summary>The words of a phrase.</summary>
    internal const int WordsPerPhrase = 4;

    /// <summary>The most phrases taken of a language, spread evenly over its documents: enough for the report, and a run stays short.</summary>
    private const int MostPerLanguage = 3_000;

    /// <summary>Types the phrases of the documents.</summary>
    /// <param name="documents">The documents, each of a language with an installed layout.</param>
    /// <param name="setup">The layouts, packs, thresholds and threshold set.</param>
    /// <returns>The metrics of each direction, by the phrases' layout, then the layout typed in, both in the installed order.</returns>
    internal static IReadOnlyList<TypoPhraseMetrics> Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        List<TypoPhraseMetrics> runs = [];
        foreach (LayoutInfo own in setup.Installed)
        {
            List<(List<TypedToken> Tokens, TypoToken Typo)> phrases = PhrasesOf(documents, own, setup);
            foreach (LayoutInfo current in phrases.Count == 0 ? [] : setup.Installed.Where(layout => layout != own))
            {
                var metrics = new TypoPhraseMetrics(current.Language, own.Language);
                foreach ((List<TypedToken> tokens, TypoToken typo) in phrases)
                {
                    Play(metrics, tokens, typo, current, setup);
                }

                runs.Add(metrics);
            }
        }

        return runs;
    }

    /// <summary>A language's phrases with their typos. Deterministic: the place and the kind of a typo come from the phrase's index.</summary>
    private static List<(List<TypedToken> Tokens, TypoToken Typo)> PhrasesOf(IReadOnlyList<CorpusDocument> documents, LayoutInfo own, EvalSetup setup)
    {
        List<List<TypedToken>> phrases = [];
        foreach (CorpusDocument document in documents.Where(document => document.Language == own.Language))
        {
            List<TypedToken> phrase = [];
            foreach (string token in Corpus.Tokens(document.Text))
            {
                if (Evaluation.KeysOf(token, own) is not { } keys)
                {
                    phrase = [];
                    continue;
                }

                phrase.Add(new TypedToken(token, keys, own));
                if (phrase.Count == WordsPerPhrase)
                {
                    phrases.Add(phrase);
                    phrase = [];
                }
            }
        }

        var generator = new TypoGenerator(own, setup.Installed, setup.Lexicons);
        List<(List<TypedToken> Tokens, TypoToken Typo)> withTypos = [];
        int taken = Math.Min(phrases.Count, MostPerLanguage);
        for (int i = 0; i < taken; i++)
        {
            int index = (int)((long)i * phrases.Count / taken);
            if (TypoOf(phrases[index], index, generator) is { } typo)
            {
                withTypos.Add((Evaluation.WithTypos(phrases[index], [typo], own), typo));
            }
        }

        return withTypos;
    }

    /// <summary>One typo of a phrase, in the first word that takes one from a place its index picks; none where no word does.</summary>
    private static TypoToken? TypoOf(List<TypedToken> phrase, int index, TypoGenerator generator)
    {
        // Knuth's multiplicative hash: neighbouring indexes start at different words.
        int start = (int)(((uint)index * 2_654_435_761u) >> 16) % phrase.Count;
        for (int i = 0; i < phrase.Count; i++)
        {
            int word = (start + i) % phrase.Count;
            if (generator.TypoFor(phrase[word].Text, (ulong)index) is { } edit)
            {
                return new TypoToken(word, phrase[word].Text, edit);
            }
        }

        return null;
    }

    private static void Play(TypoPhraseMetrics metrics, List<TypedToken> tokens, TypoToken typo, LayoutInfo current, EvalSetup setup)
    {
        // The timing of the phrases is not the run's.
        (string[] surface, _, _) = Evaluation.Play(tokens, current, clean: false, setup, new EvalTiming(), typoMode: TypoMode.Auto);
        bool whole = true;
        for (int i = 0; i < tokens.Count; i++)
        {
            string truth = i == typo.Index ? typo.Original : tokens[i].Text;
            TypoOutcome outcome = Evaluation.OutcomeOf(truth, Evaluation.AsTyped(tokens[i].Keys, current.Map), surface[i]);
            bool corrected = outcome == TypoOutcome.Corrected;
            bool wrong = outcome == TypoOutcome.WrongFix;
            whole &= corrected;
            if (i == typo.Index)
            {
                metrics.TypoCorrected += corrected ? 1 : 0;
                metrics.WrongFixes += wrong ? 1 : 0;
                continue;
            }

            metrics.OtherWords++;
            metrics.OtherWrong += wrong ? 1 : 0;
            if (i < typo.Index && truth.Length <= 2)
            {
                metrics.ShortBefore++;
                metrics.ShortBeforeCorrected += corrected ? 1 : 0;
            }
        }

        metrics.Phrases++;
        metrics.PhrasesCorrected += whole ? 1 : 0;
    }
}
