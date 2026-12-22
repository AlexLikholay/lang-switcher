# ADR-0052: The perf gate compares a maximum by its lowest process

Status: Accepted · 2026-12-22 (ticket 110; decision of the user) · Amends ADR-0039 (how a metric's change is taken); ARCHITECTURE §11.1

## Context
`Perf gate` takes each metric's change as the median of nine reference/head pairs' changes (ADR-0039, ticket 018).
`typoCandidates.<language>.max` is the slowest single word of 8,000 to 11,000, so one disturbance of the machine during any
of them decides a process's value. When enough of the nine pairs are disturbed on the head's side, the median is too: the
gate failed on `en.max` +34.9 % and `ru.max` +33.1 % with the measured code unchanged.

A disturbance only adds time. The lowest of a side's nine maxima is therefore the one nearest to the word's own cost.
Rules replayed on the 129 CI measurements of nine pairs that hold no deliberate slowdown (2026-12-16 to 22):

| Rule | Runs that fail | Highest change | A 25 % slowdown is caught |
|---|---|---|---|
| maximum, median of the pairs' changes (before) | 2 | +34.9 % | 91 % |
| maximum, lowest of the nine processes | 0 | +16.3 % | 92 % |
| p99 only, the maximum reported | 0 | +8.1 % | 98 % (of the p99) |

"Caught": the head's values multiplied by 1.25, over each run and language.

## Decision
- The change of a **maximum** (a metric whose name ends in `.max`) is the lowest of the current runs' values divided by the
  lowest of the baselines' values, less 1. The report shows those two values and says so.
- Every other metric keeps the median of the pairs' changes. The 20 % bound, the nine pairs, the perf reference and the
  decision's 5 ms budget are unchanged, and the maxima stay gated.

## Considered and rejected
- **Report the maxima, gate the p99 only:** the most headroom, but a slowdown of only the longest words would pass.
- **Raise the bound, or re-run until green:** loosens the gate (CLAUDE.md).

## Consequences
- A slowdown of the slowest word shows in every process, so it raises the lowest value too. One that comes only now and
  then does not: the report's per-process files still hold it.
- The two sides' lowest values need not come from one pair, so the machine's drift does not cancel within a pair as for the
  other metrics. The highest change seen, +16.3 %, leaves less headroom than the p99s have.
- The harness's own background garbage collection is one of the disturbances (ticket 110): it pauses the measuring thread for
  0.2–0.9 ms, and which language it meets depends on what the process allocated before, so one side can have more of them.
  The rule holds while one process of nine is free of it. In 170 CI measurements at most 6 of a side's 9 processes were
  disturbed by anything; a change that brought the pause into all nine would fail the gate falsely.
- With a single pair the rule is the plain comparison of ticket 053.
