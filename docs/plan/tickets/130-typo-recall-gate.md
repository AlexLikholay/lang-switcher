# 130 — Typo recall is a gate again [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 117 |
| Blocks | – |

## Goal
CI fails where typo recall of `typo.auto.verified` falls under ADR-0035's 60 % in a language.

## Found (ticket 117, 2026-12-26)
ADR-0041 reports typo recall until the gate split meets the target, and then a ticket makes it a gate. Since ticket 117 it does: en 60.9, ru 66.5, uk 67.0 %. English has less than a point to spare.

## Scope
**In:** the check in `QualityGate`, per language, on the corpora; an ADR if the user wants another limit than 60 %.
**Out:** combined recall and real typos, which stay reported.

## References
ADR-0035, 0041, 0074; ARCHITECTURE §11.1; tickets 084, 117.

## Projects and interfaces
`EvalHarness` (`QualityGate`), its tests.

## Acceptance criteria
- [ ] `eval gate` fails under 60 % in any language and names it; the gate passes on `master`.

## Test plan
`EvalHarness.Tests` for the check; the gate run in CI.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#130`
- [ ] Report: what was done, test counts, deferred items, open questions
