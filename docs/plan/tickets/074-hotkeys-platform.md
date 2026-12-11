# 074 — Hotkeys and swallowing [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 012, 027, 028 |
| Blocks | 090, 094 |

## Goal
Platform support for all hotkeys of ADR-0014: assigned chords are swallowed, double Right Ctrl passes through, the undo Backspace is swallowed only while pending, and the UI can capture raw keys.

## Scope
**In**
- Configurable swallowed chords (convert selection, pause, add last word) set through the keyboard-source port; unassigned chords pass through.
- Double Right Ctrl and the alternatives (double Right Shift, Pause) detected from the event stream; Ctrl/Shift never swallowed.
- Undo-pending Backspace swallow (012) wired to `UndoRequested`.
- Raw key-capture mode (for the onboarding Right Ctrl check and the hotkey editor).
- Conflict helper: tries `RegisterHotKey` for a chord to detect system/app conflicts.
- Generic "swallow while condition" API (phase-2 seam: accept hotkey only while a suggestion is visible).

- **From 012:** the hook thread's handler can swallow a key (`HookAction.Swallow`). The undo-pending Backspace is already held exactly once by the gate and reported as `UndoRequested` (012, `WindowsInputGateTests.UndoPending_SwallowsExactlyOneBackspace`); undo pending ends with any other non-modifier key, Ctrl+Backspace included.
- **From 013:** the injector refuses (`NotInserted`) while Windows has Ctrl, Alt or Win down, with or without a held gate, since its Backspaces would become shortcuts: a manual conversion is injected once the hotkey's keys are up (double Right Ctrl ends with a release); a chord such as Ctrl+Shift+K must be released first.
- **From 027:** the engine publishes `GateArming.IsUndoPending` while its undo window is open: from just before the opening of a correction whose boundary was Space until any non-modifier key-down, a buffer reset trigger, a focus change, 3 s on the engine's `TimeProvider`, or the undo itself. It injects the undo plan under the `UndoRequested` epoch and opens with `ReplayClosingKey: false` (for the restored layout if the switch was confirmed); an `UndoRequested` with no window open (the gate held it before the engine's publication that ended undo pending) is released with its Backspace. The tracer host now undoes too, in the allowlisted windows (`AllowlistedInjector` refuses the plan elsewhere: `NotInserted`, the Backspace released).
- **From 028:** Core detects double Right Ctrl itself from the keys it sees (`ManualConversionHotkey`, interval 300 ms as a parameter): two taps of Right Ctrl alone, each held at most the interval, the second pressed at most the interval after the first release, nothing else between; it converts on the second release with `heldGate: null`. Right Ctrl must keep reaching the engine as key-down/up `KeystrokeEvent`s with timestamps and must not be swallowed; AltGr's synthetic Left Ctrl is folded into AltGr already (ticket 011). Alternatives (double Right Shift, Pause) and assignment need a seam for which key the detector watches.

- **From 029:** the "convert selection" chord's event is `Engine.ConvertSelection()` (any thread). Its keys must be swallowed and not reported to the engine as `KeystrokeEvent`s: a non-modifier key-down ends the selection's conversion cycle (in Core.Tests, `SelectionConversionTests.CommandOnF12` stands in). Its modifiers must be up before the plan is injected, or the injector refuses it (013): send the event once the chord's keys are up.
- **From 072:** the clipboard bridge sends Ctrl+Insert and refuses (no copy, `ClipboardDiagnostic.ModifierDown`) while Windows has Ctrl, Alt, Shift or Win down: call `Engine.ConvertSelection()` once every key of the chord is up, as the injector needs too.

- **From ADR-0035 (2026-12-08):** one more configurable swallowed chord, *accept typo fix* (unassigned by default),
  for `Engine.AcceptTypoFix()` (085); like "convert selection", sent once its keys are up.

**Out:** editor UI (094); onboarding UI (097).

## References
ARCHITECTURE §5.6, §12; ADR-0014, ADR-0019, ADR-0025.

## Projects and interfaces
`Platform.Windows` (keyboard source extensions), `Platform.Windows.Tests`.

## Acceptance criteria
- [x] `RequiresDesktop`: an assigned chord is swallowed (not seen by the test window) and an event is emitted; unassigned → reaches the window.
- [x] Double Right Ctrl → event emitted and both Ctrl presses reach the window.
- [x] Backspace swallowed only while undo is pending, exactly once.
- [x] Conflict helper reports a chord already registered by a test process.
- [x] Raw capture reports whether a Right Ctrl key event was seen.

## Test plan
`RequiresDesktop` integration tests.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board); commit message references `#074`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-11)
- **Decisions (user, 2026-12-11)**, asked before the tests were written, recorded as ADR-0040 (amends ADR-0014 and
  ADR-0021): the ticket had the platform detect double Right Ctrl, which Core already detects (028), and the notes of
  029/072/ADR-0035 had the App call engine commands, which can overtake keys still queued.
  - *Hotkeys travel in the input event stream:* a new input event `HotkeyPressed(Hotkey)`, reported once the chord's
    keys are up, in order with the keys; Core acts on it (a small Core change). Double taps stay Core's, of a key and an
    interval that are engine settings.
  - *Pause* as the manual conversion hotkey is a single press, swallowed.
  - *The key capture swallows everything,* with a 30 s safety limit.
- **Read from the docs, not decided anew:** chords are assigned through the port (`IKeyboardSource.SetHotkeys`, as the
  ticket said); a chord's key is its scan code (the settings name keys, 090/094 translate); exactly the chord's modifiers
  fire it, AltGr is no Ctrl+Alt; a swallowed chord leaves the printable-key count and undo pending as they were, since it
  changes no text; the conflict check registers with `RegisterHotKey` and unregisters at once.
- **Design:**
  - Abstractions: `Hotkey`, `KeyChord` (Ctrl/Alt/Shift/Win and a key that is no modifier), `HotkeyCondition` (the
    phase-2 seam), `HotkeyBinding`, `HotkeyPressed`, `IKeyboardSource.SetHotkeys`.
  - Core: `Engine.OnHotkeyAsync` (manual conversion, convert selection, pause/resume toggle, add last word; accept typo
    fix waits for 085); `ManualConversionHotkey(key, interval)`; `EngineSettings.ManualConversionKey` (Right Ctrl by
    default, Right Shift, null) and `DoubleTapInterval` (300 ms), checked by the engine's constructor.
  - Fake: `FakeKeyboardSource.SetHotkeys`/`Hotkeys`; `KeystrokeScript.PressHotkey(hotkey)` reports `HotkeyPressed`
    for an assigned, active chord (and throws otherwise).
  - Platform.Windows: `InputGate` swallows a chord's key (and its repeat and release), reports the hotkey once no chord
    key is down and Windows has none of Ctrl/Alt/Shift/Win down, sends the *mask key* (virtual key `E8`) while the chord's
    Ctrl, Alt or Win is down (posted after the callback, or held in its place while the gate holds keys), and runs the
    *key capture* (`KeyCapture`, `WindowsKeyboardSource.Capture()`, its modifiers modelled as their presses are
    swallowed: Windows' key state plus the modifiers whose press it swallowed; AltGr's Left Ctrl swallowed with its Right
    Alt); `HotkeyRegistration.Check` → `HotkeyAvailability`
    (`Free`, `Taken`, `Unavailable`; Pause by its own virtual key, as its scan code maps to Num Lock).
- **Tests:** Core.Tests 1274 (+35: `HotkeyTests` 15, `KeyChordTests` 17, `ManualConversionHotkeyTests` +3);
  Platform.Fake.Tests 695 (+4); Platform.Windows.Tests 638 (+30: `InputGateHotkeyTests` 22, `HotkeyRegistrationTests` 4,
  `WindowsHotkeyTests` 4 `RequiresDesktop`); E2E.Tests 16 (+2: double Right Ctrl and the Pause chord convert `ghbdtn`
  through the tracer). The undo Backspace criterion was met by 012 (`WindowsInputGateTests.UndoPending_SwallowsExactlyOneBackspace`,
  `InputGateTests.UndoPending_*`); `InputGateHotkeyTests.AChord_LeavesUndoPending` adds that a chord does not end it.
  Solution: 3528 tests on Windows, none skipped.
- **Checked:** 8 mutations, each failing the tests meant for it, then reverted (no AltGr guard, no mask key, the hotkey
  reported before the modifiers are up, the capture swallowing the release of a key pressed before it, the condition
  ignored, the capture's modifiers not modelled, Pause never resuming, Pause-as-manual-conversion ignored).
- **Known limitations** (documented, not tracked as risks): the mask key is posted right after the chord key's callback,
  so a modifier released within the same `SendInput` batch (no human does) comes before it; a capture's key still down
  when it ends has its release swallowed, so the window never sees that key (its press was swallowed too).
- **CI:** [run 48885191424](https://github.com/AlexLikholay/lang-switcher/actions/runs/48885191424) (push) on `bb1a4ae`: every job green
  (Windows 3.0 min, Linux 2.4 min, the five quality gates and the perf gate); on `windows-latest` 3528 tests, none
  failed or skipped, the `RequiresDesktop` ones included (the chord, mask key, Pause and capture tests and the E2E
  double Right Ctrl and Pause conversions); on `ubuntu-latest` 2807.
- **Open for later tickets** (also noted in those tickets): 085 (`Hotkey.AcceptTypoFix` does nothing until the command
  exists), 090 (`SetHotkeys` from the settings, the engine settings for the double tap), 094 (capture, conflict check,
  translation of scan codes), 097 (the Right Ctrl check by capture).
- **Open questions:** none.
