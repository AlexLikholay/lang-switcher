# 129 — The timing of the keys as a sign of a slip [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 117 |
| Blocks | – |

## Goal
More slips of a fast hand are corrected in the mode `auto` (idea 3 of ticket 117), with no more wrong fixes.

## Found (ticket 117, 2026-12-26)
- `Keystroke.TimestampMs` is there already. Two letters swapped within a few tens of ms, or a neighbouring key hit almost with the right one, is a slip; a slow, even word is not.
- *Upper bound:* were every slip (a swap, a neighbouring or doubled letter) known for sure and given 5 more points of Evidence and Margin, synthetic typo recall would rise from 62 to 80 % (en), 63 to 78 (ru), 65 to 79 (uk).
- No corpus has times, so nothing measured says how well the times tell a slip.

## Scope
**In**
- First a design for measuring it, accepted by the user: a data set of key times with a licence the project may use (ADR-0018), or content-free statistics the user agrees to collect on their own machine.
- Only if it pays: an ADR (amends ADR-0074) with the term. The times may support a fix the text already allows, never be the only reason. Only this token's times in memory, nothing stored (ADR-0011, ADR-0027).

**Out:** the times of any key outside the token; a model per user.

## References
ADR-0011, 0018, 0027, 0035, 0074; ARCHITECTURE §5.7; ticket 117.

## Projects and interfaces
`Core` (`TypoEditTerm`, `ScoredTypo`), `EvalHarness`.

## Acceptance criteria
- [ ] The design of the measurement, accepted by the user, and its result.
- [ ] The ADR and the term, or the notes say with numbers why not.

## Test plan
Core tests on scripted times; the calibration and the gate split.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#129`
- [ ] Report: what was done, test counts, deferred items, open questions
