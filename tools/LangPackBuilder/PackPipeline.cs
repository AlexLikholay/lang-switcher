using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;

namespace LangPackBuilder;

/// <summary>
/// The build pipeline (ARCHITECTURE §7.3, ticket 043): a source manifest that passed the licence policy → every source
/// fetched and verified → expand (word-form adapters) → merge (the merge normalisation of ticket 045: apostrophes
/// canonicalised, forms outside the alphabet dropped, folded spellings of the spelling variants added (ticket 058);
/// repeats dropped) → frequency join → lexicon (041) and character-model (042) sections → the pack (040) with the licence ledger in its manifest. Every
/// stage is deterministic, so the same inputs give the same bytes on the same runtime and OS.
/// </summary>
public sealed class PackPipeline
{
    private readonly SourceAdapters _adapters;
    private readonly Func<SourceManifest, IFrequencyJoin> _join;

    /// <param name="adapters">The source adapters.</param>
    /// <param name="join">The frequency join of a pack, made from its source manifest (its spelling variants).</param>
    public PackPipeline(SourceAdapters adapters, Func<SourceManifest, IFrequencyJoin> join)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        ArgumentNullException.ThrowIfNull(join);
        _adapters = adapters;
        _join = join;
    }

    /// <summary>The builder's adapters with the frequency join of ticket 045.</summary>
    public static PackPipeline Default { get; } = new(SourceAdapters.Default, manifest => new RelativeFrequencyJoin(manifest.SpellingVariants));

    /// <summary>
    /// Builds the pack and writes it to <paramref name="outputPath"/>, replacing it only once the pack is whole; returns
    /// its stats report.
    /// </summary>
    /// <param name="manifest">The source manifest.</param>
    /// <param name="origin">The source manifest's file name or path, for the problems.</param>
    /// <param name="cache">Where the sources are fetched from.</param>
    /// <param name="outputPath">The pack file to write; its directory is created.</param>
    /// <param name="cancellationToken">Cancels the downloads.</param>
    /// <exception cref="BuildException">A source has no adapter, cannot be fetched, or holds data a section rejects.</exception>
    public async Task<PackStats> BuildAsync(SourceManifest manifest, string origin, SourceCache cache, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentException.ThrowIfNullOrEmpty(outputPath);
        IReadOnlyList<string> problems = _adapters.Problems(manifest, origin);
        if (problems.Count > 0)
        {
            throw new BuildException(problems);
        }

        List<IReadOnlyList<string>> paths = [];
        foreach (SourceEntry source in manifest.Sources)
        {
            paths.Add(await cache.FetchAsync(source, cancellationToken).ConfigureAwait(false));
        }

        LexiconNormalization normalization = new(manifest.Alphabet, manifest.InWordChars, manifest.SpellingVariants, manifest.OneLetterWords, manifest.NotWords);
        HashSet<string> forms = new(StringComparer.Ordinal);
        HashSet<string> dropped = new(StringComparer.Ordinal);
        Dictionary<string, long> counts = new(StringComparer.Ordinal);
        for (int i = 0; i < paths.Count; i++)
        {
            string adapter = manifest.Sources[i].Adapter;
            if (_adapters.WordForms.TryGetValue(adapter, out IWordFormAdapter? wordForms))
            {
                foreach (string form in wordForms.ReadForms(paths[i]))
                {
                    string? kept = normalization.Keep(form);
                    if (kept is null)
                    {
                        dropped.Add(LexiconForms.Canonicalize(form));
                    }
                    else
                    {
                        forms.Add(kept);
                    }
                }
            }
            else
            {
                foreach ((string form, long count) in _adapters.Frequencies[adapter].ReadCounts(paths[i]))
                {
                    string key = LexiconForms.Canonicalize(form);
                    counts[key] = checked(counts.GetValueOrDefault(key) + count);
                }
            }
        }

        HashSet<string> folded = new(forms.Select(normalization.FoldedSpelling).OfType<string>(), StringComparer.Ordinal);
        long alreadyForms = folded.Count(forms.Contains);
        forms.UnionWith(folded);
        AddListedWords(origin, "shortWords", manifest.ShortWords.Keys, forms);
        AddListedWords(origin, "sentenceStartWords", manifest.SentenceStartWords.Keys, forms);
        AddListedWords(origin, "preferredTwins", manifest.PreferredTwins.Keys, forms);
        AddListedWords(origin, "dominantTwins", manifest.DominantTwins.Keys, forms);

        string[] sorted = [.. forms];
        Array.Sort(sorted, StringComparer.Ordinal);
        IFrequencyJoin join = _join(manifest);
        IReadOnlyList<PackWord> words = join.Join(sorted, counts);
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = new()
        {
            [PackSectionType.Lexicon] = Stage("the lexicon cannot be built", () => LexiconBuilder.Build(words.Select(w => (w.Form, w.FrequencyClass)))),
            [PackSectionType.CharModel] = Stage("the character model cannot be built", () => CharModelBuilder.Build(words.Select(w => (w.Form, w.Weight)))),
        };

        Write(outputPath, manifest, LedgerOf(manifest), sections);
        return StatsOf(join, words, dropped.Count, folded.Count - alreadyForms, alreadyForms, counts);
    }

    /// <summary>
    /// The words of a manifest's list (ADR-0049, ADR-0056, ADR-0063) as forms: each must be a form in some case; one the sources hold only in another
    /// case (en <c>OK</c> for <c>ok</c>) is added in lower case, and the frequency join gives it that form's class (one key).
    /// </summary>
    /// <exception cref="BuildException">A listed word is no form in any case.</exception>
    private static void AddListedWords(string origin, string list, IEnumerable<string> words, HashSet<string> forms)
    {
        List<string> problems = [];
        foreach (string word in words.Order(StringComparer.Ordinal))
        {
            if (forms.Contains(word))
            {
                continue;
            }

            if (forms.Any(form => form.Length == word.Length && string.Equals(form.ToLowerInvariant(), word, StringComparison.Ordinal)))
            {
                forms.Add(word);
            }
            else
            {
                problems.Add($"{origin}: '{list}': '{word}' is no form of the lexicon in any case.");
            }
        }

        if (problems.Count > 0)
        {
            throw new BuildException(problems);
        }
    }

    /// <summary>The stats report (ticket 045): the lexicon's forms and its coverage of the frequency sources.</summary>
    private static PackStats StatsOf(
        IFrequencyJoin join, IReadOnlyList<PackWord> words, long dropped, long added, long alreadyForms, IReadOnlyDictionary<string, long> counts)
    {
        HashSet<string> lexiconKeys = new(words.Select(w => join.KeyOf(w.Form)), StringComparer.Ordinal);
        Dictionary<string, long> keyCounts = new(StringComparer.Ordinal);
        foreach ((string form, long count) in counts)
        {
            string key = join.KeyOf(form);
            keyCounts[key] = checked(keyCounts.GetValueOrDefault(key) + count);
        }

        string[] top = [.. keyCounts
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Take(PackStats.TopSize)
            .Select(entry => entry.Key)];
        return new PackStats(
            Forms: words.Count,
            DroppedForms: dropped,
            AddedSpellings: added,
            FoldedSpellingsAlreadyForms: alreadyForms,
            FormsWithCount: words.Count(w => w.FrequencyClass > 0),
            FrequencyTokens: keyCounts.Values.Sum(),
            FrequencyKeys: keyCounts.Count,
            TopEntries: top.Length,
            TopCovered: top.Count(lexiconKeys.Contains),
            TokensCovered: keyCounts.Where(entry => lexiconKeys.Contains(entry.Key)).Sum(entry => entry.Value));
    }

    /// <summary>The pack's manifest: the language facts and the licence ledger (CONTEXT), sources in the file's order.</summary>
    private static PackManifest LedgerOf(SourceManifest manifest) => new(
        manifest.Language,
        manifest.Script,
        manifest.Alphabet,
        manifest.InWordChars,
        manifest.MinVetoFreq,
        manifest.SpellingVariants,
        [.. manifest.Sources.Select(s => new PackSource(s.Name, s.Version, s.License, s.Attribution))],
        [.. manifest.Sources.Select(s => s.License).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
        manifest.ShortWords,
        manifest.SentenceStartWords,
        manifest.PreferredTwins,
        manifest.DominantTwins);

    private static void Write(
        string outputPath,
        SourceManifest source,
        PackManifest manifest,
        IReadOnlyDictionary<PackSectionType, ReadOnlyMemory<byte>> sections)
    {
        string full = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string part = full + ".part";
        try
        {
            using (FileStream file = new(part, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Stage("the pack cannot be written", () => PackWriter.Write(file, source.PackVersion, manifest, sections));
            }

            File.Move(part, full, overwrite: true);
        }
        finally
        {
            File.Delete(part);
        }
    }

    private static T Stage<T>(string failure, Func<T> stage)
    {
        try
        {
            return stage();
        }
        catch (ArgumentException exception)
        {
            throw new BuildException($"{failure}: {exception.Message}", exception);
        }
    }

    private static void Stage(string failure, Action stage) => Stage(failure, () =>
    {
        stage();
        return true;
    });
}
