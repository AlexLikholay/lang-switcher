using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;
using Microsoft.Extensions.Time.Testing;

namespace EvalHarness;

/// <summary>
/// What a corpus run decides with: the installed layouts (one of each language, all enabled), the packs and the thresholds.
/// </summary>
/// <param name="Installed">The installed layouts; each language of the corpus has one.</param>
/// <param name="Lexicons">The packs of the layouts' languages.</param>
/// <param name="Thresholds">The weights and threshold sets.</param>
internal sealed record EvalSetup(IReadOnlyList<LayoutInfo> Installed, ILexiconProvider Lexicons, Thresholds Thresholds);

/// <summary>
/// Replays a corpus through the real engine on the fake platform (ARCHITECTURE §11.1, ticket 050). Each document is typed
/// into a field of its own from session start, a classified text field that is no password field and whose text can be
/// read (the <c>normal.verified</c> set, the gated one), once in each mode: clean, in its language's layout, and broken,
/// with that layout's keys in each other installed layout. The layout does not change during a document: the platform
/// refuses the engine's switches, so every token is typed in the mode's layout while the context history builds as in use.
/// One thread, fake time: the results are deterministic; only the timing differs between runs.
/// </summary>
internal static class Evaluation
{
    /// <summary>Runs the documents.</summary>
    /// <param name="documents">The documents.</param>
    /// <param name="setup">The layouts, packs and thresholds.</param>
    /// <returns>The metrics and the timing.</returns>
    /// <exception cref="InvalidOperationException">A document's language has no installed layout.</exception>
    internal static CorpusResult Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        var clean = new SortedDictionary<string, CleanMetrics>(StringComparer.Ordinal);
        var broken = new Dictionary<(string From, string To), BrokenMetrics>();
        var timing = new EvalTiming();
        foreach (CorpusDocument document in documents)
        {
            LayoutInfo own = setup.Installed.FirstOrDefault(layout => layout.Language == document.Language)
                ?? throw new InvalidOperationException($"No installed layout is of the corpus language {document.Language}.");
            if (!clean.TryGetValue(document.Language, out CleanMetrics? cleanMetrics))
            {
                clean[document.Language] = cleanMetrics = new CleanMetrics(document.Language);
            }

            cleanMetrics.Documents++;
            List<(string Text, Keystroke[] Keys)> tokens = [];
            foreach (string token in Corpus.Tokens(document.Text))
            {
                if (KeysOf(token, own) is { } keys)
                {
                    tokens.Add((token, keys));
                }
                else
                {
                    cleanMetrics.Skipped++;
                }
            }

            if (tokens.Count == 0)
            {
                continue;
            }

            long start = Stopwatch.GetTimestamp();
            int typed = 0;
            foreach (LayoutInfo current in setup.Installed)
            {
                (string[] surface, Counters counters) = Play(tokens, own, current, setup, timing);
                typed += tokens.Count;
                if (current == own)
                {
                    Score(cleanMetrics, tokens, surface);
                    cleanMetrics.Counters.Add(counters);
                }
                else
                {
                    if (!broken.TryGetValue((current.Language, own.Language), out BrokenMetrics? brokenMetrics))
                    {
                        broken[(current.Language, own.Language)] = brokenMetrics = new BrokenMetrics(current.Language, own.Language);
                    }

                    Score(brokenMetrics, tokens, surface, current, own, setup);
                    brokenMetrics.Counters.Add(counters);
                }
            }

            (long words, TimeSpan elapsed) = timing.ByLanguage.GetValueOrDefault(document.Language);
            timing.ByLanguage[document.Language] = (words + typed, elapsed + Stopwatch.GetElapsedTime(start));
        }

        List<BrokenMetrics> directions = [];
        foreach (string language in clean.Keys)
        {
            directions.AddRange(setup.Installed
                .Where(layout => broken.ContainsKey((layout.Language, language)))
                .Select(layout => broken[(layout.Language, language)]));
        }

        return new CorpusResult([.. clean.Values], directions, timing);
    }

    /// <summary>The printable key-downs that type a token in a layout; none when a character of it cannot be typed there.</summary>
    private static Keystroke[]? KeysOf(string token, LayoutInfo layout)
    {
        try
        {
            return [.. new KeystrokeScript().Type(token, layout).Keystrokes.Where(key => key.Direction == KeyDirection.Down && key.Kind == KeyKind.Printable)];
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Types a document's tokens with its own layout's keys, each followed by a Space, while another (or the same) layout is
    /// current, and returns the tokens on the surface afterwards with the engine's diagnostics.
    /// </summary>
    private static (string[] Surface, Counters Counters) Play(
        List<(string Text, Keystroke[] Keys)> tokens,
        LayoutInfo own,
        LayoutInfo current,
        EvalSetup setup,
        EvalTiming timing)
    {
        KeystrokeScript script = new KeystrokeScript().Type(string.Join(' ', tokens.Select(token => token.Text)) + " ", own);
        var platform = new FakePlatform(setup.Installed, current.Id, script);
        platform.Layouts.RefusesSwitches = true;
        platform.Focus.Publish(new FocusSnapshot(
            new FocusContextId("document"),
            "editor.exe",
            PasswordStatus.NotPassword,
            IsElevated: false,
            CanReadText: true,
            CanReadSelection: true));
        var sink = new EvalSink(timing.Decisions);
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            setup.Lexicons,
            NoUserData.Instance,
            new HashSet<string>(setup.Installed.Select(layout => layout.Language), StringComparer.Ordinal),
            setup.Thresholds,
            sink,
            new LatencyClock(platform.Time));
        engine.Run();

        string text = platform.Surface.Text;
        string[] surface = text.EndsWith(' ') ? text[..^1].Split(' ') : [];
        return surface.Length == tokens.Count
            ? (surface, sink.Counters)
            : throw new InvalidOperationException($"The surface holds {surface.Length} tokens after {tokens.Count} were typed.");
    }

    private static void Score(CleanMetrics metrics, List<(string Text, Keystroke[] Keys)> tokens, string[] surface)
    {
        for (int i = 0; i < tokens.Count; i++)
        {
            bool capitalised = IsCapitalised(tokens[i].Text);
            bool changed = surface[i] != tokens[i].Text;
            metrics.Words++;
            metrics.CapitalisedWords += capitalised ? 1 : 0;
            metrics.FalsePositives += changed ? 1 : 0;
            metrics.CapitalisedFalsePositives += capitalised && changed ? 1 : 0;
        }
    }

    private static void Score(BrokenMetrics metrics, List<(string Text, Keystroke[] Keys)> tokens, string[] surface, LayoutInfo current, LayoutInfo own, EvalSetup setup)
    {
        for (int i = 0; i < tokens.Count; i++)
        {
            (string truth, Keystroke[] keys) = tokens[i];
            string asTyped = AsTyped(keys, current.Map);
            metrics.Words++;
            if (surface[i] != asTyped && surface[i] != truth)
            {
                metrics.Wrong++;
            }

            if (asTyped == truth)
            {
                continue;
            }

            bool corrected = surface[i] == truth;
            metrics.Broken++;
            metrics.Corrected += corrected ? 1 : 0;
            TokenClass token = CorrectableClassifier.Classify(keys, current, own, setup.Installed, setup.Lexicons);
            metrics.LengthRuleCost += token.LengthRuleCost ? 1 : 0;
            if (token.Result != Correctability.Correctable)
            {
                metrics.NotCorrectable[token.Result] = metrics.NotCorrectable.GetValueOrDefault(token.Result) + 1;
                continue;
            }

            bool capitalised = IsCapitalised(truth);
            bool classZero = token.TargetClass == 0;
            metrics.Correctable++;
            metrics.CorrectableCorrected += corrected ? 1 : 0;
            metrics.CapitalisedCorrectable += capitalised ? 1 : 0;
            metrics.CapitalisedCorrected += capitalised && corrected ? 1 : 0;
            metrics.ClassZeroCorrectable += classZero ? 1 : 0;
            metrics.ClassZeroCorrected += classZero && corrected ? 1 : 0;
        }
    }

    /// <summary>What the surface shows of keys left alone: each key's rendering in the current layout, nothing for a key it lacks.</summary>
    private static string AsTyped(Keystroke[] keys, LayoutMap map) =>
        string.Concat(keys.Select(key => map.Lookup(key.Code, key.Modifiers) is { IsDeadKey: false } entry ? entry.Text : string.Empty));

    /// <summary>Whether a token's first letter is upper case.</summary>
    private static bool IsCapitalised(string token) => token.FirstOrDefault(char.IsLetter) is char letter && char.IsUpper(letter);

    /// <summary>
    /// The engine's clock in the harness: fake time for its timers and the time of day, so that a run is deterministic, and
    /// the system's timestamps, so that its durations (the decision latency) are real. Only the context history reads the
    /// timestamps besides: it expires after 10 minutes without a label, longer than any document takes.
    /// </summary>
    private sealed class LatencyClock(FakeTimeProvider fake) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => fake.LocalTimeZone;

        public override long TimestampFrequency => Stopwatch.Frequency;

        public override DateTimeOffset GetUtcNow() => fake.GetUtcNow();

        public override long GetTimestamp() => Stopwatch.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            fake.CreateTimer(callback, state, dueTime, period);
    }

    /// <summary>The engine's diagnostics of one run: the counters by name, and the decision latencies.</summary>
    private sealed class EvalSink(List<TimeSpan> decisions) : IDiagnosticsSink
    {
        internal Counters Counters { get; } = new();

        public void Count<TEvent>(TEvent diagnostic)
            where TEvent : struct, Enum
        {
            switch (diagnostic)
            {
                case NoActionReason reason:
                    Counters.Add($"NoAction.{reason}");
                    break;
                case TokenFilterReason reason:
                    Counters.Add($"Filter.{reason}");
                    break;
                case CorrectionOutcome.SwitchUnconfirmed:
                    break;
                case CorrectionOutcome outcome:
                    Counters.Add($"Outcome.{outcome}");
                    break;
                default:
                    Counters.Add($"{typeof(TEvent).Name}.{diagnostic}");
                    break;
            }
        }

        public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
            where TMetric : struct, Enum
        {
            if (metric is EngineMetric.Decision)
            {
                decisions.Add(duration);
            }
        }
    }

    /// <summary>No user data: no user lexicon, no exception; nothing an undo or learning could add is kept.</summary>
    private sealed class NoUserData : IUserStore
    {
        internal static NoUserData Instance { get; } = new();

        public bool ContainsWord(string language, ReadOnlySpan<char> word) => false;

        public bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage) => false;

        public void AddWord(string language, string word, UserLexiconSource source)
        {
        }

        public void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage, ExceptionSource source)
        {
        }
    }
}
