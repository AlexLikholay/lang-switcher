# 129 — The timing of the keys as a sign of a slip [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | M |
| Status | In progress |
| Blocked by | 117 |
| Blocks | – |

## Goal
More slips of a fast hand are corrected in the mode `auto` (idea 3 of ticket 117), with no more wrong fixes.

## Found (ticket 117, 2026-12-26)
- `Keystroke.TimestampMs` is there already. Two letters swapped within a few tens of ms, or a neighbouring key hit almost with the right one, is a slip; a slow, even word is not.
- *Upper bound:* were every slip (a swap, a neighbouring or doubled letter) known for sure and given 5 more points of Evidence and Margin, synthetic typo recall would rise from 62 to 80 % (en), 63 to 78 (ru), 65 to 79 (uk).
- No corpus has times, so nothing measured says how well the times tell a slip.

## Proposed design of the measurement (2026-12-26, waits for the user's acceptance)
**Data.** KeyRecs (Zenodo 7886743, CC BY 4.0): 99 people on desktop keyboards copying known English texts, with the time of every key, mistakes and Backspaces included.
Used for evaluation only, pinned by SHA-256, never shipped. Left out: Aalto's 136M Keystrokes (research and non-commercial use only, ADR-0018); KDUA-Mobile (Ukrainian, CC BY 4.0, but phones).
No desktop set in Russian or Ukrainian was found, so that the times carry over to them is an assumption: they come from the hand, not the language.

**First look** (throwaway script, no engine; words of 5 letters or more). Slips the typist corrected, against the same measure in words typed right; an interval is relative to the median of its own word:

| Slip | Slips | Mean evidence, log2 | What the times show |
|---|---|---|---|
| Extra neighbouring letter | 136 | 3.4 | 43 % within 20 ms of its neighbour, against 0.04 % of neighbouring pairs typed right |
| Doubled letter | 53 | 1.3 | few, spread both ways |
| Swap | 115 | 0.5 | a little faster; within 20 ms only 3 % |
| Letter left out | 155 | 0.5 | a longer gap |
| Extra distant letter | 116 | 0.5 | a little faster |
| Wrong neighbouring letter | 193 | 0.3 | almost nothing |
| Wrong distant letter | 102 | 0.0 | nothing |

Slips left in the text agree but are few (43 extra neighbouring letters, 18 swaps). So the ticket's idea holds for one kind only: two neighbouring keys pressed almost together.

**Steps**
1. One sign is measured: an extra letter whose key neighbours one beside it, both pressed within T ms. T and the bonus are chosen on half of the people and checked on the other half, with times rounded to the 16 ms steps Windows may give.
2. The typo tokens of both splits get times drawn from KeyRecs for their kind of edit, clean tokens those of words typed right; the decisions are replayed with the bonus (as ticket 117 did). The calibration split chooses, the gate split is read after.
3. **It pays** if synthetic typo recall rises by 1 point or more in every language, with no more clean corrections or wrong fixes than today. Then the ADR, accepted by the user, and the term. Otherwise the numbers are recorded here and no code changes.

**Expected:** about 1 to 2 points of synthetic typo recall (a rough estimate from the shares above), not the 14 to 18 of the upper bound.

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
