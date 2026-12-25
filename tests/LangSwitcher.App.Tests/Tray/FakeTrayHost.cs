using LangSwitcher.App.Tray;
using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>An app the test sets the state of: raises what the running one would, and records what the tray asks.</summary>
internal sealed class FakeTrayHost : ITrayHost
{
    public EngineState State { get; private set; }

    public string? CurrentLanguage { get; private set; } = "en";

    public bool IsTrayInForeground { get; private set; }

    public IReadOnlyList<string> LanguagesWithoutPack { get; init; } = [];

    public UserSettings Settings { get; private set; } = UserSettings.Default with { UiLanguage = UiLanguage.English };

    public TypoHint? TypoHint { get; private set; }

    public bool CanToolTipHoldTypedText { get; init; } = true;

    public event EventHandler? Changed;

    public event EventHandler? Corrected;

    internal List<string> Asked { get; } = [];

    internal bool HasSubscribers => Changed is not null || Corrected is not null;

    internal int LayoutsAdopted { get; private set; }

    public void AdoptCurrentLayout() => LayoutsAdopted++;

    public void Pause() => Asked.Add("pause");

    public void Resume() => Asked.Add("resume");

    public void AddLastWordToDictionary() => Asked.Add("add last word");

    public void AddSelectionToDictionary() => Asked.Add("add selection");

    internal void Set(EngineState? state = null, UserSettings? settings = null)
    {
        State = state ?? State;
        Settings = settings ?? Settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void SetLanguage(string? language, bool isTrayInForeground = false)
    {
        MoveSilently(language, isTrayInForeground);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The foreground moves between windows of one layout, which raises nothing.</summary>
    internal void MoveSilently(string? language, bool isTrayInForeground) => (CurrentLanguage, IsTrayInForeground) = (language, isTrayInForeground);

    internal void SetHint(TypoHint? hint)
    {
        TypoHint = hint;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Correct() => Corrected?.Invoke(this, EventArgs.Empty);
}
