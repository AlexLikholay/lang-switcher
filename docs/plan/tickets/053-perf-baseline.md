# 053 — Performance benchmarks + baseline [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Todo |
| Blocked by | 050 |
| Blocks | 054 |

## Goal
Repeatable performance measurements for the engine-side budgets and a committed baseline for the > 20 % regression gate (ADR-0023).

## Scope
**In**
- Benchmarks (BenchmarkDotNet or harness timings): decision p50/p99, lexicon lookup, char-model query, pack open, memory of 3 loaded packs.
- `data/perf/baseline.json` (runner class, median of N runs per metric).
- Comparator: current vs baseline, median of N runs, fails on > 20 % regression; absolute budget check (decision p99 < 5 ms).

**Out:** Windows-only budgets (hook, UIA, cold start: 075, 090); CI wiring (054).

## References
ARCHITECTURE §11.2; ADR-0015, ADR-0023.

## Projects and interfaces
`tools/EvalHarness` (perf), `data/perf/baseline.json`.

## Acceptance criteria
- [ ] Baseline committed with runner class and N.
- [ ] Injecting a 30 % artificial slowdown makes the comparator fail; noise between two clean runs stays below the threshold (variance reported).
- [ ] Decision p99 < 5 ms on the CI runner with real packs.

## Test plan
Comparator unit tests; slowdown injection; repeated clean runs for noise. No golden pairs.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates: perf part run and green
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board); commit message references `#053`
- [ ] Report: numbers, variance, deferred items, open questions
