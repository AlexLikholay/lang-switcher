using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.UserData;

/// <summary>One key of an exception's key sequence, as stored: its scan code and its modifiers, Shift and Caps Lock left out
/// (<see cref="KeySequenceForms"/>; ticket 060).</summary>
/// <param name="Code">The key's scan code.</param>
/// <param name="Modifiers">Its modifiers other than Shift and Caps Lock.</param>
public readonly record struct ExceptionKey(ScanCode Code, ModifierState Modifiers);
