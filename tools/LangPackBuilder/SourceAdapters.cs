namespace LangPackBuilder;

/// <summary>
/// The source adapters the pipeline knows, by the name a source manifest gives them (CONTEXT: source adapter). Ticket 043
/// has the generic ones, 044 the Hunspell expander, 045 OpenCorpora (SCOWL comes as a Hunspell dictionary).
/// </summary>
public sealed class SourceAdapters
{
    public SourceAdapters(IReadOnlyDictionary<string, IWordFormAdapter> wordForms, IReadOnlyDictionary<string, IFrequencyAdapter> frequencies)
    {
        ArgumentNullException.ThrowIfNull(wordForms);
        ArgumentNullException.ThrowIfNull(frequencies);
        if (wordForms.Keys.Intersect(frequencies.Keys, StringComparer.Ordinal).Any())
        {
            throw new ArgumentException("A name is both a word-form and a frequency adapter.", nameof(frequencies));
        }

        WordForms = wordForms;
        Frequencies = frequencies;
    }

    /// <summary>The builder's adapters: <c>word-list</c>, <c>frequency-list</c> (ticket 043), <c>hunspell</c> (044), <c>opencorpora</c> (045) <c>wordfreq</c> (056) and <c>wordfreq-apostrophes</c> (118).</summary>
    public static SourceAdapters Default { get; } = new(
        new Dictionary<string, IWordFormAdapter>(StringComparer.Ordinal) { ["word-list"] = new WordListAdapter(), ["hunspell"] = new HunspellAdapter(), ["opencorpora"] = new OpenCorporaAdapter() },
        new Dictionary<string, IFrequencyAdapter>(StringComparer.Ordinal) { ["frequency-list"] = new FrequencyListAdapter(), ["wordfreq"] = new WordfreqAdapter(), ["wordfreq-apostrophes"] = new WordfreqAdapter(apostrophesOnly: true) });

    /// <summary>The word-form adapters (expand stage).</summary>
    public IReadOnlyDictionary<string, IWordFormAdapter> WordForms { get; }

    /// <summary>The frequency adapters (frequency join).</summary>
    public IReadOnlyDictionary<string, IFrequencyAdapter> Frequencies { get; }

    /// <summary>Each source of the manifest whose adapter is not known, as a problem starting with <paramref name="origin"/>.</summary>
    public IReadOnlyList<string> Problems(SourceManifest manifest, string origin)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return [.. manifest.Sources
            .Where(source => !WordForms.ContainsKey(source.Adapter) && !Frequencies.ContainsKey(source.Adapter))
            .Select(source => $"{origin}: source '{source.Name}': no adapter is named '{source.Adapter}'.")];
    }
}
