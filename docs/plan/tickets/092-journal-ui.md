# 092 — Correction journal window [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
| Blocked by | 091 |
| Blocks | 104 |

## Goal
Show the last 20 corrections with **Undo** and **Never like this** (ARCHITECTURE §10).

## Scope
**In**
- Window listing the in-memory journal (as-typed → result, language direction, time); nothing is persisted.
- **Never like this** → exception (source `manual`) via the engine.
- **Undo** from the journal — **needs a decision before this ticket starts** (see Open question).

**Out:** tray (091).

## Open question (blocking)
ARCHITECTURE §10 offers **Undo** in the journal, but by the time the user opens the journal the caret has usually moved, so re-typing could damage text. Proposal for the user to confirm or change: offer **Undo** only when UIA verification confirms the corrected text is still immediately before the caret in the same focus context; otherwise disable it and offer only **Never like this**. If the decision changes ADR-0014's behaviour, record it in a new ADR.

## References
ARCHITECTURE §10; ADR-0008, ADR-0011, ADR-0014.

## Projects and interfaces
`App` (journal view), `App.Tests`.

## Acceptance criteria
- [ ] Shows exactly the engine's last 20 corrections, newest first.
- [ ] **Never like this** creates an exception; the same key sequence is not converted afterwards (E2E).
- [ ] **Undo** behaves per the decided rule (test for both the allowed and the disabled case).
- [ ] Closing the window releases it (memory check).
- [ ] All strings localised (en/ru/uk).

## Test plan
`App.Tests` view-model tests; `RequiresDesktop` E2E for "Never like this" and Undo.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ADR if needed, ticket status, ROADMAP board); commit message references `#092`
- [ ] Report: what was done, test counts, deferred items, open questions
