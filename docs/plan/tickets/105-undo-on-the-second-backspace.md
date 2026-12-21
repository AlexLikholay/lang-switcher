# 105 — Undo on the second Backspace [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 027, 033, 034 |
| Blocks | 106, 104 |

## Goal
At the end of a sentence the user deletes the Space a correction left, to type a full stop, and today that Backspace
undoes the correction (ADR-0025). The user's decision of 2026-12-21: inside the undo window the **first** Backspace only
deletes the Space, as it would without the app; the **second** Backspace undoes the correction. This is the undo rule for
every automatic correction.

## Scope
**In**
- A new ADR amending ADR-0025, written first and accepted by the user. Questions it must answer, to ask the user where
  the decision above does not settle them:
  - does the 3 s count from the correction or start again with the first Backspace;
  - what the undo types once the Space is gone (the as-typed text without its Space is proposed);
  - a key other than Backspace after the first one closes the window (proposed: yes, so `привет` Backspace `.` gives
    `привет.`).
- Core: the undo window has two steps; the hook holds a Backspace only at the second step (gate arming's undo pending,
  ADR-0021, CONTEXT).
- Every kind of automatic correction: layout, typo, combined, retroactive pair (both words restored). The rule of undos
  and the deletion rule (ADR-0043) keep counting what they count today.

**Out:** the window's length as a setting (106); undo from the journal (ADR-0028, unchanged); Enter and Tab, which open
no undo window.

## References
ADR-0021, 0025, 0028, 0043; ARCHITECTURE §5.5, §5.6; CONTEXT: undo window, undo, gate arming.

## Projects and interfaces
`Core` (undo window, `Engine`), `Platform.Abstractions` only if undo pending must tell the two steps apart (no Windows
types), `Platform.Fake`, golden suite; existing undo tests change their expectations under the new ADR only.

## Acceptance criteria
- [ ] The ADR, accepted by the user.
- [ ] `ghbdtn␣` → `привет␣`, Backspace → `привет`, `.` → `привет.` (golden).
- [ ] `ghbdtn␣` → `привет␣`, Backspace, Backspace → the as-typed text, the layout back, exceptions as ADR-0043 has
      them (golden).
- [ ] The same for a typo, a combined and a pair correction.
- [ ] The window closes after its timeout between the two Backspaces; the second is then an ordinary Backspace.
- [ ] Every older undo test changed only as the ADR says, each named in the notes.

## Test plan
Core tests and golden streams on the fake platform; an E2E test on Windows lands with 106.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#105`
- [ ] Report: what was done, test counts, deferred items, open questions
