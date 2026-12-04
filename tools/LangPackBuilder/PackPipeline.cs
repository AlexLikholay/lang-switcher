using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;

namespace LangPackBuilder;

/// <summary>
/// The build pipeline (ARCHITECTURE §7.3, ticket 043): a source manifest that passed the licence policy → every source
/// fetched and verified → expand (word-form adapters) → merge (apostrophes canonicalised, repeats dropped) → frequency join
/// → lexicon (041) and character-model (042) sections → the pack (040) with the licence ledger in its manifest. Every
/// stage is deterministic, so the same inputs give the same bytes on the same runtime and OS.
/// </summary>
public sealed class PackPipeline
{
    private readonly SourceAdapters _adapters;
    private readonly IFrequencyJoin _join;

    public PackPipeline(SourceAdapters adapters, IFrequencyJoin join)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        ArgumentNullException.ThrowIfNull(join);
        _adapters = adapters;
        _join = join;
    }

    /// <summary>The generic adapters with the provisional frequency join.</summary>
    public static PackPipeline Default { get; } = new(SourceAdapters.Generic, new LogFrequencyJoin());

    /// <summary>Builds the pack and writes it to <paramref name="outputPath"/>, replacing it only once the pack is whole.</summary>
    /// <param name="manifest">The source manifest.</param>
    /// <param name="origin">The source manifest's file name or path, for the problems.</param>
    /// <param name="cache">Where the sources are fetched from.</param>
    /// <param name="outputPath">The pack file to write; its directory is created.</param>
    /// <param name="cancellationToken">Cancels the downloads.</param>
    /// <exception cref="BuildException">A source has no adapter, cannot be fetched, or holds data a section rejects.</exception>
    public async Task BuildAsync(SourceManifest manifest, string origin, SourceCache cache, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentException.ThrowIfNullOrEmpty(outputPath);
        IReadOnlyList<string> problems = _adapters.Problems(manifest, origin);
        if (problems.Count > 0)
        {
            throw new BuildException(problems);
        }

        List<string> paths = [];
        foreach (SourceEntry source in manifest.Sources)
        {
            paths.Add(await cache.FetchAsync(source, cancellationToken).ConfigureAwait(false));
        }

        HashSet<string> forms = new(StringComparer.Ordinal);
        Dictionary<string, long> counts = new(StringComparer.Ordinal);
        for (int i = 0; i < paths.Count; i++)
        {
            string adapter = manifest.Sources[i].Adapter;
            if (_adapters.WordForms.TryGetValue(adapter, out IWordFormAdapter? wordForms))
            {
                forms.UnionWith(wordForms.ReadForms(paths[i]).Select(LexiconForms.Canonicalize));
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

        string[] sorted = [.. forms];
        Array.Sort(sorted, StringComparer.Ordinal);
        IReadOnlyList<PackWord> words = _join.Join(sorted, counts);
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = new()
        {
            [PackSectionType.Lexicon] = Stage("the lexicon cannot be built", () => LexiconBuilder.Build(words.Select(w => (w.Form, w.FrequencyClass)))),
            [PackSectionType.CharModel] = Stage("the character model cannot be built", () => CharModelBuilder.Build(words.Select(w => (w.Form, w.Weight)))),
        };

        Write(outputPath, manifest, LedgerOf(manifest), sections);
    }

    /// <summary>The pack's manifest: the language facts and the licence ledger (CONTEXT), sources in the file's order.</summary>
    private static PackManifest LedgerOf(SourceManifest manifest) => new(
        manifest.Language,
        manifest.Script,
        manifest.Alphabet,
        manifest.InWordChars,
        manifest.MinVetoFreq,
        [.. manifest.Sources.Select(s => new PackSource(s.Name, s.Version, s.License, s.Attribution))],
        [.. manifest.Sources.Select(s => s.License).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);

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
