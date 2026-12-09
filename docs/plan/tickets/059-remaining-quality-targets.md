# 059 — The remaining quality targets of the gate split [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | M |
| Status | Todo |
| Blocked by | 056 |
| Blocks | 054 |

## Goal
Meet the ADR-0023 targets that 052, 055 and 056 left open on the gate split, or show by measurement that one cannot be
met without converting text the user did not want changed, and propose an ADR for it. Opened on 2026-12-08 at the
user's request after ticket 056.

## Scope
**In**
- **From 056 (2026-12-08):** at the thresholds of 056 (`charModel` 0.5, `contextPrior` 4, `act` 11, `margin` 4.5;
  `pair` 11.25 / 5) the gate split misses, per 10k words:
  - recall uk→ru 75.96 % and ru→uk 86.04 % (target ≥ 90 %): most misses are `NoAction.InsufficientEvidence`
    (uk→ru 5,752, ru→uk 9,071 in the engine counters of the `normal.verified` run);
  - wrong-language en→uk 1.29 (31 of 241k words; target ≤ 1). The calibration split meets it (21 of a cap of 24.13), so
    the gate split misses it on held-out text;
  - FP of the stricter sets (`normal.unverified`, `strict.*`) in uk 0.41 (10 FP; target ≤ 0.33 = 1/30,000).
- **From 057 (2026-12-09):** 4 of those 10 uk FP came from the fake platform (a user's switch during a hold took effect at
  once); fixed, the thresholds unchanged: FP of the stricter sets in uk 0.25 (6 FP), **met**. The other targets above are
  unchanged.
- **Diagnose first, with the engine's own decisions:** a diagnostic listing of the tokens behind each miss (direction,
  reason, the two best texts with their terms) from the public evaluation corpora, kept out of the repository and out of
  the app (ADR-0011). 056's offline estimate (word lists only, not the engine) puts most of the en→uk wrong conversions on
  Ukrainian dative or locative forms in `-і` whose Russian twin in `-ы` is a genitive or plural form, more frequent by
  nature, four or more classes higher (`годі` → `годы`, `стороні` → `стороны`, `біла` → `была`, `силі` → `силы`), and on
  rare uk forms still without a count (`дредноуті`, `торпедоносці`). Confirm or refute it for each target.
- **Then propose remedies, measured, never by guess:** for example, how a ru/uk text pair that differs only in letters
  one alphabet has and the other lacks (`і`/`ы`, `ї`/`ъ`, `є`/`э`) is decided at session start and with a context
  history; another context signal; lexicon gaps (`гонці` is no form of the uk Hunspell dictionary). A change to a
  recorded decision (ADR-0005, ADR-0007, ADR-0026, ADR-0036) needs an ADR accepted by the user before the code.
- Re-run `eval calibrate` and the gate split for every set; commit the new thresholds if they change.
- If a target is unreachable on the governing principle, stop and report the numbers and options (an ADR on the
  target itself is the user's decision; targets are never loosened by a code change, CLAUDE.md).

**Out:** the CI gate itself (054); the perf baseline (054); spelling variants (058).

## References
ARCHITECTURE §1.1, §5.4 steps 6–8, §11.1; ADR-0005, ADR-0007, ADR-0023, ADR-0026, ADR-0036, ADR-0037; RISKS R10.

## Projects and interfaces
`tools/EvalHarness`, `src/LangSwitcher.Core` (`DecisionPolicy`, `ScoredToken`), `data/thresholds/thresholds.json`,
`tests/golden`.

## Acceptance criteria
- [ ] Each open target's misses explained from the engine's decisions (kinds and counts).
- [ ] Every target met on the gate split, or an ADR proposed for the ones that cannot be, with the measurements.
- [ ] Calibration re-run; gate-split metrics per set and direction reported against ADR-0023's targets.

## Test plan
Unit and golden cases for any rule; EvalHarness calibration and gate runs; harness tests for any diagnostic output.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: run on the gate split
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §11.1, RISKS R10, `docs/eval/CALIBRATION.md`, ticket 054, ticket status, ROADMAP board); commit message references `#059`
- [ ] Report: metrics per set and direction, test counts, deferred items, open questions
