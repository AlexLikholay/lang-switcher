using LangSwitcher.App.Settings;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>An app whose settings, layouts and packs the test sets: saves as the store does, and raises what the running one would.</summary>
internal sealed class FakeSettingsHost : ISettingsHost
{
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
