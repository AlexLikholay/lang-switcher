# ADR-0039: The perf gate measures its reference in the same job

Status: Accepted · 2026-12-09 (ticket 054; chosen by the user on the runner measurements below) · Amends ADR-0023 (performance gate); ARCHITECTURE §11.1

## Context
ADR-0023 measures a relative regression (> 20 %) against a committed `data/perf/baseline.json`, the median of N rounds of
one CI run on the runner class `github-ubuntu-latest` (ticket 053). Ticket 054, before making that comparison a gate,
compared the `perf` artifacts of 12 CI runs of 2026-12-09 (runs 48336655395 … 48368448369: the same packs, thresholds and
engine code, the tests of tickets 005 and 006 aside) with that baseline. Each run's medians moved together with the
machine it got:

| Metric | Lowest change | Highest change |
|---|---|---|
| `decision.p50` | −38.6 % | +3.6 % |
| `decision.p99` | −28.5 % | +15.4 % |
| `lexiconLookup.mean` | −33.8 % | +16.2 % |
| `packOpen.uk` | −12.9 % | +31.6 % |

The hosted runners of one class differ by about 40 % in speed, twice the gate's 20 %. One of the 12 runs (48350939558)
would have failed on `packOpen.uk` with no change in the code. A new baseline from another single run, or the median of
several, does not remove the spread: the gate would fail on the slower machines whatever the baseline. Raising the 20 %
would loosen the gate (CLAUDE.md). Within one machine the spread is small (ticket 053: two runs on different runners 3.3 %
apart at most, two runs in one container 12 %).

## Decision
- The relative regression is measured against a **perf reference**: a commit named in `data/perf/reference.json`
  (`format`, `commit`, `reason`), measured **in the same CI job** as the commit under test, on the same machine, with the
  same corpus slice: the job checks the reference out in a worktree, builds its `EvalHarness` and its packs (cached by the
  commit), and runs its `eval perf` with its thresholds, then the head's `eval perf`; `eval perf-check --baseline
  <reference's perf.json> --current <head's perf.json>` fails the job (exit 3: a metric more than 20 % above the
  reference's median, or the decision's p99 at or above 5 ms; exit 1: another runner class or a missing metric).
- The reference changes only by a deliberate commit that says why (an intended change in speed, a new pack, a metric the
  reference's harness lacks), as ADR-0023's baseline did. Slowdowns below 20 % that add up across changes are still
  caught, as the reference stays put until it is moved on purpose.
- `data/perf/baseline.json` is removed: its numbers were one machine's. Each CI run's two `perf.json` files are kept in
  its `perf` artifact.
- The absolute budgets (ADR-0015) stay hard gates on the head's own run.
- Also decided for the quality gate (ticket 054, with the user): the gate is `normal.verified` (ADR-0023: FP ≤ 1/10,000
  clean words per language, wrong-language ≤ 1/10,000 broken words and correctable recall ≥ 90 % per direction, on the gate
  split of the fetched corpora) and no failed case of the regression set; the authored sets' gate split is gated on FP
  alone (≤ 1/10,000 per language: with 0.7k–4.4k words per language there, effectively none). The stricter sets and
  `pair` are measured and reported, not gated; their targets are the calibration's (ADR-0023, ADR-0038).

## Consequences
- The CI job that gates also builds a second `EvalHarness` and, on a cache miss, the reference's packs (about 1 min), and
  measures twice: a few minutes more on the Linux runner.
- A reference too old to build or to measure with the same metrics is moved forward by a deliberate commit.
- Machine-to-machine speed no longer shows up as a regression; a regression smaller than the noise within one machine
  (ticket 054 records the A/A spread) is not seen, as before.
