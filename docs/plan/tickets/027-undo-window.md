# 027 — Undo window [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 026 |
| Blocks | 032, 060, 074 |

## Goal
Backspace right after an automatic correction undoes it, exactly as ADR-0025 defines, and teaches an exception.

## Scope
**In**
- Open the undo window only after an automatic correction whose boundary was Space; publish "undo pending" via `SetArming`.
- `UndoRequested` within 3 s → plan restoring as-typed text + Space; restore the previous layout; add an exception (K with Shift/Caps ignored, from → to, source `undo`) through `IUserStore`.
- Close on any non-modifier key other than Backspace, any buffer reset trigger, or the 3 s timeout; modifier-only presses do not close it.
- No undo window after Enter or Tab.

- **From 013:** inject the undo plan under the `UndoRequested` epoch: once it reached the target it takes the place of the Backspace, so no opening replays that Backspace, the watchdog's included (`InputGateTests.Inject_UnderAnUndoRequest_ReplacesTheBackspace`).
- **From 014:** until this ticket the engine never publishes undo pending, and an `UndoRequested` is released with its Backspace while the buffer takes a key back (`EngineTests.AnUndoRequestTheEngineDidNotAskFor_IsReleasedWithItsBackspace`); the undo replaces that.
- **From 020:** on the fake platform, `SetArming(new GateArming(…, IsUndoPending: true))` makes the fake gate hold the next Backspace as `UndoRequested` (any other non-modifier key ends undo pending); `KeystrokeScript.Wait(3000)` lets the window run out on fake time.
- **From 021:** without an undo window, an `UndoRequested` released with its Backspace is a Backspace to the buffer: it takes a key of the token back, or, with the token empty (just after a correction's Space, say), it deletes text the buffer never saw, so the next token is incomplete and the previous token dropped. The undo restores the as-typed text and its Space instead: decide here what the buffer holds afterwards.
- **From 023:** the policy matches exceptions on the candidate's core keys (`IUserStore.HasException(core keys, from, to)`; the store ignores Shift and Caps Lock), so that `ghbdtn`, `Ghbdtn` and `ghbdtn/` share one exception: add the exception for the core keys of the candidate the correction converted to, from the current layout's language to its language. `Decision.Convert` does not carry them yet: the journal entry needs the token's keys and that candidate's core. A text candidate can have layouts of two languages (`так`: ru and uk, the layout not switched): decide which directions its undo forbids. The engine takes the `IUserStore` (the constructors' sixth argument).
- **From 025:** the correction undone left its target language in the context history of its focus (ADR-0026 names what is recorded, not what undo does), so later ties there lean its way. Decide here, and ask the user, whether undo takes that label out or replaces it with the source language; `ContextHistories` (Core) has no way to take a label out yet.
- **From 026:** the engine publishes gate arming from `Engine.PublishArming` (from each focus snapshot, on change) with undo pending always false: an applied correction must now also publish undo pending, and a following key must end it. The correction journal (`Engine.Journal`, `CorrectionJournalEntry`) holds the as-typed text, the text, the boundary, the source and target layouts and whether the switch was confirmed, but no keys: undo needs what to delete (the plan's text and boundary, ADR-0025/0028) and records itself in the journal as an undo. Only an applied correction is journalled; after `Partial` the buffer forgot its previous token (`TokenBuffer.ForgetPrevious`), so no undo or retroactive step may reach it.

**Out:** platform-side Backspace swallowing (012/074); persistence (060).

## References
ARCHITECTURE §5.6; ADR-0014, ADR-0025; CONTEXT: undo, undo window, exception.

## Projects and interfaces
`Core` (undo state machine), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [ ] `ghbdtn␣` corrected, then Backspace within 3 s → surface `ghbdtn␣`, previous layout restored, exception recorded.
- [ ] Afterwards `ghbdtn␣` and `Ghbdtn␣` are not converted (exception honoured); en→uk is unaffected.
- [ ] Backspace after 3 s of fake time → ordinary Backspace (no undo, no exception).
- [ ] Shift pressed and released before Backspace → still undo; a letter key before Backspace → no undo.
- [ ] Correction with an Enter or Tab boundary → no undo window ("undo pending" never published).

## Test plan
Replayed streams with fake time on the fake platform; golden pairs above.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#027`
- [ ] Report: what was done, test counts, deferred items, open questions
