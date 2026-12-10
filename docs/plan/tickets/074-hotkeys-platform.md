# 074 — Hotkeys and swallowing [win]

| Field | Value |
|---|---|
| Milestone | M6 — Full Platform.Windows |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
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
- [ ] `RequiresDesktop`: an assigned chord is swallowed (not seen by the test window) and an event is emitted; unassigned → reaches the window.
- [ ] Double Right Ctrl → event emitted and both Ctrl presses reach the window.
- [ ] Backspace swallowed only while undo is pending, exactly once.
- [ ] Conflict helper reports a chord already registered by a test process.
- [ ] Raw capture reports whether a Right Ctrl key event was seen.

## Test plan
`RequiresDesktop` integration tests.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#074`
- [ ] Report: what was done, test counts, deferred items, open questions
