# 131 — A Space missed, doubled or typed one key early [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 117 |
| Blocks | – |

## Goal
Measure, then decide, whether the engine may put a Space right (`приве ткак` → `привет как`, `вобщемто`).

## Found (ticket 117, 2026-12-26)
- Among the corrections of the real-typo sources, 10 % in ru, 6 % in uk and 1 % in en differ in Spaces alone.
- The others out of reach today, share en / ru / uk: two edits in words of 8 letters or more 10 / 3 / 2 %, 4-letter words 2 / 2 / 1 %. A wrong first letter is 1 and 3 % in en and ru; the 40 % of uk
  are not looked into: most may be grammar (`у`/`в`), not typos.
- 4-letter words at ticket 117's sets change 15 more English words of clean text, over the limit alone.

## Scope
**In:** a measurement on the calibration split, synthetic and real, of one kind at a time; an ADR, accepted by the user, with the one that pays, or the numbers why none does.
**Out:** words of fewer than 5 letters.

## References
ADR-0035, 0045, 0072, 0074; ARCHITECTURE §5.7; tickets 116, 117.

## Projects and interfaces
`EvalHarness`, `Core` (`DecisionPolicy`, `TokenBuffer`).

## Acceptance criteria
- [ ] The measurement, and the decision of the user.

## Test plan
EvalHarness on both splits; Core tests if something is built.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#131`
- [ ] Report: what was done, test counts, deferred items, open questions
