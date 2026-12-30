using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>An app whose settings, layouts and packs the test sets: saves as the store does, and raises what the running one would.</summary>
internal sealed class FakeSettingsHost : ISettingsHost, IDisposable
{
    private readonly Lazy<(TemporaryDirectory Directory, SqliteUserStore Store)> _store = new(() =>
    {
        var directory = new TemporaryDirectory();
        return (directory, SqliteUserStore.Open(directory.Path, new RecordingSink(), TimeProvider.System));
    });

    public UserSettings Settings { get; private set; } = UserSettings.Default with { UiLanguage = UiLanguage.English };

    public IReadOnlyList<string> InstalledLanguages { get; private set; } = ["en", "ru", "uk"];

    public IReadOnlyList<string> PackLanguages { get; init; } = ["en", "ru", "uk"];

    public event EventHandler? Changed;

    /// <summary>Every save, in order.</summary>
    internal List<UserSettings> Saved { get; } = [];

    internal bool HasSubscribers => Changed is not null;

    /// <summary>Saves as the store does: the change is raised on the saving thread, after the write, only when something changed.</summary>
    public void Save(UserSettings settings)
    {
        Saved.Add(settings);
        if (settings != Settings)
        {
            Settings = settings;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>What the conflict check answers; every chord is free by default.</summary>
    internal Func<KeyChord, HotkeyAvailability> Availability { get; set; } = _ => HotkeyAvailability.Free;

    /// <summary>The key captures opened, in order.</summary>
    internal List<FakeCapture> Captures { get; } = [];

    public IDisposable CaptureKeys(Action<Keystroke> onKey, Action onEnded)
    {
        var capture = new FakeCapture(onKey, onEnded);
        Captures.Add(capture);
        return capture;
    }

    public HotkeyAvailability CheckHotkey(KeyChord chord) => Availability(chord);

    /// <summary>The applications running; none by default.</summary>
    internal IReadOnlyList<string> Running { get; set; } = [];

    public IReadOnlyList<string> RunningApplications() => Running;

    /// <summary>A real store in a directory of its own, made where a test asks for it.</summary>
    public SqliteUserStore UserStore => _store.Value.Store;

    /// <summary>The committed snapshots of the layouts of <see cref="InstalledLanguages"/>.</summary>
    public IReadOnlyList<LayoutInfo> Layouts => [.. InstalledLanguages.Select(LayoutOf)];

    public ILanguageInfo? LanguageInfoFor(string language) => language switch
    {
        "en" => new Facts("en", "abcdefghijklmnopqrstuvwxyz", "'-"),
        "ru" => new Facts("ru", "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "-"),
        "uk" => new Facts("uk", "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя", "'-"),
        _ => null,
    };

    public IReadOnlyList<PackLicences> Packs { get; init; } = [];

    /// <summary>What "delete all my data" answers.</summary>
    internal DeleteAllResult DeleteResult { get; init; }

    /// <summary>How often all data was deleted.</summary>
    internal int Deletions { get; private set; }

    /// <summary>Empties the lists and returns to the defaults, as the app does.</summary>
    public DeleteAllResult DeleteAllMyData()
    {
        Deletions++;
        foreach (UserLexiconEntry entry in UserStore.Words())
        {
            _ = UserStore.RemoveWord(entry.Language, entry.Word);
        }

        Set(UserSettings.Default);
        return DeleteResult;
    }

    /// <summary>Each time writing for a list started and ended.</summary>
    internal List<bool> Writing { get; } = [];

    public void PauseForWriting(bool isWriting) => Writing.Add(isWriting);

    public void Dispose()
    {
        if (_store.IsValueCreated)
        {
            _store.Value.Store.Dispose();
            _store.Value.Directory.Dispose();
        }
    }

    private static LayoutInfo LayoutOf(string language)
    {
        string klid = language switch
        {
            "ru" => "00000419",
            "uk" => "00020422",
            _ => "00000409",
        };
        return LayoutMapSnapshot.Load(Path.Combine(AppContext.BaseDirectory, "layouts"), klid).ToLayoutInfo();
    }

    /// <summary>The settings change elsewhere: the tray, "delete all my data".</summary>
    internal void Set(UserSettings settings)
    {
        Settings = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The user installs or removes a layout.</summary>
    internal void SetInstalled(params string[] languages)
    {
        InstalledLanguages = languages;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>A key capture the test types into; it ends when disposed or when the test ends it, as after its longest duration.</summary>
internal sealed class FakeCapture(Action<Keystroke> onKey, Action onEnded) : IDisposable
{
    internal bool IsOpen { get; private set; } = true;

    public void Dispose() => End();

    internal void End()
    {
        if (IsOpen)
        {
            IsOpen = false;
            onEnded();
        }
    }

    /// <summary>A key goes down with the modifiers held.</summary>
    internal void Press(byte makeCode, ModifierState modifiers = ModifierState.None, KeyKind kind = KeyKind.Printable, bool extended = false) =>
        onKey(new Keystroke(new ScanCode(makeCode, extended), kind, modifiers, KeyDirection.Down, 0));

    internal void Release(byte makeCode, KeyKind kind) =>
        onKey(new Keystroke(new ScanCode(makeCode, IsExtended: false), kind, ModifierState.None, KeyDirection.Up, 0));
}

/// <summary>A language's facts, as a pack gives them: the letters in both cases.</summary>
internal sealed class Facts(string language, string letters, string inWordChars) : ILanguageInfo
{
    public string Language => language;

    public string Script => language == "en" ? "Latin" : "Cyrillic";

    public IReadOnlySet<char> Alphabet { get; } = new HashSet<char>(letters + letters.ToUpperInvariant());

    public IReadOnlySet<char> InWordChars { get; } = new HashSet<char>(inWordChars);

    public byte MinVetoFreq => 0;

    public IReadOnlyDictionary<char, char> SpellingVariants { get; } = new Dictionary<char, char>();

    public IReadOnlyDictionary<string, IReadOnlySet<string>> ShortWords { get; } = new Dictionary<string, IReadOnlySet<string>>();

    public IReadOnlyDictionary<string, IReadOnlySet<string>> SentenceStartWords { get; } = new Dictionary<string, IReadOnlySet<string>>();

    public IReadOnlyDictionary<string, IReadOnlySet<string>> PreferredTwins { get; } = new Dictionary<string, IReadOnlySet<string>>();

    public IReadOnlyDictionary<string, IReadOnlySet<string>> DominantTwins { get; } = new Dictionary<string, IReadOnlySet<string>>();
}

/// <summary>The user's files as the test has them: no dialog, streams in memory.</summary>
internal sealed class FakeUserFiles : IUserFiles
{
    /// <summary>The file the user picks to save to or to open; null for a cancelled dialog.</summary>
    internal Func<Stream?> Picked { get; set; } = () => null;

    /// <summary>The files opened for the user.</summary>
    internal List<string> Shown { get; } = [];

    public Task<Stream?> CreateAsync(string title, string fileName, string fileType) => Task.FromResult(Picked());

    public Task<Stream?> OpenAsync(string title, string fileType) => Task.FromResult(Picked());

    public Task<bool> ShowAsync(string path)
    {
        Shown.Add(path);
        return Task.FromResult(true);
    }
}
