# 130 — Typo recall is a gate again [cloud]

| Field | Value |
|---|---|
| Milestone | M9 — Typo correction |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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
- [x] `eval gate` fails under 60 % in any language and names it; the gate passes on `master`.

## Test plan
`EvalHarness.Tests` for the check; the gate run in CI.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#130`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-26)
- **The check:** `QualityGate.MinTypoRecallPercent` (60): the row `Typo recall %` of each language on the corpora is a gate, for both gated sets (`normal.verified`, `pair`). Checked on the counts, not the rounded rate; a language
  with no correctable typo token fails, as nothing was measured. Combined recall, typo hints and real typos stay reported; the authored sets have no recall check. The limit is ADR-0035's, so no new ADR.
- **`eval gate` on the real packs,** gate split, the same for both sets, passed:

  | | Corrected / correctable | Typo recall | Tokens above the limit |
  |---|---|---|---|
  | en | 12,794 / 21,000 | 60.92 % | 194 |
  | ru | 21,481 / 32,323 | 66.46 % | 2,087 |
  | uk | 19,160 / 28,610 | 66.97 % | 1,994 |

- **Tests first:** five failed before the check (three languages just below 60 %, nothing correctable, the rows' gated flag). `LowTypoRecall_AndManyHints_AreReported_NotFailed` held ADR-0041's interim rule for typo recall, which this
  ticket ends: it is now `LowCombinedRecall_AndManyHints_AreReported_NotFailed`, and the fixture's default typo recall went from 10 to 70 %.
- **Linux:** 4,707 tests in 8 projects, none failed or skipped (4,703 before).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): pure functions on JSON text; no thread, clock or session state: no check applies. **Repeated runs** (§2): `QualityGateTests` (30 tests) 10 of 10, beside LangPackBuilder.Tests.
- **Known limit:** English has 194 tokens to spare of 21,000. A change of the en pack, the corpora or the typo sets may fail the gate and need a new calibration.
- **CI:** [run 51934563394](https://github.com/AlexLikholay/lang-switcher/actions/runs/51934563394) (push) on `287ed04`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate); on `windows-latest` 5,840 tests in 11 projects,
  on `ubuntu-latest` 4,707 in 8, none failed or skipped. The commits after it change docs only.
