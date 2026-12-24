using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace EvalHarness;

/// <summary>What a run counts of the messages of one language, typed in one layout, beside messages of a language (ADR-0062).</summary>
/// <param name="from">The language of the layout typed in; the messages' own language for clean text, where every change is a false positive.</param>
/// <param name="to">The messages' language.</param>
/// <param name="beside">The language of the messages between them; their own where the field has one language.</param>
/// <param name="lastManual">The language of the Cyrillic layout the user switched to before the first message; none where they did not.</param>
internal sealed class MessageMetrics(string from, string to, string beside, string? lastManual)
{
    /// <summary>The language of the layout typed in.</summary>
    internal string From { get; } = from;

    /// <summary>The messages' language.</summary>
    internal string To { get; } = to;

    /// <summary>The language of the messages between them.</summary>
    internal string Beside { get; } = beside;

    /// <summary>The language of the last manual layout at the start; none without one.</summary>
    internal string? LastManual { get; } = lastManual;

    /// <summary>The messages typed.</summary>
    internal int Messages { get; set; }

    /// <summary>The words typed.</summary>
    internal int Words { get; set; }

    /// <summary>The words changed into a text that is not their own.</summary>
    internal int Wrong { get; set; }

    /// <summary>The words that are correctable tokens (ADR-0023).</summary>
    internal int Correctable { get; set; }

    /// <summary>The correctable words corrected.</summary>
    internal int CorrectableCorrected { get; set; }
}

/// <summary>
/// The message mode (CONTEXT, ADR-0062): short documents typed as messages into one field, each ended by Enter, as in a messenger with one input;
/// of one language, or of two in turn, so that what one message leaves behind for the next one shows. Every message of a field is typed in
/// one layout. On US it is typed again after the user switched to each Cyrillic layout and back, before the first message.
/// </summary>
internal static class MessageMode
{
    /// <summary>The fewest words of a message.</summary>
    internal const int MinWords = 2;

    /// <summary>The most words of a message.</summary>
    internal const int MaxWords = 30;

    /// <summary>The messages of a field.</summary>
    internal const int PerField = 10;

    /// <summary>The most messages taken of a language, spread evenly over its documents: enough for the report, and a run stays short.</summary>
    private const int MostPerLanguage = 3_000;

    /// <summary>Types the documents as messages.</summary>
    /// <param name="documents">The documents, each of a language with an installed layout.</param>
    /// <param name="setup">The layouts, packs, thresholds and threshold set.</param>
    /// <returns>The metrics: fields of one language, then of two, in the installed order.</returns>
    internal static IReadOnlyList<MessageMetrics> Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        Dictionary<LayoutInfo, List<List<TypedToken>>> messages = setup.Installed.ToDictionary(layout => layout, layout => MessagesOf(documents, layout));
        List<MessageMetrics> runs = [];
        for (int distance = 0; distance < setup.Installed.Count; distance++)
        {
            for (int i = 0; i + distance < setup.Installed.Count; i++)
            {
                (LayoutInfo one, LayoutInfo other) = (setup.Installed[i], setup.Installed[i + distance]);
                foreach (LayoutInfo current in setup.Installed)
                {
                    foreach (LayoutInfo? manual in ManualLayoutsFor(current, setup))
                    {
                        runs.AddRange(TypeFields(messages[one], messages[other], one, other, current, manual, setup));
                    }
                }
            }
        }

        return [.. runs.Where(run => run.Messages > 0)];
    }

    /// <summary>None, and, on a Latin layout, each installed layout of another script.</summary>
    private static IEnumerable<LayoutInfo?> ManualLayoutsFor(LayoutInfo current, EvalSetup setup) =>
        [null, .. ScriptOf(current, setup) == "Latin" ? setup.Installed.Where(layout => ScriptOf(layout, setup) != "Latin") : []];

    private static string? ScriptOf(LayoutInfo layout, EvalSetup setup) => setup.Lexicons.LanguageInfoFor(layout.Language)?.Script;

    /// <summary>A language's messages: its documents with <see cref="MinWords"/> to <see cref="MaxWords"/> tokens its own layout types, the others left out.</summary>
    private static List<List<TypedToken>> MessagesOf(IReadOnlyList<CorpusDocument> documents, LayoutInfo own)
    {
        List<List<TypedToken>> messages = [];
        foreach (CorpusDocument document in documents.Where(document => document.Language == own.Language))
        {
            List<TypedToken> tokens = [];
            foreach (string token in Corpus.Tokens(document.Text))
            {
                if (Evaluation.KeysOf(token, own) is { } keys)
                {
                    tokens.Add(new TypedToken(token, keys, own));
                }
            }

            if (tokens.Count is >= MinWords and <= MaxWords)
            {
                messages.Add(tokens);
            }
        }

        int taken = Math.Min(messages.Count, MostPerLanguage);
        return [.. Enumerable.Range(0, taken).Select(i => messages[(int)((long)i * messages.Count / taken)])];
    }

    private static IEnumerable<MessageMetrics> TypeFields(
        List<List<TypedToken>> ones, List<List<TypedToken>> others, LayoutInfo one, LayoutInfo other, LayoutInfo current, LayoutInfo? manual, EvalSetup setup)
    {
        var ofOne = new MessageMetrics(current.Language, one.Language, other.Language, manual?.Language);
        MessageMetrics ofOther = one == other ? ofOne : new MessageMetrics(current.Language, other.Language, one.Language, manual?.Language);
        int count = Math.Min(ones.Count, others.Count);
        for (int start = 0; start < count; start += PerField)
        {
            (List<TypedToken> Tokens, MessageMetrics Metrics)[] field =
                [.. Enumerable.Range(start, Math.Min(PerField, count - start)).Select(i => i % 2 == 0 ? (ones[i], ofOne) : (others[i], ofOther))];
            TypeField(field, current, manual, setup);
        }

        return one == other ? [ofOne] : [ofOne, ofOther];
    }

    private static void TypeField((List<TypedToken> Tokens, MessageMetrics Metrics)[] field, LayoutInfo current, LayoutInfo? manual, EvalSetup setup)
    {
        var script = new KeystrokeScript();
        if (manual is not null)
        {
            script.SwitchLayout(manual.Id).SwitchLayout(current.Id);
        }

        foreach ((List<TypedToken> tokens, _) in field)
        {
            script.Type(string.Join(' ', tokens.Select(token => token.Text)), tokens[0].Layout).Press(KeyKind.Enter);
        }

        string[] lines = Evaluation.TypeInAField(script, current, setup, new Cli.NoDiagnostics(), observer: null, TypoMode.Hint).Split('\n');
        if (lines.Length != field.Length + 1)
        {
            throw new InvalidOperationException($"The surface holds {lines.Length - 1} messages after {field.Length} were typed.");
        }

        for (int i = 0; i < field.Length; i++)
        {
            Score(field[i].Metrics, field[i].Tokens, lines[i].Split(' '), current, setup);
        }
    }

    private static void Score(MessageMetrics metrics, List<TypedToken> tokens, string[] surface, LayoutInfo current, EvalSetup setup)
    {
        if (surface.Length != tokens.Count)
        {
            throw new InvalidOperationException($"The surface holds {surface.Length} words of a message of {tokens.Count}.");
        }

        metrics.Messages++;
        metrics.Words += tokens.Count;
        for (int i = 0; i < tokens.Count; i++)
        {
            (string text, Keystroke[] keys, LayoutInfo own) = tokens[i];
            string asTyped = Evaluation.AsTyped(keys, current.Map);
            bool isOwn = surface[i] == text;
            metrics.Wrong += !isOwn && surface[i] != asTyped ? 1 : 0;
            if (current != own && asTyped != text && CorrectableClassifier.Classify(keys, current, own, setup.Installed, setup.Lexicons).Result == Correctability.Correctable)
            {
                metrics.Correctable++;
                metrics.CorrectableCorrected += isOwn ? 1 : 0;
            }
        }
    }
}
