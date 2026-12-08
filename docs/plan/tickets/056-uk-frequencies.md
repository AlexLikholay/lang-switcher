# 056 — Ukrainian frequency data [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 052 |
| Blocks | 054 |

## Goal
Give Ukrainian word forms frequency classes that weigh them fairly against their Russian twins, so that a Ukrainian word typed in the wrong layout is not converted to the Russian word of the same keys (`гонці` → `гонцы`, `новій` → `новый`, `сестрі` → `сестры`).

## Scope
**In**
- A frequency source for uk without NC/ND terms (licence policy of ticket 043), pinned like the others; the evaluation corpora are not one (ADR-0023: no evaluation corpus as a frequency source, and the frequency source never as an evaluation corpus).
- Or a change of the join (`RelativeFrequencyJoin`, ticket 045) if the data cannot be had: measured, never by guess.
- Rebuild the packs (CI's `language-packs`, `docs/packs/README.md`), re-run `eval calibrate` and the gate split for every set; commit the new thresholds.
- **From 052:** the uk pack has a count for about 4 % of its forms (uk OpenSubtitles list: 5.2M tokens, much of it Russian); ru frequent forms are in classes 19–22, so a Russian twin of a Ukrainian word wins by a wide Margin. On the calibration split at the calibrated thresholds, wrong-language en→uk 24 and en→ru 24 (caps 24 and 28), mostly such twins; on the gate split en→uk 1.41 per 10k (target ≤ 1) and recall en→uk 88.7 % (target ≥ 90 %).

- **From 055 (2026-12-08):** ADR-0036 is in (a word of another enabled language stays as typed) and the thresholds are
  recalibrated (`charModel` 1.5, `act` 12.5, `pair` 12.75, `margin` 9.25). On the gate split: recall uk→ru 72.9 %,
  ru→uk 79.2 %, en→uk 89.6 %; wrong-language en→uk 1.62 per 10k (the binding constraint of the calibration now:
  24 of a cap of 24.13 on the calibration split), uk→ru 0, ru→uk 0.08; FP of the stricter sets uk 0.45 per 10k. What
  is left is this ticket's case: Ukrainian forms whose Russian twin has a far higher class.

**Out:** the same-script word rule (055).

## References
ARCHITECTURE §7.2, §7.3; ADR-0012, ADR-0018, ADR-0023; RISKS R10, R14.

## Projects and interfaces
`data/sources/uk.json`, `tools/LangPackBuilder`, `docs/packs/README.md`, `data/thresholds/thresholds.json`.

## Acceptance criteria
- [ ] The uk source pinned, licence policy green; the share of uk forms with a count reported before and after.
- [ ] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets.

## Test plan
Builder tests for any adapter change; pack report; EvalHarness calibration and gate runs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: run on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §7.2, RISKS R10, `docs/packs/README.md`, ticket status, ROADMAP board); commit message references `#056`
- [ ] Report: coverage, metrics per set and direction, test counts, deferred items, open questions
