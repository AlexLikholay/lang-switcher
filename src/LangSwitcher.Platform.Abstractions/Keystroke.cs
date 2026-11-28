namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// One physical key press or release as the engine sees it (ADR-0021). The engine never takes characters as input:
/// text is rendered from keystrokes through a <see cref="LayoutMap"/>. A sequence of keystrokes is typed content and
/// is never logged or persisted, except as an exception record (ADR-0027).
/// </summary>
/// <param name="Code">The key's scan code, extended flag included.</param>
/// <param name="Kind">What the key is for, classified by the platform adapter.</param>
/// <param name="Modifiers">The modifiers held and the Caps Lock state, not counting this key's own change.</param>
/// <param name="Direction">Press or release.</param>
/// <param name="TimestampMs">
/// When the event happened, in milliseconds on a monotonic clock of the platform. Only differences between keystrokes
/// of the same source are meaningful (e.g. the 300 ms of the manual-conversion hotkey); it is not the
/// <see cref="TimeProvider"/> clock.
/// </param>
public readonly record struct Keystroke(ScanCode Code, KeyKind Kind, ModifierState Modifiers, KeyDirection Direction, long TimestampMs);
