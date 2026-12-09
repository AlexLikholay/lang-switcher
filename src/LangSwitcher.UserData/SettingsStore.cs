using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.UserData;

/// <summary>
/// The settings store (ARCHITECTURE §8; ticket 061): the user's settings in <c>settings.json</c> in the data directory the
/// App gives it, human-readable. Each field is checked on its own: one that is invalid takes its default, the others are
/// kept, and its value stays in the file until the user sets that field; members the store does not know are kept too, so
/// a file from a later version loses nothing. A write goes to a temporary file that then replaces the file, so an
/// interrupted write leaves the previous file whole. A corrupt file, or one of a newer format, is set aside and the
/// defaults are loaded. Every fault is counted, content-free (<see cref="SettingsDiagnostic"/>); nothing is thrown for the
/// file (fail-open).
/// </summary>
public sealed class SettingsStore
{
    /// <summary>The file's name in the data directory.</summary>
    public const string FileName = "settings.json";

    /// <summary>The format version this build reads and writes (the <c>format</c> member; a file without one is read as it).</summary>
    public const int FormatVersion = 1;

    private const string FormatMember = "format";

    private static readonly JsonSerializerOptions _writeOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonDocumentOptions _readOptions = new() { AllowDuplicateProperties = false };

    private readonly string _path;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly Action? _afterTempWritten;
    private readonly bool _writable;
    private readonly Lock _gate = new();
    private readonly HashSet<SettingsField> _invalid = [];
    private JsonObject _document;
    private UserSettings _current;

    private SettingsStore(string path, IDiagnosticsSink diagnostics, Action? afterTempWritten, bool writable, JsonObject document, UserSettings current)
    {
        _path = path;
        _diagnostics = diagnostics;
        _afterTempWritten = afterTempWritten;
        _writable = writable;
        _document = document;
        _current = current;
    }

    /// <summary>The settings now: those read when the store opened, then the last ones saved. Any thread.</summary>
    public UserSettings Current => Volatile.Read(ref _current);

    /// <summary>
    /// Raised when <see cref="Save"/> changed the settings, on the thread that saved them, after the file was written (or
    /// its write failed): for the engine and the UI. Saving equal settings raises nothing.
    /// </summary>
    public event EventHandler<SettingsChangedEventArgs>? Changed;

    /// <summary>
    /// Opens the settings of a data directory (<c>%LOCALAPPDATA%\LangSwitcher\</c> in the App) and reads them. Never fails
    /// for the file: none gives the defaults; a corrupt one, or one of a newer format, is set aside
    /// (<c>settings.json.corrupt-*</c>, <c>settings.json.newer-*</c>) and gives the defaults; one that cannot be read is
    /// left as it is, and the settings then live in memory only. The directory is created on the first save.
    /// </summary>
    /// <param name="dataDirectory">The data directory.</param>
    /// <param name="diagnostics">Where the store counts its content-free diagnostics (<see cref="SettingsDiagnostic"/>).</param>
    /// <param name="timeProvider">The time a file set aside is named after.</param>
    /// <returns>The store.</returns>
    public static SettingsStore Open(string dataDirectory, IDiagnosticsSink diagnostics, TimeProvider timeProvider) =>
        Open(dataDirectory, diagnostics, timeProvider, afterTempWritten: null);

    /// <summary><see cref="Open(string, IDiagnosticsSink, TimeProvider)"/>, with a hook each write calls once its temporary file is written (tests).</summary>
    internal static SettingsStore Open(string dataDirectory, IDiagnosticsSink diagnostics, TimeProvider timeProvider, Action? afterTempWritten)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataDirectory);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string path = Path.Combine(dataDirectory, FileName);
        DeleteTemporaryFile(path);
        (JsonObject? document, bool writable) = Load(path, diagnostics, timeProvider);
        var store = new SettingsStore(path, diagnostics, afterTempWritten, writable, document ?? [], UserSettings.Default);
        if (document is not null)
        {
            store._current = store.ReadFields(document);
        }

        return store;
    }

    /// <summary>
    /// Saves the settings: they apply at once (<see cref="Current"/>), the file is written atomically, and
    /// <see cref="Changed"/> is raised when they differ from the previous ones. A write that fails is counted
    /// (<see cref="SettingsDiagnostic.WriteFailed"/>), leaves the previous file and still applies the settings.
    /// </summary>
    /// <param name="settings">The settings; the profile overrides are kept as compact JSON text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException">A field of <paramref name="settings"/> is invalid; nothing is changed.</exception>
    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        UserSettings previous;
        lock (_gate)
        {
            foreach (SettingsFieldCodec codec in SettingsFieldCodec.All)
            {
                settings = codec.Read(codec.Write(settings), settings)
                    ?? throw new ArgumentException($"The setting {codec.Field} is invalid.", nameof(settings));
            }

            previous = _current;
            if (settings == previous)
            {
                return;
            }

            _document = Compose(settings, previous);
            if (_writable)
            {
                Write(_document);
            }

            Volatile.Write(ref _current, settings);
        }

        Changed?.Invoke(this, new SettingsChangedEventArgs(previous, settings));
    }

    /// <summary>
    /// Deletes the store's files (<c>settings.json</c>, its temporary file and the files set aside) and returns to the
    /// defaults, raising <see cref="Changed"/> when they differ from the settings before; for "delete all my data"
    /// (<see cref="UserDataEraser"/>). The next <see cref="Save"/> writes a new file.
    /// </summary>
    /// <returns>The number of its files that could not be deleted.</returns>
    internal int DeleteAll()
    {
        UserSettings previous;
        int left;
        lock (_gate)
        {
            left = UserDataFiles.Delete(Path.GetDirectoryName(_path)!, [FileName, FileName + ".tmp"], [FileName + ".corrupt-", FileName + ".newer-"]);
            previous = _current;
            _document = [];
            _invalid.Clear();
            Volatile.Write(ref _current, UserSettings.Default);
        }

        if (previous != UserSettings.Default)
        {
            Changed?.Invoke(this, new SettingsChangedEventArgs(previous, UserSettings.Default));
        }

        return left;
    }

    /// <summary>
    /// Reads the file: the document, or null for the defaults; and whether the store may write the file (not when it could
    /// not be read or set aside).
    /// </summary>
    private static (JsonObject? Document, bool Writable) Load(string path, IDiagnosticsSink diagnostics, TimeProvider timeProvider)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return (null, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            diagnostics.Count(SettingsDiagnostic.FileUnavailable);
            return (null, false);
        }

        SettingsDiagnostic? fault = Parse(bytes, out JsonObject? document);
        if (fault is not { } reason)
        {
            return (document, true);
        }

        diagnostics.Count(reason);
        try
        {
            SetAside(path, reason == SettingsDiagnostic.FileFromNewerVersion ? "newer" : "corrupt", timeProvider);
            return (null, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            diagnostics.Count(SettingsDiagnostic.FileUnavailable);
            return (null, false);
        }
    }

    /// <summary>Parses the file's bytes: null and the document when it is a settings file of this format, else why not.</summary>
    private static SettingsDiagnostic? Parse(byte[] bytes, out JsonObject? document)
    {
        document = null;
        try
        {
            if (JsonNode.Parse(bytes, documentOptions: _readOptions) is not JsonObject root)
            {
                return SettingsDiagnostic.FileCorrupt;
            }

            if (root.TryGetPropertyValue(FormatMember, out JsonNode? format))
            {
                if (format is not JsonValue value || value.GetValueKind() != JsonValueKind.Number
                    || !value.TryGetValue(out int version) || version < 1)
                {
                    return SettingsDiagnostic.FileCorrupt;
                }

                if (version > FormatVersion)
                {
                    return SettingsDiagnostic.FileFromNewerVersion;
                }
            }

            document = root;
            return null;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
        {
            return SettingsDiagnostic.FileCorrupt;
        }
    }

    /// <summary>Renames the file to a name of its own beside it.</summary>
    private static void SetAside(string path, string kind, TimeProvider timeProvider)
    {
        string stem = $"{path}.{kind}-{timeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}";
        string target = stem;
        for (int n = 2; File.Exists(target); n++)
        {
            target = stem + "-" + n.ToString(CultureInfo.InvariantCulture);
        }

        File.Move(path, target);
    }

    /// <summary>Removes the temporary file an interrupted write may have left; it is never read.</summary>
    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path + ".tmp");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A write replaces it; until then it is ignored.
        }
    }

    /// <summary>Reads each field of the document onto the defaults; an invalid one keeps its default and is counted.</summary>
    private UserSettings ReadFields(JsonObject document)
    {
        UserSettings settings = UserSettings.Default;
        foreach (SettingsFieldCodec codec in SettingsFieldCodec.All)
        {
            JsonNode? group = codec.Group is null ? document : document[codec.Group];
            if (codec.Group is not null && group is null)
            {
                continue;
            }

            if (group is not JsonObject members)
            {
                Invalid(codec.Field);
                continue;
            }

            if (!members.TryGetPropertyValue(codec.Name, out JsonNode? node))
            {
                continue;
            }

            if (codec.Read(node, settings) is { } read)
            {
                settings = read;
            }
            else
            {
                Invalid(codec.Field);
            }
        }

        return settings;
    }

    private void Invalid(SettingsField field)
    {
        _ = _invalid.Add(field);
        _diagnostics.Count(SettingsDiagnostic.FieldInvalid);
        _diagnostics.Count(field);
    }

    /// <summary>
    /// The document to write: the format, every field in order (an invalid value the user has not changed as it was in the
    /// file), then the members the store does not know, as they were.
    /// </summary>
    private JsonObject Compose(UserSettings settings, UserSettings previous)
    {
        JsonObject old = _document;
        JsonObject composed = new() { [FormatMember] = FormatVersion };
        foreach (IGrouping<string?, SettingsFieldCodec> top in SettingsFieldCodec.All.GroupBy(codec => codec.Group ?? codec.Name))
        {
            string name = top.Key!;
            if (top.First().Group is null)
            {
                SettingsFieldCodec codec = top.Single();
                composed[name] = Value(codec, old, settings, previous);
                continue;
            }

            JsonNode? oldGroup = old[name];
            if (oldGroup is not null and not JsonObject && top.All(codec => KeepsRawValue(codec, settings, previous)))
            {
                composed[name] = oldGroup.DeepClone();
                continue;
            }

            JsonObject group = [];
            foreach (SettingsFieldCodec codec in top)
            {
                group[codec.Name] = Value(codec, oldGroup as JsonObject, settings, previous);
            }

            CopyUnknownMembers(oldGroup as JsonObject, group, top.Select(codec => codec.Name));
            composed[name] = group;
        }

        CopyUnknownMembers(old, composed, [FormatMember, .. SettingsFieldCodec.All.Select(codec => codec.Group ?? codec.Name)]);
        foreach (SettingsFieldCodec codec in SettingsFieldCodec.All)
        {
            if (!KeepsRawValue(codec, settings, previous))
            {
                _ = _invalid.Remove(codec.Field);
            }
        }

        return composed;
    }

    private JsonNode? Value(SettingsFieldCodec codec, JsonObject? oldMembers, UserSettings settings, UserSettings previous) =>
        KeepsRawValue(codec, settings, previous) && oldMembers is not null && oldMembers.TryGetPropertyValue(codec.Name, out JsonNode? raw)
            ? raw?.DeepClone()
            : codec.Write(settings);

    /// <summary>Whether a field that was invalid in the file is left as it was: the user has not set it since.</summary>
    private bool KeepsRawValue(SettingsFieldCodec codec, UserSettings settings, UserSettings previous) =>
        _invalid.Contains(codec.Field) && JsonNode.DeepEquals(codec.Write(settings), codec.Write(previous));

    private static void CopyUnknownMembers(JsonObject? from, JsonObject to, IEnumerable<string?> known)
    {
        if (from is null)
        {
            return;
        }

        HashSet<string?> names = new(known, StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> member in from)
        {
            if (!names.Contains(member.Key))
            {
                to[member.Key] = member.Value?.DeepClone();
            }
        }
    }

    /// <summary>Writes the document to a temporary file, then replaces the file with it.</summary>
    private void Write(JsonObject document)
    {
        string temporary = _path + ".tmp";
        try
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            byte[] bytes = Encoding.UTF8.GetBytes(document.ToJsonString(_writeOptions) + Environment.NewLine);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            _afterTempWritten?.Invoke();
            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _diagnostics.Count(SettingsDiagnostic.WriteFailed);
            DeleteTemporaryFile(_path);
        }
    }

    /// <summary>The settings store's own sink for checking profile overrides: it only notes that something was counted.</summary>
    internal sealed class CountingSink : IDiagnosticsSink
    {
        internal bool Counted { get; private set; }

        public void Count<TEvent>(TEvent diagnostic) where TEvent : struct, Enum => Counted = true;

        public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration) where TMetric : struct, Enum
        {
        }
    }

    /// <summary>Whether a profile-overrides document is one <see cref="AppProfiles.WithUserOverrides"/> accepts.</summary>
    internal static bool AreValidOverrides(string json)
    {
        var sink = new CountingSink();
        _ = AppProfiles.WithUserOverrides(json, sink);
        return !sink.Counted;
    }
}
