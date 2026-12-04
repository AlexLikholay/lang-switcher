namespace LangPackBuilder;

/// <summary>
/// The source adapters the pipeline knows, by the name a source manifest gives them (CONTEXT: source adapter). Ticket 043
/// has the generic ones; the source-specific ones (SCOWL, OpenCorpora, Hunspell) come with tickets 044 and 045.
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

    /// <summary>The generic adapters: <c>word-list</c> and <c>frequency-list</c>.</summary>
    public static SourceAdapters Generic { get; } = new(
        new Dictionary<string, IWordFormAdapter>(StringComparer.Ordinal) { ["word-list"] = new WordListAdapter() },
        new Dictionary<string, IFrequencyAdapter>(StringComparer.Ordinal) { ["frequency-list"] = new FrequencyListAdapter() });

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
