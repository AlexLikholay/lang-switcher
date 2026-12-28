namespace LangSwitcher.Core;

/// <summary>
/// The entries of a profiles document (<c>data/profiles/README.md</c>) by process name, as the settings show and change them
/// (ticket 095): the user's overrides (CONTEXT: profile override) and the built-in profiles. An entry holds only the fields
/// the document gives; <see cref="AppProfiles"/> merges them into the profiles the engine decides with. Immutable, so safe to
/// share between threads.
/// </summary>
public sealed class AppProfileEntries
{
    private static readonly AppProfileEntries _none = new(new(StringComparer.OrdinalIgnoreCase));

    private readonly OrderedDictionary<string, AppProfileFields> _entries;

    private AppProfileEntries(OrderedDictionary<string, AppProfileFields> entries) => _entries = entries;

    /// <summary>The built-in profiles' entries.</summary>
    public static AppProfileEntries BuiltIn { get; } = new(AppProfiles.ReadBuiltIn());

    /// <summary>The process names, each once, in the document's order.</summary>
    public IReadOnlyList<string> Processes => _entries.Keys;

    /// <summary>Reads a profiles document.</summary>
    /// <param name="json">The document; no entries when null, as the user's overrides are by default.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="InvalidDataException">The document is not a valid profiles document; the message names the fault.</exception>
    public static AppProfileEntries Parse(string? json) => json is null ? _none : new(AppProfiles.Read(json));

    /// <summary>The fields a process's entry gives; null where it has none.</summary>
    /// <param name="process">The process name, compared without regard to case.</param>
    /// <returns>The fields.</returns>
    public AppProfileFields? Of(string process) => _entries.TryGetValue(process, out AppProfileFields fields) ? fields : null;

    /// <summary>The entries with one process's given anew: in its place, or at the end where it had none.</summary>
    /// <param name="process">The process name.</param>
    /// <param name="fields">Its fields.</param>
    /// <returns>The changed entries.</returns>
    public AppProfileEntries With(string process, AppProfileFields fields) =>
        new(new(_entries, StringComparer.OrdinalIgnoreCase) { [process] = fields });

    /// <summary>The entries without a process's.</summary>
    /// <param name="process">The process name.</param>
    /// <returns>The changed entries; these where the process has none.</returns>
    public AppProfileEntries Without(string process)
    {
        if (!_entries.ContainsKey(process))
        {
            return this;
        }

        var entries = new OrderedDictionary<string, AppProfileFields>(_entries, StringComparer.OrdinalIgnoreCase);
        _ = entries.Remove(process);
        return new(entries);
    }

    /// <summary>The entries as a profiles document, a profile for each process, which <see cref="Parse"/> reads back.</summary>
    /// <returns>The document as compact JSON; null without an entry.</returns>
    public string? ToJson() => _entries.Count == 0 ? null : AppProfiles.Write(_entries);
}

/// <summary>
/// The fields a profiles document gives a process (<c>data/profiles/README.md</c>), each by the document's own word and null
/// where it is left out.
/// </summary>
public readonly record struct AppProfileFields
{
    /// <summary><c>mode</c>: <c>normal</c>, <c>strict</c> or <c>disabled</c>.</summary>
    public string? Mode { get; init; }

    /// <summary><c>verification</c>: <c>required</c> or <c>preferred</c>.</summary>
    public string? Verification { get; init; }

    /// <summary><c>passwordUnknown</c>: <c>block</c> or <c>allow</c>.</summary>
    public string? PasswordUnknown { get; init; }

    /// <summary><c>typo</c>: <c>hint</c> or <c>off</c>.</summary>
    public string? Typo { get; init; }

    /// <summary><c>quirks</c>.</summary>
    public AppQuirks? Quirks { get; init; }
}
