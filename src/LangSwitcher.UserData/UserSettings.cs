namespace LangSwitcher.UserData;

/// <summary>
/// The user's settings (ARCHITECTURE §8, §10; ticket 061), as <c>settings.json</c> holds them: an immutable value that the
/// <see cref="SettingsStore"/> reads, validates field by field and writes. A field the file omits, or gives an invalid
/// value, takes its default here.
/// </summary>
public sealed record UserSettings
{
    /// <summary>The defaults: every language of v1 enabled, the retroactive pair on, every other optional rule and opt-in off.</summary>
    public static UserSettings Default { get; } = new();

    /// <summary>
    /// The enabled languages, BCP-47 primary subtags as <c>LayoutInfo.Language</c> (lower case, 2–3 letters), each once,
    /// in the user's order; en, ru and uk by default (decision of 2026-12-09). Empty is valid: the settings UI warns and
    /// keeps the engine paused (093). The engine takes them as a set (023).
    /// </summary>
    public IReadOnlyList<string> EnabledLanguages { get; init; } = ["en", "ru", "uk"];

    /// <summary>The hotkeys (ADR-0014, ADR-0035).</summary>
    public HotkeySettings Hotkeys { get; init; } = HotkeySettings.Default;

    /// <summary>
    /// The user's app-profile overrides: a profiles document (<c>data/profiles/README.md</c>) as JSON text, which
    /// <c>AppProfiles.WithUserOverrides</c> merges on the built-in profiles; none when null (the default).
    /// </summary>
    public string? ProfileOverrides { get; init; }

    /// <summary>The feedback on a correction (ARCHITECTURE §10).</summary>
    public FeedbackSettings Feedback { get; init; } = FeedbackSettings.Default;

    /// <summary>Whether the retroactive pair correction is on (ADR-0006); on by default (ADR-0061).</summary>
    public bool RetroactivePairCorrection { get; init; } = true;

    /// <summary>The language of the UI; the system's by default.</summary>
    public UiLanguage UiLanguage { get; init; } = UiLanguage.System;

    /// <summary>Whether the app starts with Windows; off by default (an opt-in of onboarding, 097).</summary>
    public bool Autostart { get; init; }

    /// <summary>Whether the app may check for new versions (ADR-0017); off by default.</summary>
    public bool UpdateCheck { get; init; }

    /// <summary>The typo-correction mode (ADR-0035); <see cref="TypoCorrectionMode.Hint"/> by default.</summary>
    public TypoCorrectionMode TypoCorrection { get; init; } = TypoCorrectionMode.Hint;

    /// <summary>Whether the tray hides a typo hint's text (ADR-0035); off by default.</summary>
    public bool HideHintText { get; init; }

    /// <summary>Whether a typo hint also shows in a window by the tray (ADR-0077); off by default.</summary>
    public bool HintPopup { get; init; }

    /// <summary>The rules that record exceptions by themselves (ADR-0043); off by default.</summary>
    public ExceptionRuleSettings ExceptionRules { get; init; } = ExceptionRuleSettings.Default;

    /// <summary>Undo with Backspace (ADR-0050, ADR-0051, ADR-0053).</summary>
    public UndoSettings Undo { get; init; } = UndoSettings.Default;

    /// <summary>
    /// How many corrections the correction journal keeps, in memory only (ADR-0054): one of <see cref="JournalSizes"/>, the
    /// largest by default.
    /// </summary>
    public int JournalSize { get; init; } = 500;

    /// <summary>The sizes of the journal the settings accept, in order.</summary>
    public static IReadOnlyList<int> JournalSizes { get; } = [20, 100, 500];

    /// <summary>Whether two settings hold the same values; the enabled languages compare in order.</summary>
    /// <param name="other">The other settings.</param>
    /// <returns><see langword="true"/> when every field is equal.</returns>
    public bool Equals(UserSettings? other) =>
        other is not null
        && EnabledLanguages.SequenceEqual(other.EnabledLanguages, StringComparer.Ordinal)
        && Hotkeys == other.Hotkeys
        && string.Equals(ProfileOverrides, other.ProfileOverrides, StringComparison.Ordinal)
        && Feedback == other.Feedback
        && RetroactivePairCorrection == other.RetroactivePairCorrection
        && UiLanguage == other.UiLanguage
        && Autostart == other.Autostart
        && UpdateCheck == other.UpdateCheck
        && TypoCorrection == other.TypoCorrection
        && HideHintText == other.HideHintText
        && HintPopup == other.HintPopup
        && ExceptionRules == other.ExceptionRules
        && Undo == other.Undo
        && JournalSize == other.JournalSize;

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (string language in EnabledLanguages)
        {
            hash.Add(language, StringComparer.Ordinal);
        }

        hash.Add(Hotkeys);
        hash.Add(ProfileOverrides, StringComparer.Ordinal);
        hash.Add(Feedback);
        hash.Add(RetroactivePairCorrection);
        hash.Add(UiLanguage);
        hash.Add(Autostart);
        hash.Add(UpdateCheck);
        hash.Add(TypoCorrection);
        hash.Add(HideHintText);
        hash.Add(HintPopup);
        hash.Add(ExceptionRules);
        hash.Add(Undo);
        hash.Add(JournalSize);
        return hash.ToHashCode();
    }
}

/// <summary>
/// The hotkeys (ADR-0014, ADR-0035; ticket 061). A chord is text such as <c>Ctrl+Shift+K</c> (<see cref="HotkeyChord"/>),
/// null when unassigned; the store checks its syntax only, conflicts are the hotkey editor's (094).
/// </summary>
public sealed record HotkeySettings
{
    /// <summary>The defaults: double Right Ctrl at 300 ms, every chord unassigned.</summary>
    public static HotkeySettings Default { get; } = new();

    /// <summary>The manual-conversion hotkey; double Right Ctrl by default.</summary>
    public ManualConversionTrigger ManualConversion { get; init; } = ManualConversionTrigger.DoubleRightCtrl;

    /// <summary>
    /// The double-tap interval of a double-tap trigger (ADR-0014, <c>ManualConversionHotkey</c>): 300 ms by default,
    /// <see cref="MinDoubleTapInterval"/> to <see cref="MaxDoubleTapInterval"/>, whole milliseconds.
    /// </summary>
    public TimeSpan DoubleTapInterval { get; init; } = TimeSpan.FromMilliseconds(300);

    /// <summary>The explicit "convert selection" chord; unassigned by default.</summary>
    public string? ConvertSelection { get; init; }

    /// <summary>The pause chord; unassigned by default.</summary>
    public string? Pause { get; init; }

    /// <summary>The "add last word" chord; unassigned by default.</summary>
    public string? AddLastWord { get; init; }

    /// <summary>The <i>accept typo fix</i> chord (ADR-0035); unassigned by default.</summary>
    public string? AcceptTypoFix { get; init; }

    /// <summary>The "add selected word" chord (ADR-0073); unassigned by default.</summary>
    public string? AddSelection { get; init; }

    /// <summary>The shortest double-tap interval the settings accept.</summary>
    public static TimeSpan MinDoubleTapInterval { get; } = TimeSpan.FromMilliseconds(150);

    /// <summary>The longest double-tap interval the settings accept.</summary>
    public static TimeSpan MaxDoubleTapInterval { get; } = TimeSpan.FromMilliseconds(600);
}

/// <summary>The feedback on a correction (ARCHITECTURE §10; ticket 061).</summary>
public sealed record FeedbackSettings
{
    /// <summary>The defaults: the icon flashes, no sound.</summary>
    public static FeedbackSettings Default { get; } = new();

    /// <summary>Whether the tray icon flashes on a correction; on by default.</summary>
    public bool Flash { get; init; } = true;

    /// <summary>Whether a sound plays on a correction; off by default.</summary>
    public bool Sound { get; init; }
}

/// <summary>
/// The rules that record exceptions by themselves (ADR-0043, tickets 033 and 034), for layout and typo corrections alike: off until
/// the user turns them on.
/// </summary>
public sealed record ExceptionRuleSettings
{
    /// <summary>The defaults: no rule on; 3 undos once the rule of undos is.</summary>
    public static ExceptionRuleSettings Default { get; } = new();

    /// <summary>Whether the <see cref="Undos"/>-th undo of one correction records its exceptions; off by default.</summary>
    public bool AfterUndos { get; init; }

    /// <summary>How many undos of one correction <see cref="AfterUndos"/> asks for: 3 by default, 1 to <see cref="MaxUndos"/>.</summary>
    public int Undos { get; init; } = 3;

    /// <summary>
    /// Whether deleting exactly the corrected word, selected, with Delete, by typing or by pasting over it records its
    /// exceptions (ticket 034); off by default.
    /// </summary>
    public bool AfterDeletion { get; init; }

    /// <summary>The most undos the settings accept.</summary>
    public const int MaxUndos = 10;
}

/// <summary>Undo with Backspace (ticket 106): its window, and what may follow an undo, off until the user turns it on.</summary>
public sealed record UndoSettings
{
    /// <summary>The defaults: windows of 3 s; an undone word stays as typed and is deleted letter by letter.</summary>
    public static UndoSettings Default { get; } = new();

    /// <summary>
    /// How long after a correction two Backspaces undo it (ADR-0053), in seconds: 3 by default, <see cref="MinSeconds"/> to
    /// <see cref="MaxSeconds"/>.
    /// </summary>
    public int WindowSeconds { get; init; } = 3;

    /// <summary>Whether an undone word may be corrected automatically again (ADR-0050); off by default.</summary>
    public bool CorrectsUndone { get; init; }

    /// <summary>Whether the next Backspace after an undo deletes the whole undone text (ADR-0051); off by default.</summary>
    public bool DeletesUndone { get; init; }

    /// <summary>
    /// How long after an undo <see cref="DeletesUndone"/> holds (ADR-0051), in seconds: 3 by default, <see cref="MinSeconds"/>
    /// to <see cref="MaxSeconds"/>.
    /// </summary>
    public int DeletionWindowSeconds { get; init; } = 3;

    /// <summary>The shortest window the settings accept, in seconds.</summary>
    public const int MinSeconds = 1;

    /// <summary>The longest window the settings accept, in seconds.</summary>
    public const int MaxSeconds = 10;
}

/// <summary>What triggers manual conversion (ADR-0014): double Right Ctrl, or an alternative for keyboards without it.</summary>
public enum ManualConversionTrigger
{
    /// <summary>Two taps of Right Ctrl (<c>double:RightCtrl</c>), the default.</summary>
    DoubleRightCtrl,

    /// <summary>Two taps of Right Shift (<c>double:RightShift</c>).</summary>
    DoubleRightShift,

    /// <summary>The Pause key (<c>Pause</c>).</summary>
    Pause,
}

/// <summary>The language of the UI (ARCHITECTURE §10).</summary>
public enum UiLanguage
{
    /// <summary>The system's UI language where it is one of the app's, else English (<c>system</c>).</summary>
    System,

    /// <summary>English (<c>en</c>).</summary>
    English,

    /// <summary>Russian (<c>ru</c>).</summary>
    Russian,

    /// <summary>Ukrainian (<c>uk</c>).</summary>
    Ukrainian,
}

/// <summary>The typo-correction mode (ADR-0035; CONTEXT): what the engine does with a typo candidate.</summary>
public enum TypoCorrectionMode
{
    /// <summary>No typo correction (<c>off</c>).</summary>
    Off,

    /// <summary>Typo texts only in the conversion cycle (<c>hotkey</c>).</summary>
    Hotkey,

    /// <summary>A typo hint, accepted by hotkey (<c>hint</c>), the default.</summary>
    Hint,

    /// <summary>Corrects where the <c>auto</c> set is met, else hints (<c>auto</c>).</summary>
    Auto,
}
