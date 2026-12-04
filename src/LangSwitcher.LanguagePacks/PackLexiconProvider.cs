using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The packs of the enabled languages for the engine (<see cref="ILexiconProvider"/>), loaded once and kept mapped until
/// disposed. A language has all of its pack or nothing: a pack that cannot be opened, breaks a rule of the format, is of
/// another language, lacks its lexicon or character model, or whose section a reader cannot read gives none of its
/// parts, so the engine is <c>Degraded</c> for that language (ARCHITECTURE §4.2). Each such failure is recorded in
/// <see cref="LoadFailures"/> and counted as its <see cref="PackRejection"/>, content-free. Sections of other types,
/// the reserved word model included, are ignored.
/// </summary>
public sealed class PackLexiconProvider : ILexiconProvider, IDisposable
{
    private readonly Dictionary<string, LoadedPack> _packs;
    private readonly List<PackReader> _readers;

    private PackLexiconProvider(Dictionary<string, LoadedPack> packs, List<PackReader> readers, Dictionary<string, PackRejection> failures)
    {
        _packs = packs;
        _readers = readers;
        LoadFailures = failures;
    }

    /// <summary>Why the pack of each language that failed to load was rejected.</summary>
    public IReadOnlyDictionary<string, PackRejection> LoadFailures { get; }

    /// <summary>Loads packs.</summary>
    /// <param name="packPathsByLanguage">The pack file of each language (BCP-47, compared ordinally).</param>
    /// <param name="readers">The readers of the lexicon and character-model sections.</param>
    /// <param name="diagnostics">Where each load failure is counted.</param>
    /// <returns>The provider; never throws for a pack that fails to load.</returns>
    public static PackLexiconProvider Load(
        IReadOnlyDictionary<string, string> packPathsByLanguage,
        IPackSectionReaders readers,
        IDiagnosticsSink diagnostics)
    {
        ArgumentNullException.ThrowIfNull(packPathsByLanguage);
        ArgumentNullException.ThrowIfNull(readers);
        ArgumentNullException.ThrowIfNull(diagnostics);

        Dictionary<string, LoadedPack> packs = new(StringComparer.Ordinal);
        List<PackReader> open = [];
        Dictionary<string, PackRejection> failures = new(StringComparer.Ordinal);
        foreach ((string language, string path) in packPathsByLanguage)
        {
            PackReader? reader = null;
            try
            {
                reader = PackReader.Open(path);
                packs[language] = LoadPack(reader, language, readers);
                open.Add(reader);
            }
            catch (PackFormatException exception)
            {
                reader?.Dispose();
                failures[language] = exception.Reason;
                diagnostics.Count(exception.Reason);
            }
        }

        return new PackLexiconProvider(packs, open, failures);
    }

    /// <inheritdoc/>
    public ILanguageInfo? LanguageInfoFor(string language) => _packs.GetValueOrDefault(language)?.Facts;

    /// <inheritdoc/>
    public ILexicon? LexiconFor(string language) => _packs.GetValueOrDefault(language)?.Lexicon;

    /// <inheritdoc/>
    public ICharModel? CharModelFor(string language) => _packs.GetValueOrDefault(language)?.CharModel;

    /// <summary>Unmaps every pack: nothing this provider gave may be used afterwards.</summary>
    public void Dispose()
    {
        foreach (PackReader reader in _readers)
        {
            reader.Dispose();
        }
    }

    private static LoadedPack LoadPack(PackReader reader, string language, IPackSectionReaders readers)
    {
        if (reader.Language != language)
        {
            throw new PackFormatException(PackRejection.LanguageMismatch);
        }

        if (!reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> lexicon)
            || !reader.TryGetSection(PackSectionType.CharModel, out ReadOnlyMemory<byte> charModel))
        {
            throw new PackFormatException(PackRejection.MissingSection);
        }

        try
        {
            return new LoadedPack(new PackLanguageInfo(reader.Manifest), readers.ReadLexicon(lexicon), readers.ReadCharModel(charModel));
        }
#pragma warning disable CA1031 // A section reader's fault rejects that pack only: fail-open (ADR-0016).
        catch (Exception exception) when (exception is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            throw new PackFormatException(PackRejection.SectionUnreadable, exception);
        }
    }

    private sealed record LoadedPack(ILanguageInfo Facts, ILexicon Lexicon, ICharModel CharModel);
}
