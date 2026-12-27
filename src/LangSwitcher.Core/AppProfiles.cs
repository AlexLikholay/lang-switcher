using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The app profiles (CONTEXT: app profile; ARCHITECTURE §6, ADR-0008, ADR-0010, ADR-0024, ticket 031): the profile of each
/// application, by process name, compared without regard to case. The built-in profiles are
/// data/profiles/app-profiles.json, which Core carries in its assembly (decision of 2026-12-04), so that the exclusions of
/// ADR-0010 cannot be lost with a file next to the app; the user's overrides merge on top, field by field. A profiles
/// document's format is described in data/profiles/README.md. Immutable, so safe to share between threads.
/// </summary>
public sealed class AppProfiles
{
    /// <summary>The version of the format a profiles document is read in.</summary>
    public const int FormatVersion = 1;

    /// <summary>The name of the built-in profiles in Core's assembly.</summary>
    private const string BuiltInResource = "LangSwitcher.Core.app-profiles.json";

    private const string WordAutoCorrect = "word.autocorrect";

    private static readonly AppProfilesJsonContext _json = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // A misspelt member would go unread; a repeated one would win unseen.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,

        // A field left out keeps the built-in profile's, so a written document names only the fields given.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    });

    private readonly FrozenDictionary<string, AppProfile> _profiles;

    private AppProfiles(FrozenDictionary<string, AppProfile> profiles) => _profiles = profiles;

    /// <summary>The built-in profiles alone.</summary>
    public static AppProfiles BuiltIn { get; } = new(Resolve(ReadBuiltIn(), []));

    /// <summary>
    /// The built-in profiles with the user's overrides merged on top: for each process the overrides name, each field they
    /// give replaces the built-in profile's, and the fields they omit keep it. Overrides that are not a valid profiles
    /// document are dropped whole, the built-in profiles are used alone and the sink counts
    /// <c>ProfileDiagnostic.InvalidUserProfiles</c>, content-free; nothing is thrown.
    /// </summary>
    /// <param name="userOverrides">The user's overrides, a profiles document; none when null.</param>
    /// <param name="diagnostics">Where an invalid document is reported.</param>
    /// <returns>The profiles.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="diagnostics"/> is null.</exception>
    public static AppProfiles WithUserOverrides(string? userOverrides, IDiagnosticsSink diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (userOverrides is null)
        {
            return BuiltIn;
        }

        try
        {
            return new(Resolve(ReadBuiltIn(), Read(userOverrides)));
        }
        catch (InvalidDataException)
        {
            diagnostics.Count(ProfileDiagnostic.InvalidUserProfiles);
            return BuiltIn;
        }
    }

    /// <summary>Reads a profiles document alone, with no built-in profiles under it.</summary>
    /// <param name="json">The document.</param>
    /// <returns>The profiles.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="InvalidDataException">The document is not a valid profiles document; the message names the fault.</exception>
    internal static AppProfiles Parse(string json) => new(Resolve(Read(json), []));

    /// <summary>The profile of an application; <see cref="AppProfile.Default"/> for one no profile names, or no name.</summary>
    /// <param name="processName">The application's process name, e.g. <c>KeePassXC.exe</c>.</param>
    internal AppProfile For(string? processName) =>
        processName is not null && _profiles.TryGetValue(processName, out AppProfile profile) ? profile : AppProfile.Default;

    /// <summary>The built-in profiles' entries, from Core's assembly.</summary>
    internal static OrderedDictionary<string, AppProfileFields> ReadBuiltIn()
    {
        using Stream stream = typeof(AppProfiles).Assembly.GetManifestResourceStream(BuiltInResource)
            ?? throw new InvalidOperationException("The built-in app profiles are missing from Core's assembly.");
        return Read(() => JsonSerializer.Deserialize(stream, _json.AppProfilesDocument));
    }

    /// <summary>Each process's profile: the base entry, then the override's fields on top, then the defaults for what neither gives.</summary>
    private static FrozenDictionary<string, AppProfile> Resolve(
        OrderedDictionary<string, AppProfileFields> builtIn, OrderedDictionary<string, AppProfileFields> overrides)
    {
        var profiles = new Dictionary<string, AppProfile>(StringComparer.OrdinalIgnoreCase);
        foreach (string process in builtIn.Keys.Union(overrides.Keys, StringComparer.OrdinalIgnoreCase))
        {
            AppProfileFields under = builtIn.GetValueOrDefault(process);
            AppProfileFields over = overrides.GetValueOrDefault(process);
            string mode = over.Mode ?? under.Mode ?? "normal";
            profiles[process] = new AppProfile(
                mode == "strict" ? ProfileMode.Strict : ProfileMode.Normal,
                (over.Verification ?? under.Verification) == "required" ? VerificationRequirement.Required : VerificationRequirement.Preferred,
                (over.PasswordUnknown ?? under.PasswordUnknown) == "allow" ? PasswordUnknownPolicy.Allow : PasswordUnknownPolicy.Block,
                IsDisabled: mode == "disabled",
                over.Quirks ?? under.Quirks ?? AppQuirks.None)
            {
                Typo = (over.Typo ?? under.Typo) switch
                {
                    "hint" => TypoLimit.Hint,
                    "off" => TypoLimit.Off,
                    _ => TypoLimit.None,
                },
            };
        }

        return profiles.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Reads and validates a profiles document: its entries by process name.</summary>
    internal static OrderedDictionary<string, AppProfileFields> Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Read(() => JsonSerializer.Deserialize(json, _json.AppProfilesDocument));
    }

    /// <summary>Reads and validates a profiles document the function deserializes: its entries by process name.</summary>
    private static OrderedDictionary<string, AppProfileFields> Read(Func<AppProfilesDocument?> deserialize)
    {
        AppProfilesDocument? document;
        try
        {
            document = deserialize();
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("Not a profiles document: " + e.Message, e);
        }

        if (document is null)
        {
            throw new InvalidDataException("Not a profiles document: the document is null.");
        }

        int format = document.Format ?? throw Invalid("format is missing.");
        if (format != FormatVersion)
        {
            throw Invalid(Invariant($"format {format} is not supported; this reader reads format {FormatVersion}."));
        }

        List<AppProfileDocument?> profiles = document.Profiles ?? throw Invalid("profiles is missing.");
        var entries = new OrderedDictionary<string, AppProfileFields>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < profiles.Count; index++)
        {
            string path = Invariant($"profiles[{index}]");
            AppProfileDocument profile = profiles[index] ?? throw Invalid(path + " is null.");
            var entry = new AppProfileFields
            {
                Mode = OneOf(profile.Mode, path + ".mode", "normal", "strict", "disabled"),
                Verification = OneOf(profile.Verification, path + ".verification", "required", "preferred"),
                PasswordUnknown = OneOf(profile.PasswordUnknown, path + ".passwordUnknown", "block", "allow"),
                Typo = OneOf(profile.Typo, path + ".typo", "hint", "off"),
                Quirks = QuirksOf(profile.Quirks, path + ".quirks"),
            };
            List<string?> processes = profile.Processes is { Count: > 0 } named ? named : throw Invalid(path + ".processes is missing or empty.");
            foreach (string? process in processes)
            {
                if (string.IsNullOrWhiteSpace(process))
                {
                    throw Invalid(path + ".processes has an empty name.");
                }

                // A process named twice would have two profiles; which one counts would be a guess.
                if (!entries.TryAdd(process, entry))
                {
                    throw Invalid(path + ".processes names a process another profile of the document names.");
                }
            }
        }

        return entries;
    }

    /// <summary>Writes entries as a profiles document, a profile for each process; the reader reads it back the same.</summary>
    internal static string Write(IEnumerable<KeyValuePair<string, AppProfileFields>> entries)
    {
        var document = new AppProfilesDocument
        {
            Format = FormatVersion,
            Profiles =
            [
                .. entries.Select(entry => new AppProfileDocument
                {
                    Processes = [entry.Key],
                    Mode = entry.Value.Mode,
                    Verification = entry.Value.Verification,
                    PasswordUnknown = entry.Value.PasswordUnknown,
                    Quirks = entry.Value.Quirks switch
                    {
                        null => null,
                        AppQuirks.None => [],
                        _ => [WordAutoCorrect],
                    },
                    Typo = entry.Value.Typo,
                }),
            ],
        };
        return JsonSerializer.Serialize(document, _json.AppProfilesDocument);
    }

    private static string? OneOf(string? value, string path, params string[] allowed) =>
        value is null || allowed.Contains(value, StringComparer.Ordinal)
            ? value
            : throw Invalid(Invariant($"{path} is not one of {string.Join(", ", allowed)}."));

    private static AppQuirks? QuirksOf(List<string?>? quirks, string path)
    {
        if (quirks is null)
        {
            return null;
        }

        AppQuirks all = AppQuirks.None;
        foreach (string? quirk in quirks)
        {
            all |= quirk switch
            {
                WordAutoCorrect => AppQuirks.WordAutoCorrect,
                _ => throw Invalid(path + " has a quirk this reader does not know."),
            };
        }

        return all;
    }

    private static InvalidDataException Invalid(string fault) => new("Not a valid profiles document: " + fault);

    /// <summary>Numbers as the messages write them, whatever the culture.</summary>
    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>The JSON document of <see cref="AppProfiles"/> (format 1, data/profiles/README.md); every member nullable, so that a missing one is reported.</summary>
internal sealed class AppProfilesDocument
{
    public int? Format { get; init; }

    public List<AppProfileDocument?>? Profiles { get; init; }
}

/// <summary>One profile of a profiles document.</summary>
internal sealed class AppProfileDocument
{
    public List<string?>? Processes { get; init; }

    public string? Mode { get; init; }

    public string? Verification { get; init; }

    public string? PasswordUnknown { get; init; }

    public List<string?>? Quirks { get; init; }

    public string? Typo { get; init; }
}

/// <summary>Source-generated serialization of <see cref="AppProfilesDocument"/> (Core is trimmable and AOT-compatible, ADR-0020).</summary>
[JsonSerializable(typeof(AppProfilesDocument))]
internal sealed partial class AppProfilesJsonContext : JsonSerializerContext;
