# 012 — Input gate: arming, hold, replay, watchdog [win]

| Field | Value |
|---|---|
| Milestone | M1 — Tracer bullet & technical spikes |
| Environment | `windows-local` |
| Size | M |
| Status | Todo |
| Blocked by | 011 |
| Blocks | 015, 074, 075 |

## Goal
Hold-and-replay at hook level (ADR-0008) with gate arming and an epoch (ADR-0021), so that a correction can never interleave with the user's typing and a stuck engine can never eat keys.

## Scope
**In**
- `SetArming(armed, undoPending)`; hook-side printable-key counter that mirrors the buffer reset rules (spec table written in this ticket, reused by 021).
- Armed boundary with ≥ 3 printable keys: swallow its key-down (and matching key-up), close the gate, queue later physical keys (incl. auto-repeat).
- `OpenGate(release)`: replay the closing key first if `release.ReplayClosingKey`, then the queued keys as scan codes (`KEYEVENTF_SCANCODE`) with the replay marker; bump the epoch; a stale epoch does nothing (contract of 004).
- Gate watchdog: not reopened within 150 ms → replay held keys unchanged (boundary first), bump the epoch, emit a `GateForceOpened` event.
- Undo pending: swallow the next Backspace and emit `UndoRequested`. Per the 004 contract the Backspace closes the gate like a boundary (`UndoRequested` carries its epoch), so keys typed during the undo are queued.
- **From 011:** the classifier takes the modifiers from Windows' key state, which never sees a swallowed key. Keys queued while the gate is closed need modifiers from the state at closing plus the queued modifier keys (Shift, Ctrl, Alt, AltGr, Win, Caps Lock). AltGr's synthetic Left Ctrl (scan code `0x21D`) belongs to its Right Alt: hold and drop it with it, since replaying Right Alt makes Windows send a new one.

**Out:** decisions (014/026), injection (013), hotkey swallowing (074).

## References
ARCHITECTURE §4.1, §5, §5.1; ADR-0004, ADR-0008, ADR-0016, ADR-0021; CONTEXT: input gate, gate arming.

## Projects and interfaces
`Platform.Windows` (`IKeyboardSource.SetArming`, `OpenGate`), `Platform.Windows.Tests`.

## Acceptance criteria
- [ ] Unarmed, or armed with < 3 printable keys: the boundary reaches the test window untouched and is not injected (checked with a second LL hook).
- [ ] Armed: the boundary is held until `OpenGate`; keys typed during the hold appear after the boundary, in order.
- [ ] No stuck keys after replay (`GetAsyncKeyState` of all held keys is up).
- [ ] Watchdog: without `OpenGate`, held keys are replayed unchanged after 150 ms (±20 ms), the epoch increments, `GateForceOpened` is emitted.
- [ ] Replayed keys carry the replay marker and are not re-emitted as `Keystroke`s.
- [ ] Counter state machine passes the shared spec table (resets, Backspace pops, modifier-only presses ignored).
- [ ] Undo pending swallows exactly one Backspace.

## Test plan
Unit tests for the counter state machine; `RequiresDesktop` integration tests with a test window (fast typing during hold, auto-repeat, watchdog). No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#012`
- [ ] Report: what was done, test counts, deferred items, open questions
