using System.Runtime.CompilerServices;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <content>A Space typed one key early or late (ADR-0076, ticket 131; ARCHITECTURE §5.7 step 10).</content>
internal sealed partial class DecisionPolicy
{
    /// <summary>The frequency class of a word as frequent as all words together: a class less this is the word's log₂ probability (ticket 045: 1 + log₂ of the frequency × 2³⁰).</summary>
    private const double CertainClass = 31;

    /// <summary>What an unknown word costs besides its letters, in bits: about one word of a text in 64 is in no lexicon (ADR-0076).</summary>
    private const double UnknownWordPrice = 6;

    /// <summary>What a rival fix of a typo in one of the two costs besides its edit term, in bits (ADR-0076).</summary>
    private const double TypoPrice = 5;

    /// <summary>
    /// The keys of the token last decided and the layout, where it was a word: the next token is then not weighed against it when it is a word too, which is nearly always so, without looking either up again.
    /// Typed content: in memory only, as the token buffer's, and written over by the next token.
    /// </summary>
    private (Keystroke[] Keys, int Count, LayoutId Layout) _wordBefore = ([], 0, default);

    /// <summary>A text of the token and the one before it.</summary>
    /// <param name="Text">The text, edges kept.</param>
    /// <param name="Score">Its score, in bits.</param>
    /// <param name="Second">The second word, where the text moves the Space; <see langword="null"/> for a rival, which is never made.</param>
    /// <param name="Layout">The layout that types it.</param>
    private readonly record struct SpaceText(string Text, double Score, string? Second, LayoutInfo Layout);

    /// <summary>
    /// The token and the one before it, one Space apart, as two words with one letter moved across that Space (ADR-0076): `приве ткак` is `привет как`. Both must be words of one
    /// layout's language, in lower case but for a sentence start's capital, the longer of 5 letters or more; at least one of the two as typed is no word of an enabled language. Where the best such text meets
    /// <c>space.auto</c>, over the text as typed and over every rival, it is a correction in <see cref="TypoMode.Auto"/>, right only once the text was read, and a hint in <see cref="TypoMode.Hint"/>; else, and
    /// where the text read tells otherwise, what was decided of the token alone holds.
    /// </summary>
    private Decision DecideMovedSpace(
        Decision decided,
        Token token,
        string asTypedCore,
        bool word,
        Source source,
        IReadOnlyList<LayoutInfo> installed,
        FocusSnapshot focus,
        AppProfile profile,
        IReadOnlyList<string> contextHistory,
        IReadOnlyDictionary<string, ManualLayout> lastManualLayouts,
        Token previous,
        string? previousText)
    {
        TypoMode mode = profile.TypoModeFor(_typoMode);
        ReadOnlySpan<Keystroke> keys = token.Keys;
        ReadOnlySpan<Keystroke> before = previous.Keys;
        LayoutInfo current = source.Layout;
        if (mode is not (TypoMode.Hint or TypoMode.Auto)
            || focus.PasswordStatus != PasswordStatus.NotPassword
            || !focus.CanReadText)
        {
            return decided;
        }

        // The usual text ends here, on what is known already: a word beside a word, a number, a name.
        bool besideAWord = word && _wordBefore.Layout == current.Id && before.SequenceEqual(_wordBefore.Keys.AsSpan(0, _wordBefore.Count));
        if (word)
        {
            RememberWord(keys, current.Id);
        }

        if (besideAWord
            || previousText is null
            || previous.Boundary != BoundaryKind.Space
            || previous.IsManual
            || previous.IsUndone
            || before.IsEmpty
            || Math.Max(before.Length, keys.Length) < TypoMinLetters - 1 // No word of 5 letters with one more.
            || asTypedCore.Length == 0
            || char.IsUpper(asTypedCore[0])
            || HasDigit(asTypedCore)
            || (!previous.IsConverted && !MayBeSlipped(previousText, before, word, previous.SentenceStart != SentenceStart.No)))
        {
            return decided;
        }

        // Nearly every other token ends here, before anything is weighed.
        if (previous.IsIncomplete || !MayMoveSpace(keys, before, previous.SentenceStart != SentenceStart.No, word, source, installed))
        {
            return decided;
        }

        bool known = word || IsWordOfAnyEnabledLanguage(source, asTypedCore);
        if (!previous.IsAutoConvertibleIn(current.Map) || Segmentation.Interpret(before, current.Map) is not { } own)
        {
            return decided;
        }

        // Beside a word, one key is a word itself or a list's mark far more often than a slip; and a number, a name or a word that ends in punctuation is so in every layout of the script.
        string previousCore = Rendering.Render(before[own.Core], current.Map)!;
        if (previousCore.Length == 0
            || (known && (before.Length == 1 || own.Trailing > 0 || !previousCore.All(char.IsLetter) || !IsInCase(previousCore, previous.SentenceStart != SentenceStart.No))))
        {
            return decided;
        }

        bool previousKnown = IsWordOfAnyEnabledLanguage(source, previousCore);
        if (known && previousKnown)
        {
            return decided;
        }

        // A word right before the caret says that its layout, or one of the same script, is the one meant.
        IReadOnlyList<LayoutInfo> meant = !known ? installed
            : [.. installed.Where(layout => layout.Id == current.Id || PackOf(layout.Language)?.Facts.Script == source.Pack.Facts.Script)];
        List<SpaceText> texts = MovedSpacesOf(keys, before, previous, source, meant);
        if (texts.Count == 0
            || _userData.HasTypoException(current.Language, asTypedCore)
            || _userData.HasTypoException(current.Language, previousCore))
        {
            return decided;
        }

        // Each text is weighed whole, in bits: how likely its two words are, with its language's context prior.
        var context = new ScoreContext(_thresholds.Weights, contextHistory);
        double asTypedPrevious = BitsAsTyped(previousCore, current.Language, installed);
        double asTypedToken = BitsAsTyped(asTypedCore, current.Language, installed);
        double asTyped = asTypedPrevious + asTypedToken + PriorBits(current.Language);
        foreach (LayoutInfo layout in meant)
        {
            // Another layout's letters may read well enough with the Space where it is: `last sa` is no slip in English, though `дфые ыф` is no word either.
            if (layout.Id != current.Id && WordsIn(layout, keys, before, source) is { } words)
            {
                asTyped = Math.Max(asTyped, Bits(words.First.Core, layout.Language, words.Pack) + Bits(words.Second.Core, layout.Language, words.Pack) + PriorBits(layout.Language));
            }
        }

        AddRivalsTo(texts, keys, before, asTypedPrevious, asTypedToken, previousKnown, known, source, meant);
        SpaceText best = default;
        double bestScore = double.NegativeInfinity;
        foreach (SpaceText text in texts)
        {
            double score = text.Score + PriorBits(text.Layout.Language);
            if (score > bestScore || (score == bestScore && best.Second is null))
            {
                (best, bestScore) = (text, score);
            }
        }

        double margin = double.PositiveInfinity;
        foreach (SpaceText text in texts)
        {
            if (text.Text != best.Text)
            {
                margin = Math.Min(margin, bestScore - text.Score - PriorBits(text.Layout.Language));
            }
        }

        // A text of the current layout's own language, or of the layouts that type it, narrowed as a conversion's. NaN meets no threshold.
        SpaceText[] fixes = [.. texts.Where(text => text.Second is not null && text.Text == best.Text)];
        if (fixes.Length == 0 || !(bestScore - asTyped >= _thresholds.SpaceAuto.Act && margin >= _thresholds.SpaceAuto.Margin))
        {
            return decided;
        }

        // In a message strongly of another language of its script, which has no such fix, it is no guess (ADR-0038, ADR-0074).
        LayoutInfo[] layouts = [.. fixes.Select(text => text.Layout)];
        string script = PackOf(layouts[0].Language)!.Value.Facts.Script;
        if (installed.Any(layout => enabledLanguages.Contains(layout.Language)
            && !Array.Exists(layouts, fix => fix.Language == layout.Language)
            && PackOf(layout.Language) is { } pack
            && pack.Facts.Script == script
            && ScoredToken.IsStrong(layout.Language, context)))
        {
            return decided;
        }

        (ScoredLayout[] left, string? targetLanguage) = Array.Exists(layouts, layout => layout.Id == current.Id)
            ? ([], current.Language)
            : ScoredToken.Narrow([.. layouts.Select(layout => new ScoredLayout(layout.Id, layout.Language, PackOf(layout.Language)!.Value.Facts.Script, default))], context, lastManualLayouts);
        string typed = Rendering.Render(keys, current.Map)!;
        string expected = $"{previousText} {typed}";
        bool startsALine = char.IsUpper(best.Text.First(char.IsLetter)) && previous.SentenceStart == SentenceStart.WhereNothingIsBefore;
        if (expected == best.Text || (startsALine && mode == TypoMode.Hint))
        {
            return decided;
        }

        // The word a typo exception names is the one that is none, the first of the two.
        var correction = new Decision.Convert(
            targetLanguage,
            new ReplacementPlan(expected.Length, best.Text, token.Boundary, left is [var only] ? only.Layout : null, expected),
            ThresholdSetId.SpaceAuto,
            new RetroactivePair(fixes[0].Second!, ExceptionsOf(before), ShortWords: 0, previous.IsUnproved),
            CorrectionKind.Typo,
            left.Length > 0 ? ExceptionsOf(keys) : null,
            new TypoWord(current.Language, previousKnown ? asTypedCore : previousCore),
            Otherwise: decided,
            Place: startsALine ? RequiredPlace.StartsALine : RequiredPlace.StandsAlone);
        return mode == TypoMode.Auto
            ? correction
            : HintOf(ReasonOf(decided), correction, expected, correction.Plan.TargetLayout) with { MovesSpace = true };

        double PriorBits(string language) => _thresholds.Weights.ContextPrior * context.PriorOf(language);

        // What an undo forbids of a fix in another layout: these core keys from the current language to each of its languages.
        List<UndoException> ExceptionsOf(ReadOnlySpan<Keystroke> word)
        {
            List<UndoException> exceptions = [];
            foreach (LayoutInfo layout in layouts)
            {
                ReadOnlySpan<Keystroke> core = word[Segmentation.Interpret(word, layout.Map)!.Value.Core];
                if (left.Length > 0 && !Holds(exceptions, core, layout.Language))
                {
                    exceptions.Add(new UndoException(core.ToArray(), current.Language, layout.Language));
                }
            }

            return exceptions;
        }
    }

    /// <summary>
    /// Whether the text of the word before leaves room for a slip, before it is read in any layout: a digit is one in each of them; and beside a word, one key, an end in
    /// punctuation and a capital that starts no sentence rule it out too.
    /// </summary>
    private static bool MayBeSlipped(string text, ReadOnlySpan<Keystroke> keys, bool besideAWord, bool sentenceStart) =>
        !HasDigit(text) && (!besideAWord || (keys.Length > 1 && char.IsLetter(text[^1]) && (sentenceStart || !char.IsUpper(text[0]))));

    /// <summary>
    /// Whether some layout may read the two tokens as letters that are two of its words with one moved across the Space: beside a word, a layout of the current one's script. A quick
    /// look that <see cref="MovedSpacesOf"/> repeats in full: it ends at the first key that rules a layout out, passes over a layout that types what the current one does, whose fixes
    /// are rivals alone, and mostly looks one word up.
    /// </summary>
    private bool MayMoveSpace(ReadOnlySpan<Keystroke> keys, ReadOnlySpan<Keystroke> before, bool sentenceStart, bool besideAWord, Source source, IReadOnlyList<LayoutInfo> installed)
    {
        if (before.Length + keys.Length > QuickLookKeys)
        {
            return true;
        }

        Span<char> own = stackalloc char[QuickLookKeys];
        Span<char> letters = stackalloc char[QuickLookKeys];
        LayoutInfo current = source.Layout;
        (int ownFirst, int ownCount) = ReadLetters(own, keys, before, sentenceStart, current.Map);
        if (ownCount > 0 && AreWords(own[..ownCount], ownFirst, current.Language, source.Pack))
        {
            return true;
        }

        foreach (LayoutInfo layout in installed)
        {
            if (layout.Id == current.Id
                || ReadLetters(letters, keys, before, sentenceStart, layout.Map) is not (var first, > 0 and var count)
                || (first == ownFirst && letters[..count].SequenceEqual(own[..ownCount])))
            {
                continue;
            }

            if (PackOf(layout.Language) is { } pack
                && (!besideAWord || pack.Facts.Script == source.Pack.Facts.Script)
                && AreWords(letters[..count], first, layout.Language, pack))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The letters of the two tokens in a layout, one after the other, and how many are the first's; none where a key rules a slip out: punctuation anywhere but before the first word
    /// and after the second, or a capital that starts no sentence.
    /// </summary>
    private static (int First, int Count) ReadLetters(Span<char> letters, ReadOnlySpan<Keystroke> keys, ReadOnlySpan<Keystroke> before, bool sentenceStart, LayoutMap map)
    {
        LayoutLetters typed = _letters.GetValue(map, static read => new LayoutLetters(read));
        int count = 0;
        foreach (Keystroke key in before)
        {
            if (typed.Of(key) is { } letter && (!char.IsUpper(letter) || (count == 0 && sentenceStart)))
            {
                letters[count++] = letter;
            }
            else if (count > 0 || typed.Of(key) is not null)
            {
                return default;
            }
        }

        int first = count;
        foreach (Keystroke key in keys)
        {
            if (typed.Of(key) is not { } letter || char.IsUpper(letter))
            {
                break;
            }

            letters[count++] = letter;
        }

        return first > 0 && count > first ? (first, count) : default;
    }

    /// <summary>The most keys of the two tokens the quick look reads; more are left to the full one.</summary>
    private const int QuickLookKeys = 64;

    /// <summary>The letters of each layout map read, for as long as the map lives; a map never changes.</summary>
    private static readonly ConditionalWeakTable<LayoutMap, LayoutLetters> _letters = [];

    /// <summary>The letter each key of a layout types, those without a modifier in a table: the quick look reads every key of two tokens in every layout.</summary>
    private sealed class LayoutLetters
    {
        private readonly char?[] _plain = new char?[byte.MaxValue + 1];

        internal LayoutLetters(LayoutMap map)
        {
            Map = map;
            for (int code = 0; code < _plain.Length; code++)
            {
                _plain[code] = Read(new ScanCode((byte)code, IsExtended: false), ModifierState.None);
            }
        }

        internal LayoutMap Map { get; }

        /// <summary>The letter a key types; none for anything else.</summary>
        internal char? Of(Keystroke key) =>
            key is { Modifiers: ModifierState.None, Code.IsExtended: false } ? _plain[key.Code.MakeCode] : Read(key.Code, key.Modifiers);

        private char? Read(ScanCode code, ModifierState modifiers) =>
            Map.Lookup(code, modifiers) is { IsDeadKey: false, Text: [var only] } && char.IsLetter(only) ? only : null;
    }

    /// <summary>Whether letters are two words of a language with one moved across the Space after the first ones, the longer of 5 letters or more; that one, seldom a word, is looked up first.</summary>
    private bool AreWords(ReadOnlySpan<char> letters, int first, string language, Pack pack)
    {
        return ArePartedAt(letters, first + 1) || ArePartedAt(letters, first - 1);

        bool ArePartedAt(ReadOnlySpan<char> text, int at)
        {
            if (at <= 0 || at >= text.Length || Math.Max(at, text.Length - at) < TypoMinLetters)
            {
                return false;
            }

            ReadOnlySpan<char> one = text[..at];
            ReadOnlySpan<char> other = text[at..];
            return one.Length > other.Length ? IsWord(one) && IsWord(other) : IsWord(other) && IsWord(one);
        }

        bool IsWord(ReadOnlySpan<char> word) => pack.Lexicon.TryGetFrequency(word, out _) || _userData.ContainsWord(language, word);
    }

    private static bool HasDigit(string text) => text.AsSpan().IndexOfAnyInRange('0', '9') >= 0;

    /// <summary>Keeps the keys of a token that is a word.</summary>
    private void RememberWord(ReadOnlySpan<Keystroke> keys, LayoutId layout)
    {
        Keystroke[] kept = _wordBefore.Keys.Length >= keys.Length ? _wordBefore.Keys : new Keystroke[Math.Max(16, keys.Length)];
        keys.CopyTo(kept);
        _wordBefore = (kept, keys.Length, layout);
    }

    /// <summary>Why the token alone stayed as typed, for the hint that covers both words.</summary>
    private static NoActionReason ReasonOf(Decision decided) => decided switch
    {
        Decision.NoAction noAction => noAction.Reason,
        Decision.Hint hint => hint.Reason,
        _ => NoActionReason.NotEligible,
    };

    /// <summary>The texts with one letter moved across the Space whose two words are both of one layout's language, by the installed layouts.</summary>
    private List<SpaceText> MovedSpacesOf(ReadOnlySpan<Keystroke> keys, ReadOnlySpan<Keystroke> before, Token previous, Source source, IReadOnlyList<LayoutInfo> installed)
    {
        List<SpaceText> texts = [];
        foreach (LayoutInfo layout in installed)
        {
            if (WordsIn(layout, keys, before, source) is not { } words
                || !IsInCase(words.Second.Core, sentenceStart: false)
                || !IsInCase(words.First.Core, previous.SentenceStart != SentenceStart.No))
            {
                continue;
            }

            (string first, string second) = (words.First.Core, words.Second.Core);

            // Typed one key early, its next letter is the next word's first; one key late, its last letter is the word's before.
            Add(first + second[0], second[1..]);
            Add(first[..^1], first[^1] + second);

            void Add(string one, string other)
            {
                if (one.Length > 0 && other.Length > 0
                    && !char.IsUpper(other[0])
                    && Math.Max(Scalars(one), Scalars(other)) >= TypoMinLetters
                    && KnownBits(one, layout.Language, words.Pack, seen: true) is { } oneBits
                    && KnownBits(other, layout.Language, words.Pack, seen: true) is { } otherBits)
                {
                    // Letters the current layout types too are a rival's in another language: never made (ADR-0074).
                    string token = other + words.Second.After;
                    texts.Add(new SpaceText($"{words.First.Before}{one} {token}", oneBits + otherBits, words.IsRival ? null : token, layout));
                }
            }
        }

        return texts.Exists(text => text.Second is not null) ? texts : [];
    }

    /// <summary>The other fixes of the same keys (ADR-0076): both tokens as one word, the token as two words, and a typo of either.</summary>
    private void AddRivalsTo(
        List<SpaceText> texts,
        ReadOnlySpan<Keystroke> keys,
        ReadOnlySpan<Keystroke> before,
        double asTypedPrevious,
        double asTypedToken,
        bool previousKnown,
        bool known,
        Source source,
        IReadOnlyList<LayoutInfo> installed)
    {
        foreach (LayoutInfo layout in installed)
        {
            if (WordsIn(layout, keys, before, source) is not { } words)
            {
                continue;
            }

            string language = layout.Language;
            (string first, string second) = (words.First.Core, words.Second.Core);
            if (KnownBits(first + second, language, words.Pack) is { } joined)
            {
                texts.Add(new SpaceText(words.First.Before + first + second + words.Second.After, joined, null, layout));
            }

            double previousBits = layout.Id == source.Layout.Id ? asTypedPrevious : Bits(first, language, words.Pack);
            string start = $"{words.First.Before}{first} ";
            if (!known && Scalars(second) >= TypoMinLetters)
            {
                for (int i = 1; i < second.Length; i++)
                {
                    if (KnownBits(second[..i], language, words.Pack) is { } one && KnownBits(second[i..], language, words.Pack) is { } other)
                    {
                        texts.Add(new SpaceText($"{start}{second[..i]} {second[i..]}{words.Second.After}", previousBits + one + other, null, layout));
                    }
                }

                AddTypos(second, start, words.Second.After, previousBits);
            }

            if (!previousKnown && Scalars(first) >= TypoMinLetters)
            {
                AddTypos(first, words.First.Before, $" {second}{words.Second.After}", layout.Id == source.Layout.Id ? asTypedToken : Bits(second, language, words.Pack));
            }

            void AddTypos(string word, string textBefore, string textAfter, double otherWord)
            {
                foreach (TypoCandidate candidate in GeneratorOf(language, words.Pack.Facts).Of(word, words.Pack.Lexicon, _userData, language))
                {
                    double typo = Bits(candidate.Word, language, words.Pack) - TypoPrice + EditTermOf(layout).Of(word, candidate);
                    texts.Add(new SpaceText(textBefore + candidate.Word + textAfter, otherWord + typo, null, layout));
                }
            }
        }
    }

    /// <summary>
    /// The two tokens as a layout reads them, where it may be the one meant: the current one, or another of an enabled language with a pack that no exception
    /// keeps from either's keys; letters alone, nothing else at the Space between them.
    /// </summary>
    private SpacedWords? WordsIn(LayoutInfo layout, ReadOnlySpan<Keystroke> keys, ReadOnlySpan<Keystroke> before, Source source)
    {
        LayoutInfo current = source.Layout;
        bool isCurrent = layout.Id == current.Id;
        if ((!isCurrent && !enabledLanguages.Contains(layout.Language))
            || PackOf(layout.Language) is not { } pack
            || Segmentation.Interpret(before, layout.Map) is not { Trailing: 0 } first
            || Segmentation.Interpret(keys, layout.Map) is not { Leading: 0 } second
            || WordOf(before, first, layout) is not { } one
            || WordOf(keys, second, layout) is not { } other
            || (!isCurrent
                && (_userData.HasException(before[first.Core], current.Language, layout.Language) || _userData.HasException(keys[second.Core], current.Language, layout.Language))))
        {
            return null;
        }

        bool isRival = !isCurrent && Rendering.Render(before, layout.Map) == Rendering.Render(before, current.Map) && Rendering.Render(keys, layout.Map) == Rendering.Render(keys, current.Map);
        return new SpacedWords(one, other, pack, isRival);
    }

    /// <summary>A token's core in a layout with the text around it; none where the core is not letters alone.</summary>
    private static SpacedWord? WordOf(ReadOnlySpan<Keystroke> keys, Interpretation reading, LayoutInfo layout)
    {
        string core = Rendering.Render(keys[reading.Core], layout.Map)!;
        return core.Length > 0 && core.All(char.IsLetter)
            ? new SpacedWord(
                Rendering.Render(keys[..reading.Leading], layout.Map)!, core, Rendering.Render(keys[(reading.Length - reading.Trailing)..], layout.Map)!)
            : null;
    }

    /// <summary>Whether a word is in lower case, but for its first letter at a sentence start.</summary>
    private static bool IsInCase(string word, bool sentenceStart)
    {
        for (int i = sentenceStart ? 1 : 0; i < word.Length; i++)
        {
            if (char.IsUpper(word[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A word's log₂ probability in a language: a known one's by its frequency class, an unknown one's by the character model less a price.</summary>
    private double Bits(string word, string language, Pack pack) =>
        KnownBits(word, language, pack) ?? ((pack.CharModel.LogProb(word) / Math.Log(2)) - UnknownWordPrice);

    /// <summary>A known word's log₂ probability in a language, a user-lexicon word's with its boost; none for an unknown one, nor, where it must be <paramref name="seen"/>, for a form the frequency corpus never had (class 0).</summary>
    private double? KnownBits(string word, string language, Pack pack, bool seen = false)
    {
        bool found = pack.Lexicon.TryGetFrequency(word, out byte frequencyClass);
        bool ofTheUser = _userData.ContainsWord(language, word);
        return (found && !(seen && frequencyClass == 0)) || ofTheUser ? frequencyClass + (ofTheUser ? _thresholds.Weights.UserLexicon : 0) - CertainClass : null;
    }

    /// <summary>A core's log₂ probability as typed: as a word of the current language, else its likeliest reading in an enabled language.</summary>
    private double BitsAsTyped(string core, string language, IReadOnlyList<LayoutInfo> installed)
    {
        if (PackOf(language) is { } own && KnownBits(core, language, own) is { } known)
        {
            return known;
        }

        double bits = double.NegativeInfinity;
        foreach (LayoutInfo layout in installed)
        {
            if ((layout.Language == language || enabledLanguages.Contains(layout.Language)) && PackOf(layout.Language) is { } pack)
            {
                bits = Math.Max(bits, Bits(core, layout.Language, pack));
            }
        }

        // A text the character models find impossible would give every fix an infinite Evidence.
        return double.IsFinite(bits) ? bits : double.NaN;
    }

    /// <summary>A token read in a layout: the text before its core, its core and the text after it.</summary>
    private readonly record struct SpacedWord(string Before, string Core, string After);

    /// <summary>The two tokens read in a layout (ADR-0076).</summary>
    /// <param name="First">The token before.</param>
    /// <param name="Second">The token.</param>
    /// <param name="Pack">The pack of the layout's language.</param>
    /// <param name="IsRival">Whether another layout than the current one types the very text of the current one.</param>
    private readonly record struct SpacedWords(SpacedWord First, SpacedWord Second, Pack Pack, bool IsRival);
}
