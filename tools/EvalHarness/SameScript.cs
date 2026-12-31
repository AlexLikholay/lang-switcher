using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace EvalHarness;

/// <summary>What the documents of one language came to, typed on another layout of their script (ADR-0079).</summary>
/// <param name="from">The language of the layout typed on.</param>
/// <param name="to">The documents' language.</param>
internal sealed class SameScriptMetrics(string from, string to)
{
    /// <summary>The language of the layout typed on.</summary>
    internal string From { get; } = from;

    /// <summary>The documents' language.</summary>
    internal string To { get; } = to;

    /// <summary>The documents typed.</summary>
    internal int Documents { get; set; }

    /// <summary>The words typed.</summary>
    internal int Words { get; set; }

    /// <summary>The words the layout types otherwise than their own.</summary>
    internal int Different { get; set; }

    /// <summary>Those that ended as their own text: converted, or typed after a conversion had switched the layout.</summary>
    internal int Right { get; set; }

    /// <summary>Those that ended as the layout types them.</summary>
    internal int Left { get; set; }

    /// <summary>The words, typed alike or not, that ended as neither.</summary>
    internal int Wrong { get; set; }
}

/// <summary>
/// The same-script mode (CONTEXT, ADR-0079, ticket 138): each document typed whole, each in a field of its own, with its layout's keys in every other layout of its script: the user landed on
/// the wrong Cyrillic one. Unlike the broken mode the engine's switches are honoured, as in use, so that what stays on the screen is counted: a word is right where a conversion before it
/// switched the layout.
/// </summary>
internal static class SameScriptMode
{
    /// <summary>Types the documents.</summary>
    /// <param name="documents">The documents, each of a language with an installed layout.</param>
    /// <param name="setup">The layouts, packs, thresholds and threshold set.</param>
    /// <returns>The metrics by the documents' language, then the layout typed on, both in the installed order; only of directions with a word typed.</returns>
    internal static IReadOnlyList<SameScriptMetrics> Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        List<SameScriptMetrics> runs = [];
        foreach (LayoutInfo own in setup.Installed)
        {
            foreach (LayoutInfo current in setup.Installed.Where(layout => layout.Language != own.Language && ScriptOf(layout, setup) == ScriptOf(own, setup)))
            {
                var metrics = new SameScriptMetrics(current.Language, own.Language);
                foreach (CorpusDocument document in documents.Where(document => document.Language == own.Language))
                {
                    Type(metrics, document, own, current, setup);
                }

                if (metrics.Documents > 0)
                {
                    runs.Add(metrics);
                }
            }
        }

        return runs;
    }

    private static string? ScriptOf(LayoutInfo layout, EvalSetup setup) => setup.Lexicons.LanguageInfoFor(layout.Language)?.Script;

    private static void Type(SameScriptMetrics metrics, CorpusDocument document, LayoutInfo own, LayoutInfo current, EvalSetup setup)
    {
        var script = new KeystrokeScript();
        List<(string Text, Keystroke[] Keys)> words = [];
        foreach (string word in Corpus.Tokens(document.Text))
        {
            if (Evaluation.KeysOf(word, own) is { } keys)
            {
                words.Add((word, keys));
                script.Type(word + " ", own);
            }
        }

        if (words.Count == 0)
        {
            return;
        }

        string[] surface = Evaluation.TypeInAField(script, current, setup, new Cli.NoDiagnostics(), observer: null, TypoMode.Hint, honoursSwitches: true)[..^1].Split(' ');
        if (surface.Length != words.Count)
        {
            throw new InvalidOperationException($"The surface holds {surface.Length} words after {words.Count} were typed.");
        }

        metrics.Documents++;
        metrics.Words += words.Count;
        for (int i = 0; i < words.Count; i++)
        {
            string asTyped = Evaluation.AsTyped(words[i].Keys, current.Map);
            bool different = asTyped != words[i].Text;
            bool isOwn = surface[i] == words[i].Text;
            metrics.Different += different ? 1 : 0;
            metrics.Right += different && isOwn ? 1 : 0;
            metrics.Left += different && surface[i] == asTyped ? 1 : 0;
            metrics.Wrong += !isOwn && surface[i] != asTyped ? 1 : 0;
        }
    }
}
