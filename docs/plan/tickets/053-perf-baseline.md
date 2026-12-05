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

- **From 015:** the engine already times its decisions through `IDiagnosticsSink` (`EngineMetric.Decision`, from taking a held boundary to the decision; also `Injection` and `LayoutSwitch`). In the real pipeline with the tracer's 14-word lexicon: p95 0.10–0.14 ms once warm; the first decision of a process took 5.8–8.7 ms (JIT), above the 5 ms budget once.
- **From 024:** `DecisionLatencyTests` (Core.Tests) reports, not gated, the decision's p50, p99 and maximum over 20,000 decisions of 12 tokens on fixture data with the committed thresholds: p99 59 to 104 µs in the Linux container of ticket 024.
- **From 046:** `CharModelBenchmarkTests.AQuery_TakesAtMost20MicrosecondsAtP99` (p99 ≤ 20 µs on a synthetic model) failed in 2 of 7 whole `dotnet test` runs in the 4-vCPU cloud container while the other test projects ran beside it, and passed alone (045 saw it once too); decide how the benchmarks run apart from the unit tests (RISKS R22). Real-pack numbers to baseline: `docs/packs/README.md` (load through the provider 4–16 ms, Release).
- **From 050:** `timing.json` of `eval run` gives the decision latency (`EngineMetric.Decision` on the system's clock; p50, p99, max, a histogram with bounds 25 µs … 5 ms) and throughput per language; the first decision of a process is a JIT outlier (12 ms in the first run). Values are in ticket 050's notes.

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
