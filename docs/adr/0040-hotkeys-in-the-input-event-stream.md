# ADR-0040: Hotkeys in the input event stream

Status: Accepted · 2026-12-11 (ticket 074; chosen by the user) · Amends ADR-0014 (Pause), ADR-0021 (the input event family); ARCHITECTURE §5.1, §5.6, §12, §15

## Context
Ticket 074 gives the platform the hotkeys of ADR-0014 and ADR-0035: the chords *convert selection*, *pause*, *add last
word* and *accept typo fix* (unassigned by default, `HotkeySettings`, ticket 061), and the alternatives of the manual
conversion hotkey, double Right Shift and Pause. The ticket said the platform detects double Right Ctrl and its
alternatives "from the event stream", but Core already detects double Right Ctrl on the keys the engine sees
(`ManualConversionHotkey`, ticket 028); a second detector in the platform would convert twice. The notes of tickets 029,
072 and ADR-0035 had the App call `Engine.ConvertSelection()` and the like when a chord fires, but such a call is an
engine input written from another thread: it can overtake keys the keyboard source has queued and the engine has not read
yet, so a manual conversion by Pause typed right after a word would convert part of it. Pause is a buffer reset trigger
(ticket 012): reported as a key, it would reset the token it is meant to convert.

## Decision
- **One event in the stream.** The keyboard source reports a fired hotkey as an input event of its own,
  `HotkeyPressed(Hotkey)`, in order with the keys, once every key of its chord is up (the injector and the clipboard
  bridge refuse while Ctrl, Alt, Shift or Win is down, tickets 013, 072). `Hotkey`: `ManualConversion`,
  `ConvertSelection`, `Pause`, `AddLastWord`, `AcceptTypoFix`. The engine acts on it as on the matching command
  (`ManualConversion` as double Right Ctrl does; `Pause` pauses, or resumes a paused engine; `AcceptTypoFix` once ticket
  085 gives the command). It is no key: it ends no token, conversion cycle or undo window by itself, and resets nothing.
  The App no longer wires chords to engine commands.
- **Assigned through the port.** `IKeyboardSource.SetHotkeys` takes the bindings (`HotkeyBinding`: a hotkey, a
  `KeyChord` and an optional `HotkeyCondition`), from any thread, replacing the earlier ones. A `KeyChord` is the
  modifiers Ctrl, Alt, Shift and Win (either side, exactly those held) and one key by its scan code, its physical place,
  so `Ctrl+K` is `Ctrl+Л` on a Cyrillic layout too; translating the settings' key names to scan codes is the App's (090,
  094). A modifier key is never a chord's key: Ctrl and Shift are never swallowed. AltGr is not Ctrl+Alt: AltGr with a key
  types text and fires no chord.
- **Swallowed.** The key of an assigned chord pressed with exactly its modifiers is swallowed, with its auto-repeat and
  release, and is not reported as a keystroke: it reaches no window and the token buffer does not see it. The modifiers
  pass as they were pressed. Where the chord has Ctrl, Alt or Win, the platform sends a *mask key* (an unassigned virtual
  key, marked as our own input) while they are still down, so that their release alone opens no menu, no Start menu and
  switches no layout. A chord that is not assigned, or whose condition is inactive, is an ordinary key.
- **Double taps stay in Core.** Double Right Ctrl and double Right Shift are detected only by Core's
  `ManualConversionHotkey`, on the keystrokes the engine sees, which the platform never swallows; the key it watches and
  the double-tap interval are engine settings (`EngineSettings.ManualConversionKey`, `DoubleTapInterval`).
- **Pause** as the manual conversion hotkey (amends ADR-0014) is a single press: the chord `Pause` with no modifier,
  swallowed, reported as `HotkeyPressed(ManualConversion)` at its release. It neither resets the buffer nor reaches the
  window.
- **Swallow while a condition holds** (the phase-2 seam, ADR-0019): a binding may carry a `HotkeyCondition`, a flag set
  from any thread; the chord is swallowed and reported only while it is active.
- **Raw key capture** (Platform.Windows only, for the hotkey editor and the onboarding's Right Ctrl check): while a
  capture is open, every physical key-down and its release are swallowed and handed to the capture with the modifiers
  held at the time, and no hotkey fires; a key pressed before the capture opened is released as usual. A capture ends
  when it is disposed, or by itself after 30 s, so that a host that forgets it cannot keep the keyboard.
- **Conflict check:** `RegisterHotKey` for the chord and `UnregisterHotKey` at once tells whether another application
  registered it; our own chords are not registered, so the editor checks them against each other (094).

## Consequences
- Every hotkey reaches the engine in its place among the keys; the race of an out-of-band command is gone for hotkeys
  (the tray's commands remain commands).
- Core gains one input event and two engine settings; the fake platform reports `HotkeyPressed` from a script step.
- A chord pressed while the gate holds keys is not held: its event comes at its release, after the held keys were
  reported to the engine, as the keys themselves were; its mask key is held and replayed in its place.
- Double Right Ctrl keeps working without any platform assignment; the platform needs no knowledge of the double-tap
  timing.
