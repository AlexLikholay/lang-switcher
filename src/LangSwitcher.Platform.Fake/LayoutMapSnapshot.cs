using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// A layout-map snapshot (ADR-0020): the layout map of one Windows keyboard under its own language, captured by
/// tools/LayoutMapDump into <c>data/layouts/&lt;KLID&gt;.json</c>, so that tests and tools render key sequences
/// through real Windows layouts on any OS. The product never reads snapshots. The format is described in
/// data/layouts/README.md.
/// </summary>
public sealed class LayoutMapSnapshot
{
    /// <summary>The version of the format this class reads and writes.</summary>
    public const int FormatVersion = 1;

    private const string FileExtension = ".json";

    private static readonly SnapshotJsonContext _json = new(new JsonSerializerOptions
    {
        // Snapshots are data files, never embedded in HTML: Cyrillic letters and punctuation stay readable.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    });

    /// <summary>Describes a snapshot.</summary>
    /// <param name="klid">The KLID of the keyboard: eight uppercase hexadecimal digits, e.g. <c>00020422</c>.</param>
    /// <param name="language">The language of the keyboard (BCP-47, as layouts report it), e.g. <c>uk</c>.</param>
    /// <param name="name">The English name of the keyboard, e.g. "Ukrainian (Enhanced)".</param>
    /// <param name="windowsBuild">The Windows build the map was captured on, e.g. <c>10.0.26300.9974</c>.</param>
    /// <param name="map">The layout map.</param>
    /// <exception cref="ArgumentException">The KLID is malformed, or the language, name or build is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
    public LayoutMapSnapshot(string klid, string language, string name, string windowsBuild, LayoutMap map)
    {
        ThrowIfNotKlid(klid);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(windowsBuild);
        ArgumentNullException.ThrowIfNull(map);
        Klid = klid;
        Language = language;
        Name = name;
        WindowsBuild = windowsBuild;
        Map = map;
    }

    /// <summary>The KLID of the keyboard; also the file name and the <see cref="LayoutId"/> of <see cref="ToLayoutInfo"/>.</summary>
    public string Klid { get; }

    /// <summary>The language of the keyboard, e.g. <c>uk</c>.</summary>
    public string Language { get; }

    /// <summary>The English name of the keyboard.</summary>
    public string Name { get; }

    /// <summary>The Windows build the map was captured on.</summary>
    public string WindowsBuild { get; }

    /// <summary>The layout map.</summary>
    public LayoutMap Map { get; }

    /// <summary>Reads a snapshot.</summary>
    /// <param name="json">The document.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="InvalidDataException">The document is not a valid snapshot of this format version.</exception>
    public static LayoutMapSnapshot Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        SnapshotDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, _json.SnapshotDocument);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("Not a layout-map snapshot: " + e.Message, e);
        }

        if (document is null)
        {
            throw new InvalidDataException("Not a layout-map snapshot: the document is null.");
        }

        if (document.Format != FormatVersion)
        {
            throw new InvalidDataException($"Layout-map snapshot format {document.Format} is not supported; this reader reads format {FormatVersion}.");
        }

        try
        {
            return new LayoutMapSnapshot(
                document.Klid, document.Language, document.Name, document.WindowsBuild, new LayoutMap(document.Entries.Select(ToEntry)));
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException("Not a valid layout-map snapshot: " + e.Message, e);
        }
    }

    /// <summary>Reads the snapshot of a keyboard from <c>&lt;directory&gt;/&lt;KLID&gt;.json</c>.</summary>
    /// <param name="directory">The directory, e.g. data/layouts.</param>
    /// <param name="klid">The KLID of the keyboard.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="ArgumentException"><paramref name="klid"/> is malformed.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid snapshot, or it holds another keyboard.</exception>
    public static LayoutMapSnapshot Load(string directory, string klid)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ThrowIfNotKlid(klid);

        string path = PathOf(directory, klid);
        LayoutMapSnapshot snapshot = Parse(File.ReadAllText(path));
        return snapshot.Klid == klid
            ? snapshot
            : throw new InvalidDataException($"{path} holds the snapshot of keyboard {snapshot.Klid}, not {klid}.");
    }

    /// <summary>The installed layout this snapshot stands for: id = KLID, the snapshot's language and map.</summary>
    /// <returns>The layout.</returns>
    public LayoutInfo ToLayoutInfo() => new(new LayoutId(Klid), Language, Map);

    /// <summary>Writes the snapshot: indented by two spaces, LF line ends, a final line end, entries in map order.</summary>
    /// <returns>The document.</returns>
    public string ToJson()
    {
        var document = new SnapshotDocument
        {
            Format = FormatVersion,
            Klid = Klid,
            Language = Language,
            Name = Name,
            WindowsBuild = WindowsBuild,
            Entries =
            [
                .. Map.Entries.Select(entry => new SnapshotEntry
                {
                    ScanCode = entry.Code.ToString(),
                    Modifiers = entry.Modifiers.ToString(),
                    Text = entry.Text,
                    DeadKey = entry.IsDeadKey,
                }),
            ],
        };

        return JsonSerializer.Serialize(document, _json.SnapshotDocument) + "\n";
    }

    /// <summary>Writes the snapshot to <c>&lt;directory&gt;/&lt;KLID&gt;.json</c> in UTF-8 without a byte order mark.</summary>
    /// <param name="directory">An existing directory.</param>
    /// <returns>The path of the file.</returns>
    /// <exception cref="IOException">The file cannot be written.</exception>
    public string Save(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        string path = PathOf(directory, Klid);
        File.WriteAllText(path, ToJson(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    private static string PathOf(string directory, string klid) => Path.Combine(directory, klid + FileExtension);

    private static void ThrowIfNotKlid(string klid)
    {
        if (klid is not { Length: 8 } || !klid.All(char.IsAsciiHexDigitUpper))
        {
            throw new ArgumentException($"A KLID is eight uppercase hexadecimal digits, not '{klid}'.", nameof(klid));
        }
    }

    private static LayoutMapEntry ToEntry(SnapshotEntry entry) =>
        new(ParseScanCode(entry.ScanCode), ParseModifiers(entry.Modifiers), entry.Text, entry.DeadKey);

    /// <summary>A scan code exactly as <see cref="ScanCode.ToString"/> writes it, e.g. <c>0x0010</c> or <c>0xE035</c>.</summary>
    private static ScanCode ParseScanCode(string text)
    {
        // An unsupported prefix (FromValue throws an ArgumentException) is reported by Parse.
        if (text.StartsWith("0x", StringComparison.Ordinal)
            && ushort.TryParse(text.AsSpan(2), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out ushort value)
            && ScanCode.FromValue(value) is var code
            && code.ToString() == text)
        {
            return code;
        }

        throw new InvalidDataException($"A scan code is written like 0x0010, or 0xE035 for an extended key, not '{text}'.");
    }

    /// <summary>Modifiers exactly as <see cref="Enum.ToString()"/> writes them, e.g. <c>None</c> or <c>Shift, CapsLock</c>.</summary>
    private static ModifierState ParseModifiers(string text) =>
        Enum.TryParse(text, ignoreCase: false, out ModifierState modifiers) && modifiers.ToString() == text
            ? modifiers
            : throw new InvalidDataException($"Modifiers are written like 'None' or 'Shift, CapsLock', not '{text}'.");
}
