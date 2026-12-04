namespace LangSwitcher.Core;

/// <summary>
/// The engine's state (CONTEXT: engine state; ARCHITECTURE §4.2, ticket 031), shown in the tray: whether the engine may
/// correct automatically where the focus is now, and if not, why. Where several apply, the first in this order wins:
/// <see cref="Paused"/>, <see cref="Unsupported"/>, <see cref="Excluded"/>, <see cref="PasswordField"/>,
/// <see cref="Degraded"/>, <see cref="Active"/>. Only <see cref="Active"/> and <see cref="Degraded"/> arm the input gate
/// (decision of 2026-12-04).
/// </summary>
public enum EngineState
{
    /// <summary>Corrects automatically where the focus allows it.</summary>
    Active,

    /// <summary>The user paused the engine: no automatic correction anywhere; manual conversion still works.</summary>
    Paused,

    /// <summary>
    /// The focused application's profile disables it (<c>mode: disabled</c>): password managers, remote and virtual machine
    /// clients by default (ADR-0010). Nothing is buffered, corrected or converted there.
    /// </summary>
    Excluded,

    /// <summary>The focus is a password field (ADR-0010): nothing is buffered, corrected or converted there.</summary>
    PasswordField,

    /// <summary>
    /// The foreground window runs at a higher integrity level than the engine (ADR-0010): Windows would drop its input, so
    /// nothing is buffered, corrected or converted there.
    /// </summary>
    Unsupported,

    /// <summary>
    /// A language enabled in the settings has no pack (ARCHITECTURE §4.2, §7.1): nothing is corrected automatically to or
    /// from it, while the languages with packs are corrected as in <see cref="Active"/>, and manual conversion still works
    /// (decisions of 2026-12-04).
    /// </summary>
    Degraded,
}
