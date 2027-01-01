using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;
using Microsoft.Extensions.Time.Testing;

namespace EvalHarness;

/// <summary>
/// What a corpus run decides with: the installed layouts (one of each language, all enabled), the packs, the thresholds and
/// the threshold set measured.
/// </summary>
/// <param name="Installed">The installed layouts; each language of the corpus has one.</param>
/// <param name="Lexicons">The packs of the layouts' languages.</param>
/// <param name="Thresholds">The weights and threshold sets.</param>
/// <param name="Set">The threshold set measured (ticket 052): the focus and profile the documents are typed in.</param>
internal sealed record EvalSetup(IReadOnlyList<LayoutInfo> Installed, ILexiconProvider Lexicons, Thresholds Thresholds, EvalSet Set = EvalSet.NormalVerified)
{
    /// <summary>The corpus typo list (ADR-0041, ticket 084); none by default, so that every change of clean text is a false positive.</summary>
    internal CorpusTypoList CorpusTypos { get; init; } = CorpusTypoList.Empty;
}

/// <summary>What a decision of a played token did (ticket 084): nothing, a layout conversion, a typo or combined correction, or a hint.</summary>
internal enum TokenChange
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>A layout conversion.</summary>
    Layout,

    /// <summary>A typo correction of the current language (the typo sets).</summary>
    Typo,

    /// <summary>A combined correction (the combined sets).</summary>
    Combined,

    /// <summary>A typo hint.</summary>
    Hint,

    /// <summary>A listed short word converted on its own (ADR-0049: <c>short.verified</c>).</summary>
    ShortWord,

    /// <summary>A Space moved between the token and the one before it (ADR-0076: <c>space.auto</c>).</summary>
    Space,
}

/// <summary>What the engine decided of a played token (ticket 084): the change, a hint's suggestion, and why nothing converted.</summary>
/// <param name="Change">The change.</param>
/// <param name="Suggestion">A hint's suggestion; none otherwise.</param>
/// <param name="Reason">The policy's reason where it converted nothing (ticket 114); none for a conversion.</param>
internal readonly record struct TokenDecision(TokenChange Change, string? Suggestion = null, NoActionReason? Reason = null);

/// <summary>
/// The threshold set a run measures (ticket 052), by the field the documents are typed in: one whose text can be read
/// (the verified sets) or not (the unverified ones), of an application with the normal or the strict profile. An as-typed
/// core in ALL CAPS takes the profile's unverified set wherever it is typed (ARCHITECTURE §5.4 step 10). The retroactive
/// pair correction (§5.4 step 9) is on, as by default, but in <c>normal.verified</c>; <c>pair</c> is <c>normal.verified</c> with it on (ADR-0061).
/// </summary>
internal enum EvalSet
{
    /// <summary><c>normal.verified</c> with the retroactive pair correction off: gated (ADR-0023).</summary>
    NormalVerified,

    /// <summary><c>normal.unverified</c>.</summary>
    NormalUnverified,

    /// <summary><c>strict.verified</c>.</summary>
    StrictVerified,

    /// <summary><c>strict.unverified</c>.</summary>
    StrictUnverified,

    /// <summary><c>normal.verified</c> with the retroactive pair correction on, which decides with <c>pair</c>: what users get by default, gated (ADR-0061).</summary>
    Pair,
}

/// <summary>What the engine did with a typo token (ticket 080).</summary>
public enum TypoOutcome
{
    /// <summary>Left as typed.</summary>
    Unchanged,

    /// <summary>Turned into its original.</summary>
    Corrected,

    /// <summary>Turned into another text: a wrong fix.</summary>
    WrongFix,
}

/// <summary>A token as the harness types it: its text, the printable key-downs that type it, and the layout they type it in.</summary>
/// <param name="Text">The token.</param>
/// <param name="Keys">Its keys.</param>
/// <param name="Layout">The layout whose keys they are.</param>
internal sealed record TypedToken(string Text, Keystroke[] Keys, LayoutInfo Layout)
{
    /// <summary>
    /// The first of two keys that go down together, every other key of the token <see cref="KeyTimesMode.ApartMs"/> from the next (ADR-0075); none by default:
    /// every key goes down at one moment.
    /// </summary>
    internal int? Together { get; init; }
}

/// <summary>
/// Replays a corpus through the real engine on the fake platform (ARCHITECTURE §11.1, ticket 050). Each document is typed
/// into a field of its own from session start, a classified text field that is no password field and whose text can be
/// read (the <c>normal.verified</c> set, the gated one), once in each mode: clean, in its language's layout, and broken,
/// with that layout's keys in each other installed layout. The platform refuses the engine's switches, so every token is
/// typed in the mode's layout while the context history builds as in use; only in clean mode, a token its language's
/// layout cannot type is typed in another installed layout that types it, after the user's own switch (ticket 051:
/// mixed-language text), and left out of the broken modes.
/// One thread, fake time: the results are deterministic; only the timing differs between runs.
/// </summary>
internal static class Evaluation
{
    /// <summary>Runs the documents, the documents of a real-typo corpus in real-typo mode (ticket 088), and the chat phrases (ticket 114).</summary>
    /// <param name="documents">The documents.</param>
    /// <param name="setup">The layouts, packs and thresholds.</param>
    /// <param name="realTypos">The real-typo documents; none by default.</param>
    /// <param name="phrases">The chat phrases; none by default.</param>
    /// <param name="messages">Whether the documents are typed as messages too (ADR-0062, <see cref="MessageMode"/>).</param>
    /// <param name="typoPhrases">Whether runs of their words are typed with one typo too (ADR-0072, <see cref="TypoPhraseMode"/>).</param>
    /// <param name="keyTimes">Whether the extra neighbouring letters are typed with key times too (ADR-0075, <see cref="KeyTimesMode"/>).</param>
    /// <param name="spaceSlips">Whether Spaces are typed one key early or late too (ADR-0076, <see cref="SpaceSlipMode"/>).</param>
    /// <param name="sameScript">Whether the documents are typed on the other layouts of their script with the switches honoured too (ADR-0079, <see cref="SameScriptMode"/>).</param>
    /// <returns>The metrics and the timing.</returns>
    /// <exception cref="InvalidOperationException">
    /// A document's language has no installed layout, or a real-typo document's texts are no real typos of each other.
    /// </exception>
    internal static CorpusResult Run(IReadOnlyList<CorpusDocument> documents, EvalSetup setup, IReadOnlyList<RealTypoDocument>? realTypos = null, IReadOnlyList<CorpusDocument>? phrases = null, bool messages = false, bool typoPhrases = false, bool keyTimes = false, bool spaceSlips = false, bool sameScript = false)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(setup);

        var clean = new SortedDictionary<string, CleanMetrics>(StringComparer.Ordinal);
        var broken = new Dictionary<(string From, string To), BrokenMetrics>();
        var typo = new SortedDictionary<string, TypoMetrics>(StringComparer.Ordinal);
        var combined = new Dictionary<(string From, string To), TypoMetrics>();
        var generators = setup.Installed.ToDictionary(layout => layout, layout => new TypoGenerator(layout, setup.Installed, setup.Lexicons));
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
            List<TypedToken> cleanTokens = [];
            foreach (string token in Corpus.Tokens(document.Text))
            {
                if (TypedIn(token, own, setup.Installed) is { } typedToken)
                {
                    cleanTokens.Add(typedToken);
                    cleanMetrics.Switched += typedToken.Layout == own ? 0 : 1;
                }
                else
                {
                    cleanMetrics.Skipped++;
                }
            }

            List<TypedToken> tokens = [.. cleanTokens.Where(token => token.Layout == own)];
            if (cleanTokens.Count == 0)
            {
                continue;
            }

            long start = Stopwatch.GetTimestamp();
            int typed = 0;
            foreach (LayoutInfo current in setup.Installed)
            {
                if (current == own)
                {
                    (string[] surface, Counters counters, TokenDecision[] decided) = Play(cleanTokens, own, clean: true, setup, timing, typoMode: TypoMode.Auto);
                    typed += cleanTokens.Count;
                    Score(cleanMetrics, cleanTokens, surface, decided, setup.CorpusTypos);
                    cleanMetrics.Counters.Add(counters);
                }
                else if (tokens.Count > 0)
                {
                    (string[] surface, Counters counters, _) = Play(tokens, current, clean: false, setup, timing, typoMode: TypoMode.Hint);
                    typed += tokens.Count;
                    if (!broken.TryGetValue((current.Language, own.Language), out BrokenMetrics? brokenMetrics))
                    {
                        broken[(current.Language, own.Language)] = brokenMetrics = new BrokenMetrics(current.Language, own.Language);
                    }

                    Score(brokenMetrics, tokens, surface, current, own, setup);
                    brokenMetrics.Counters.Add(counters);
                }
            }

            IReadOnlyList<TypoToken> typos = generators[own].Generate(document.Text, [.. cleanTokens.Select(token => token.Text)]);
            if (typos.Count > 0)
            {
                typed += PlayTypos(document.Language, cleanTokens, typos, own, setup, timing, typo, combined);
            }

            (long words, TimeSpan elapsed) = timing.ByLanguage.GetValueOrDefault(document.Language);
            timing.ByLanguage[document.Language] = (words + typed, elapsed + Stopwatch.GetElapsedTime(start));
        }

        List<BrokenMetrics> directions = [];
        List<TypoMetrics> combinedDirections = [];
        foreach (string language in clean.Keys)
        {
            directions.AddRange(setup.Installed
                .Where(layout => broken.ContainsKey((layout.Language, language)))
                .Select(layout => broken[(layout.Language, language)]));
            combinedDirections.AddRange(setup.Installed
                .Where(layout => combined.ContainsKey((layout.Language, language)))
                .Select(layout => combined[(layout.Language, language)]));
        }

        var realTypo = new SortedDictionary<string, TypoMetrics>(StringComparer.Ordinal);
        foreach (RealTypoDocument document in realTypos ?? [])
        {
            long start = Stopwatch.GetTimestamp();
            int typed = PlayRealTypos(document, setup, timing, realTypo);
            (long words, TimeSpan elapsed) = timing.ByLanguage.GetValueOrDefault(document.Language);
            timing.ByLanguage[document.Language] = (words + typed, elapsed + Stopwatch.GetElapsedTime(start));
        }

        return new CorpusResult([.. clean.Values], directions, timing, [.. typo.Values], combinedDirections) { RealTypo = [.. realTypo.Values], Phrases = PhraseMode.Run(phrases ?? [], setup), Messages = messages ? MessageMode.Run(documents, setup) : [], TypoPhrases = typoPhrases ? TypoPhraseMode.Run(documents, setup) : [], KeyTimes = keyTimes ? KeyTimesMode.Run(documents, setup) : [], SpaceSlips = spaceSlips ? SpaceSlipMode.Run(documents, setup) : [], SameScript = sameScript ? SameScriptMode.Run(documents, setup) : [] };
    }

    /// <summary>
    /// Types a real-typo document (ticket 088) in its own layout with its real typos, as typo mode types a document with
    /// synthetic ones: its tokens of other layouts after the user's own switch, a token no installed layout types left out.
    /// A real typo whose original or typo its own layout cannot type is skipped and counted; a document without a typo left
    /// is not typed.
    /// </summary>
    /// <returns>The tokens typed.</returns>
    private static int PlayRealTypos(RealTypoDocument document, EvalSetup setup, EvalTiming timing, SortedDictionary<string, TypoMetrics> realTypo)
    {
        LayoutInfo own = setup.Installed.FirstOrDefault(layout => layout.Language == document.Language)
            ?? throw new InvalidOperationException($"No installed layout is of the real-typo corpus language {document.Language}.");
        if (!realTypo.TryGetValue(document.Language, out TypoMetrics? metrics))
        {
            realTypo[document.Language] = metrics = new TypoMetrics(document.Language, document.Language);
        }

        IReadOnlyList<string> text = Corpus.Tokens(document.Text);
        IReadOnlyList<string> typedText = Corpus.Tokens(document.Typed);
        if (text.Count != typedText.Count)
        {
            throw new InvalidOperationException($"A real-typo document's texts have {typedText.Count} and {text.Count} tokens.");
        }

        List<TypedToken> cleanTokens = [];
        List<TypoToken> typos = [];
        for (int i = 0; i < text.Count; i++)
        {
            TypedToken? token = TypedIn(text[i], own, setup.Installed);
            if (typedText[i] != text[i])
            {
                TypoEdit edit = RealTypoPairs.EditOf(text[i], typedText[i])
                    ?? throw new InvalidOperationException($"A real-typo document's tokens {i + 1} are no real typo of each other.");
                if (token?.Layout == own && KeysOf(typedText[i], own) is not null)
                {
                    typos.Add(new TypoToken(cleanTokens.Count, text[i], edit));
                }
                else
                {
                    metrics.Skipped++;
                }
            }

            if (token is not null)
            {
                cleanTokens.Add(token);
            }
        }

        return typos.Count > 0 ? PlayTypos(document.Language, cleanTokens, typos, own, setup, timing, realTypo, combined: null) : 0;
    }

    /// <summary>
    /// Types a document with its synthetic typos (ticket 080): once in its own layout (typo mode), with its tokens of other
    /// layouts after the user's own switch as in clean mode, and once with its own layout's keys in each other installed
    /// layout (combined mode), its tokens of other layouts left out as in broken mode; scores the typo tokens. Without
    /// combined metrics (real-typo mode, ticket 088), only in its own layout, counting the edits made with a neighbouring key.
    /// </summary>
    /// <returns>The tokens typed.</returns>
    private static int PlayTypos(
        string language,
        List<TypedToken> cleanTokens,
        IReadOnlyList<TypoToken> typos,
        LayoutInfo own,
        EvalSetup setup,
        EvalTiming timing,
        SortedDictionary<string, TypoMetrics> typo,
        Dictionary<(string From, string To), TypoMetrics>? combined)
    {
        List<TypedToken> typoTokens = WithTypos(cleanTokens, typos, own);
        int typed = 0;
        foreach (LayoutInfo current in combined is null ? [own] : setup.Installed)
        {
            bool isOwn = current == own;
            int[] played = Played(typoTokens, current, own);
            (string[] surface, Counters counters, _) = Play([.. played.Select(i => typoTokens[i])], current, clean: isOwn, setup, timing, typoMode: TypoMode.Auto);
            typed += played.Length;
            (string From, string To) key = (current.Language, language);
            TypoMetrics metrics = isOwn
                ? typo.TryGetValue(language, out TypoMetrics? typoMetrics) ? typoMetrics : typo[language] = new TypoMetrics(language, language)
                : combined!.TryGetValue(key, out TypoMetrics? combinedMetrics) ? combinedMetrics : combined[key] = new TypoMetrics(current.Language, language);
            metrics.Documents++;
            metrics.Words += played.Length;
            metrics.Counters.Add(counters);
            foreach (TypoToken token in typos)
            {
                int at = Array.IndexOf(played, token.Index);
                // The token the engine saw before (ticket 083): in combined mode, tokens of other layouts are left out.
                string? previous = PreviousPlayed(typoTokens, played, token.Index);
                bool scored = Score(metrics, token, typoTokens[token.Index].Keys, surface[at], current, own, TypoClassifier.IsSentenceStart(previous), setup);
                metrics.NeighbourKeys += scored && combined is null && RealTypoPairs.ByNeighbourKey(token.Original, token.Edit, own) ? 1 : 0;
            }
        }

        return typed;
    }

    /// <summary>A document's tokens with its typo tokens typed in its own layout in place of their originals (ticket 080).</summary>
    internal static List<TypedToken> WithTypos(List<TypedToken> cleanTokens, IReadOnlyList<TypoToken> typos, LayoutInfo own)
    {
        List<TypedToken> typoTokens = [.. cleanTokens];
        foreach (TypoToken token in typos)
        {
            typoTokens[token.Index] = new TypedToken(
                token.Edit.Typo,
                KeysOf(token.Edit.Typo, own) ?? throw new InvalidOperationException("A typo its own layout cannot type."),
                own);
        }

        return typoTokens;
    }

    /// <summary>
    /// The indexes of the tokens played with a layout current (ticket 080): every token in its own layout (typo mode), its own
    /// layout's tokens alone in another (combined mode).
    /// </summary>
    internal static int[] Played(List<TypedToken> typoTokens, LayoutInfo current, LayoutInfo own) =>
        [.. Enumerable.Range(0, typoTokens.Count).Where(i => current == own || typoTokens[i].Layout == own)];

    /// <summary>
    /// The text of the token played before the one given, as its document has it; none for the first played. A combined
    /// candidate reads the sentence start on that token rendered in its own layout, its document's text (ticket 083).
    /// </summary>
    /// <param name="tokens">The document's tokens.</param>
    /// <param name="played">The indexes of the tokens played, in order.</param>
    /// <param name="index">The index of a token played.</param>
    internal static string? PreviousPlayed(IReadOnlyList<TypedToken> tokens, int[] played, int index) =>
        Array.IndexOf(played, index) is > 0 and int at ? tokens[played[at - 1]].Text : null;

    /// <summary>Scores one typo token of a typo or combined run; whether it was scored (in combined mode, it may not be broken).</summary>
    private static bool Score(
        TypoMetrics metrics, TypoToken token, Keystroke[] keys, string surface, LayoutInfo current, LayoutInfo own, bool sentenceStart, EvalSetup setup)
    {
        TypoCorrectability result = TypoClassifier.Classify(keys, current, own, token.Original, sentenceStart, setup.Installed, setup.Lexicons);
        if (result == TypoCorrectability.NotBroken)
        {
            return false;
        }

        TypoOutcome outcome = OutcomeOf(token.Original, AsTyped(keys, current.Map), surface);
        metrics.TypoTokens++;
        metrics.Kinds[token.Edit.Kind] = metrics.Kinds.GetValueOrDefault(token.Edit.Kind) + 1;
        metrics.Corrected += outcome == TypoOutcome.Corrected ? 1 : 0;
        metrics.WrongFixes += outcome == TypoOutcome.WrongFix ? 1 : 0;
        if (result == TypoCorrectability.Correctable)
        {
            metrics.Correctable++;
            metrics.CorrectableCorrected += outcome == TypoOutcome.Corrected ? 1 : 0;
        }
        else
        {
            metrics.NotCorrectable[result] = metrics.NotCorrectable.GetValueOrDefault(result) + 1;
        }

        return true;
    }

    /// <summary>What the engine did with a typo token: corrected it into its original, changed it into another text, or neither.</summary>
    /// <param name="original">The token without the typo.</param>
    /// <param name="asTyped">What its keys type in the layout typed in.</param>
    /// <param name="surface">What the surface shows afterwards.</param>
    internal static TypoOutcome OutcomeOf(string original, string asTyped, string surface) =>
        surface == original ? TypoOutcome.Corrected : surface == asTyped ? TypoOutcome.Unchanged : TypoOutcome.WrongFix;

    /// <summary>
    /// How a token is typed in clean text of a language: with its own layout's keys, or else (ticket 051: mixed-language
    /// text) with those of the first other installed layout that types it, after the user's own switch; none when no
    /// installed layout types it.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="own">The layout of the document's language.</param>
    /// <param name="installed">The installed layouts, in order.</param>
    internal static TypedToken? TypedIn(string token, LayoutInfo own, IReadOnlyList<LayoutInfo> installed)
    {
        if (KeysOf(token, own) is { } keys)
        {
            return new TypedToken(token, keys, own);
        }

        foreach (LayoutInfo layout in installed)
        {
            if (layout != own && KeysOf(token, layout) is { } other)
            {
                return new TypedToken(token, other, layout);
            }
        }

        return null;
    }

    /// <summary>The printable key-downs that type a token in a layout; none when a character of it cannot be typed there.</summary>
    internal static Keystroke[]? KeysOf(string token, LayoutInfo layout)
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
    /// Types a document's tokens, each followed by a Space, starting with <paramref name="current"/> current, and returns the
    /// tokens on the surface afterwards with the engine's diagnostics. Each token is typed with the keys of its layout;
    /// before a token of another layout than the current one, the user switches to it by themselves (clean mixed text). In
    /// broken mode every token is of the document's own layout and typed while another is current: no switch is scripted.
    /// The engine's typo mode is the one given (ticket 082): <c>Auto</c> in clean, typo and combined mode, so that typo
    /// corrections are measured, false positives included; <c>Hint</c> in broken mode, which leaves the layout metrics as
    /// they were and counts hints; <c>Hint</c>, the engine's default, for calibration's recording. It also returns what the
    /// engine decided of each token (ticket 084): a decision is made after each token of 3 printable keys or more; none
    /// for the others.
    /// </summary>
    internal static (string[] Surface, Counters Counters, TokenDecision[] Decisions) Play(
        List<TypedToken> tokens,
        LayoutInfo current,
        bool clean,
        EvalSetup setup,
        EvalTiming timing,
        IDecisionObserver? observer = null,
        TypoMode typoMode = TypoMode.Hint)
    {
        var script = new KeystrokeScript();
        LayoutInfo active = current;
        foreach (TypedToken token in tokens)
        {
            if (clean && token.Layout != active)
            {
                script.SwitchLayout(token.Layout.Id);
                active = token.Layout;
            }

            if (token.Together is { } together)
            {
                for (int i = 0; i < token.Text.Length; i++)
                {
                    script.Type(token.Text[i].ToString(), token.Layout);
                    if (i != together)
                    {
                        script.Wait(KeyTimesMode.ApartMs);
                    }
                }

                script.Type(" ", token.Layout);
                continue;
            }

            script.Type(token.Text + " ", token.Layout);
        }

        var sink = new EvalSink(timing.Decisions);
        var log = new DecisionLog(observer);
        string text = TypeInAField(script, current, setup, sink, log, typoMode);

        // The short words the retroactive pair converted are counted where no observer of the caller's sees the decisions (ticket 052).
        if (observer is null && log.PairWords > 0)
        {
            sink.Counters.Add("Pair.Converted", log.PairWords);
        }

        string[] surface = text.EndsWith(' ') ? text[..^1].Split(' ') : [];
        if (surface.Length != tokens.Count)
        {
            throw new InvalidOperationException($"The surface holds {surface.Length} tokens after {tokens.Count} were typed.");
        }

        int[] decided = Decided(tokens, current, clean, setup);
        if (decided.Length != log.Decisions.Count)
        {
            throw new InvalidOperationException($"The engine made {log.Decisions.Count} decisions on {decided.Length} tokens the gate holds.");
        }

        var decisions = new TokenDecision[tokens.Count];
        for (int i = 0; i < decided.Length; i++)
        {
            decisions[decided[i]] = log.Decisions[i];
        }

        return (surface, sink.Counters, decisions);
    }

    /// <summary>
    /// Types a script into a field of its own, from session start, of an application and a kind as the set measured asks, through
    /// a new engine that the platform refuses every layout switch, unless it <paramref name="honoursSwitches"/> as in use.
    /// </summary>
    /// <returns>The field's text afterwards.</returns>
    internal static string TypeInAField(KeystrokeScript script, LayoutInfo current, EvalSetup setup, IDiagnosticsSink sink, IDecisionObserver? observer, TypoMode typoMode, bool honoursSwitches = false)
    {
        var platform = new FakePlatform(setup.Installed, current.Id, script);
        platform.Layouts.RefusesSwitches = !honoursSwitches;
        platform.Focus.Publish(new FocusSnapshot(
            new FocusContextId("document"),
            Editor,
            PasswordStatus.NotPassword,
            IsElevated: false,
            CanReadText: setup.Set is EvalSet.NormalVerified or EvalSet.StrictVerified or EvalSet.Pair,
            CanReadSelection: true));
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
            new LatencyClock(platform.Time),
            SettingsFor(setup.Set, observer, typoMode));
        engine.Run();
        return platform.Surface.Text;
    }

    /// <summary>The process name of the application the documents are typed in.</summary>
    private const string Editor = "editor.exe";

    /// <summary>The strict profile for the editor, for the strict sets.</summary>
    private static readonly AppProfiles _strict = AppProfiles.Parse($$"""{ "format": 1, "profiles": [{ "processes": ["{{Editor}}"], "mode": "strict" }] }""");

    /// <summary>
    /// The engine settings of a set's run: the strict profile for the strict sets, the pair rule on for every set but
    /// <c>normal.verified</c> (ADR-0061), and the
    /// typo mode given (ticket 082).
    /// </summary>
    internal static EngineSettings SettingsFor(EvalSet set, IDecisionObserver? observer, TypoMode typoMode = TypoMode.Hint) => new()
    {
        Profiles = set is EvalSet.StrictVerified or EvalSet.StrictUnverified ? _strict : AppProfiles.BuiltIn,
        RetroactivePairCorrection = set != EvalSet.NormalVerified,
        TypoMode = typoMode,
        Observer = observer,
    };

    /// <summary>
    /// Keeps what the engine decided of each token, in order (ticket 084), and counts the short words the
    /// retroactive pair converted (tickets 052, 113: every one in clean text is a false positive); passes each decision on to the caller's observer.
    /// </summary>
    private sealed class DecisionLog(IDecisionObserver? inner) : IDecisionObserver
    {
        internal List<TokenDecision> Decisions { get; } = [];

        internal int PairWords { get; private set; }

        public void Decided(
            Decision decision, ScoredToken? scored, IReadOnlyList<ScoredPair> pairs, TypoStage? typo, IReadOnlyList<string> contextHistory, IReadOnlyDictionary<string, ManualLayout> lastManualLayouts)
        {
            PairWords += decision is Decision.Convert { Pair: { } pair } ? pair.Words : 0;
            Decisions.Add(decision switch
            {
                Decision.Convert { ThresholdSet: ThresholdSetId.CombinedAutoVerified or ThresholdSetId.CombinedAutoUnverified } => new TokenDecision(TokenChange.Combined),
                Decision.Convert { ThresholdSet: ThresholdSetId.TypoAutoVerified or ThresholdSetId.TypoAutoUnverified } => new TokenDecision(TokenChange.Typo),
                Decision.Convert { ThresholdSet: ThresholdSetId.ShortVerified or ThresholdSetId.ShortAtSentenceStart } => new TokenDecision(TokenChange.ShortWord),
                Decision.Convert { ThresholdSet: ThresholdSetId.SpaceAuto } => new TokenDecision(TokenChange.Space),
                Decision.Convert => new TokenDecision(TokenChange.Layout),
                Decision.Hint hint => new TokenDecision(TokenChange.Hint, hint.Suggestion, hint.Reason),
                Decision.NoAction noAction => new TokenDecision(TokenChange.None, Reason: noAction.Reason),
                _ => new TokenDecision(TokenChange.None),
            });
            inner?.Decided(decision, scored, pairs, typo, contextHistory, lastManualLayouts);
        }
    }

    /// <summary>
    /// Scores clean text: every change is a false positive (ticket 082) but a corpus typo fix (ADR-0041): a typo correction
    /// of a listed misspelling into its word. A change is a typo or combined correction by the sets that decided it, a hint
    /// of a listed misspelling's word a corpus typo hint.
    /// </summary>
    private static void Score(CleanMetrics metrics, List<TypedToken> tokens, string[] surface, TokenDecision[] decisions, CorpusTypoList corpusTypos)
    {
        for (int i = 0; i < tokens.Count; i++)
        {
            (string text, _, LayoutInfo layout) = tokens[i];
            bool capitalised = IsCapitalised(text);
            TokenDecision decision = decisions[i];
            bool changed = surface[i] != text;
            metrics.Words++;
            metrics.CapitalisedWords += capitalised ? 1 : 0;
            if (decision.Change == TokenChange.Hint)
            {
                bool listed = corpusTypos.IsFix(layout.Language, text, decision.Suggestion!);
                metrics.CorpusTypoHints += listed ? 1 : 0;
                metrics.TypoHints += listed ? 0 : 1;
            }

            if (!changed)
            {
                continue;
            }

            // A moved Space changes two tokens and is decided at the second (ADR-0076).
            int second = decision.Change == TokenChange.Space ? i : i + 1 < tokens.Count && decisions[i + 1].Change == TokenChange.Space && surface[i + 1] != tokens[i + 1].Text ? i + 1 : -1;
            if (second > 0)
            {
                bool listed = corpusTypos.IsFix(layout.Language, $"{tokens[second - 1].Text} {tokens[second].Text}", $"{surface[second - 1]} {surface[second]}");
                metrics.CorpusTypoFixes += listed && second == i ? 1 : 0;
                metrics.SpaceCorrections += !listed && second == i ? 1 : 0;
                metrics.FalsePositives += listed ? 0 : 1;
                metrics.CapitalisedFalsePositives += !listed && capitalised ? 1 : 0;
                continue;
            }

            if (tokens[i].Keys.Length < ShortKeys)
            {
                Count(metrics.ShortWordChanges, new ShortWordChange(text, surface[i]));
            }

            if (decision.Change == TokenChange.Typo && corpusTypos.IsFix(layout.Language, text, surface[i]))
            {
                metrics.CorpusTypoFixes++;
                continue;
            }

            metrics.FalsePositives++;
            metrics.ShortWordConversions += decision.Change == TokenChange.ShortWord ? 1 : 0;
            metrics.CapitalisedFalsePositives += capitalised ? 1 : 0;
            metrics.TypoCorrections += decision.Change == TokenChange.Typo ? 1 : 0;
            metrics.CombinedCorrections += decision.Change == TokenChange.Combined ? 1 : 0;
        }
    }

    private static void Score(BrokenMetrics metrics, List<TypedToken> tokens, string[] surface, LayoutInfo current, LayoutInfo own, EvalSetup setup)
    {
        for (int i = 0; i < tokens.Count; i++)
        {
            (string truth, Keystroke[] keys, _) = tokens[i];
            string asTyped = AsTyped(keys, current.Map);
            metrics.Words++;
            if (surface[i] != asTyped && surface[i] != truth)
            {
                metrics.Wrong++;
            }

            if (keys.Length < ShortKeys && surface[i] != asTyped)
            {
                Count(metrics.ShortWordChanges, new ShortWordChange(truth, surface[i]));
            }

            if (asTyped == truth)
            {
                continue;
            }

            bool corrected = surface[i] == truth;
            if (IsListedShortWord(truth, current, own, setup))
            {
                metrics.ListedShortWords++;
                metrics.ListedShortWordsCorrected += corrected ? 1 : 0;
            }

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

    /// <summary>Whether a token's own text is a short word its pack lists for the language of the layout typed in (ADR-0049).</summary>
    private static bool IsListedShortWord(string truth, LayoutInfo current, LayoutInfo own, EvalSetup setup) =>
        truth.Length is 1 or 2
        && setup.Lexicons.LanguageInfoFor(own.Language) is { } facts
        && facts.ShortWords.TryGetValue(truth.ToLowerInvariant(), out IReadOnlySet<string>? from)
        && from.Contains(current.Language);

    /// <summary>
    /// Tokens of fewer keys are short words: only the retroactive pair (ADR-0048) and the listed short words (ADR-0049)
    /// change them; the report lists each change.
    /// </summary>
    private const int ShortKeys = 3;

    /// <summary>
    /// The printable keys after which the gate holds a boundary (ADR-0021, amended by ADR-0049): the engine decides every
    /// token of this many keys or more, and of a shorter one only the one-key words of the layout (ADR-0081).
    /// </summary>
    private const int HeldKeys = 2;

    /// <summary>The tokens the engine decides, by their index: those whose boundary the gate holds.</summary>
    /// <param name="tokens">The tokens typed.</param>
    /// <param name="current">The layout they are typed in, unless <paramref name="clean"/>.</param>
    /// <param name="clean">Whether each is typed in its own layout.</param>
    /// <param name="setup">The layouts and packs.</param>
    internal static int[] Decided(IReadOnlyList<TypedToken> tokens, LayoutInfo current, bool clean, EvalSetup setup)
    {
        HashSet<string> enabled = new(setup.Installed.Select(layout => layout.Language), StringComparer.Ordinal);
        Dictionary<LayoutId, IReadOnlyList<ScanCode>> oneKeyWords = setup.Installed.ToDictionary(layout => layout.Id, layout => OneKeyWords.Of(setup.Lexicons, enabled, layout, setup.Installed) ?? []);
        return [.. Enumerable.Range(0, tokens.Count).Where(i =>
            tokens[i].Keys is var keys && (keys.Length >= HeldKeys || (keys is [var only] && oneKeyWords[(clean ? tokens[i].Layout : current).Id].Contains(only.Code))))];
    }

    private static void Count(SortedDictionary<ShortWordChange, int> changes, ShortWordChange change) =>
        changes[change] = changes.GetValueOrDefault(change) + 1;

    /// <summary>What the surface shows of keys left alone: each key's rendering in the current layout, nothing for a key it lacks.</summary>
    internal static string AsTyped(Keystroke[] keys, LayoutMap map) =>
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
                case TypoDiagnostic.Hint:
                    Counters.Add(Counters.TypoHint);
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

    /// <summary>No user data: no user lexicon, no exception, no typo exception; nothing an undo or learning could add is kept.</summary>
    internal sealed class NoUserData : IUserStore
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

        public bool HasTypoException(string language, ReadOnlySpan<char> word) => false;

        public void AddTypoException(string language, string word, TypoExceptionSource source)
        {
        }
    }
}
