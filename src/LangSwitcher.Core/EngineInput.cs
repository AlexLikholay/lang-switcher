using System.Collections.Frozen;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// A message to the engine thread (CONTEXT: engine input), read in order from the engine's one channel. The family is
/// closed: only the types in this file derive from it.
/// </summary>
internal abstract record EngineInput
{
    private protected EngineInput()
    {
    }
}

/// <summary>An input event of the keyboard source, in the order the source reported it.</summary>
/// <param name="Event">The event.</param>
internal sealed record KeyboardInput(InputEvent Event) : EngineInput;

/// <summary>A focus snapshot of the focus context provider (ticket 021), in the order the provider published it.</summary>
/// <param name="Snapshot">The snapshot.</param>
internal sealed record FocusInput(FocusSnapshot Snapshot) : EngineInput;

/// <summary>The undo window opened <paramref name="Window"/>-th has lasted its length (ADR-0025, ADR-0053, ticket 027).</summary>
/// <param name="Window">Which undo window, by the order the engine opened them in.</param>
internal sealed record UndoWindowTimeout(long Window) : EngineInput;

/// <summary>The selection has had time to settle after the last input that could change it (ADR-0043, ticket 034).</summary>
/// <param name="Settling">Which settling, by the corrected word's count.</param>
internal sealed record SelectionSettled(long Settling) : EngineInput;

/// <summary>The "add last word to dictionary" command (ARCHITECTURE §5.6, ticket 028), from the tray menu or a hotkey.</summary>
internal sealed record AddLastWordCommand : EngineInput;

/// <summary>The explicit "convert selection" command (ARCHITECTURE §5.6, ticket 029), from its hotkey through the platform (ticket 074).</summary>
internal sealed record ConvertSelectionCommand : EngineInput;

/// <summary>The user pauses the engine (ARCHITECTURE §5.6, ticket 031), from the tray menu or a hotkey.</summary>
internal sealed record PauseCommand : EngineInput;

/// <summary>The user resumes the engine after a pause (ticket 031).</summary>
internal sealed record ResumeCommand : EngineInput;

/// <summary>The "accept typo fix" command (ARCHITECTURE §5.7 step 7, ticket 085), from the tray or its hotkey through the platform.</summary>
internal sealed record AcceptTypoFixCommand : EngineInput;

/// <summary>
/// "Never like this" on an entry of the correction journal (ADR-0035, ticket 085): what the entry's undo would forbid, as the
/// user's own rule.
/// </summary>
/// <param name="Entry">The entry.</param>
internal sealed record NeverLikeThisCommand(CorrectionJournalEntry Entry) : EngineInput;

/// <summary>An undo of an entry from the correction journal's window (ADR-0028, ticket 092).</summary>
/// <param name="Entry">The entry.</param>
internal sealed record UndoFromJournalCommand(CorrectionJournalEntry Entry) : EngineInput;

/// <summary>The correction journal's window was opened or closed (ticket 092).</summary>
/// <param name="Follow">Whether it is open.</param>
internal sealed record FollowJournalCommand(bool Follow) : EngineInput;

/// <summary>The user clears the correction journal from its window (ADR-0054, ticket 107).</summary>
internal sealed record ClearJournalCommand : EngineInput;

/// <summary>
/// The user's input has had time to settle while the journal's window is open (ticket 092): the text before the caret may be
/// read for its "Undo".
/// </summary>
internal sealed record JournalUndoDue : EngineInput;

/// <summary>The settings window saved changed settings (ticket 093): the engine applies them from the next input on.</summary>
/// <param name="EnabledLanguages">The languages enabled in the settings.</param>
/// <param name="Settings">The engine settings.</param>
internal sealed record ApplySettingsCommand(FrozenSet<string> EnabledLanguages, EngineSettings Settings) : EngineInput;
