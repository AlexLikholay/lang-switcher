# 053 — Performance benchmarks + baseline [cloud]

| Field | Value |
|---|---|
| Milestone | M4 — EvalHarness, calibration, CI gates |
| Environment | `cloud` |
| Size | S |
| Status | Done |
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
- [x] Baseline committed with runner class and N. `data/perf/baseline.json`: runner class `github-ubuntu-latest`, N = 7 rounds after a warm-up (CI run 48113875439); `RepositoryPerfBaselineTests`.
- [x] Injecting a 30 % artificial slowdown makes the comparator fail; noise between two clean runs stays below the threshold (variance reported). `PerfComparatorTests` (×1.3 fails every metric, ×1.2 passes), `PerfCliTests` (`perf-check` exits 3); a real slowdown in the engine failed it (below). Noise: two CI runs on different runners differ by at most 3.3 %, two cloud runs by at most 12 % (below).
- [x] Decision p99 < 5 ms on the CI runner with real packs. 40.3 µs and 40.5 µs (two CI runs).

## Test plan
Comparator unit tests; slowdown injection; repeated clean runs for noise. No golden pairs.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (`PerfComparatorTests`, `PerfCliTests`: `NotImplementedException` stubs and the unknown command; `RepositoryPerfBaselineTests`: the missing baseline)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 2491 tests on Linux (EvalHarness.Tests 188)
- [x] EvalHarness gates: perf part run and green (two CI runs, `perf-check` passes against the baseline)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §11.1, CONTEXT: perf baseline, runner class; `tools/EvalHarness/README.md`, `data/perf/README.md`; ticket 054; RISKS R22; ticket status, ROADMAP board); commit message references `#053`
- [x] Report: numbers, variance, deferred items, open questions

## Implementation notes (2026-12-08)
- **Decided here** (with the user, 2026-12-08): the decision latency is measured on a fixed slice of the gate split of the fetched corpora (every k-th document per language, about 20,000 words each, every source in it), not on the authored sets; CI's Linux job measures after building the packs (step "Measure performance", artifact `perf`) and reports the comparison with the baseline without gating it (054 gates it), and the baseline is a CI run's `perf.json`; the unit tests' own timing assertions (040, 041, 042) stay in `dotnet test` unchanged (RISKS R22: the perf benchmarks run apart, in their own process after the tests).
- **Decided here** (measurement): `lexiconLookup` and `charModelQuery` are the mean per call over whole passes (the median of 5 passes of every word of the slice in each pack), not single-call percentiles: `Stopwatch.GetElapsedTime` returns a `TimeSpan` (100 ns ticks), which rounded a lookup to 0.1 µs, and single calls' p99 varied by 31–44 % between the rounds of one process in the cloud, more than the gate's 20 %. The decision keeps p50 and p99 (its budget is a p99).
- **Memory** is the packs' share (resident pages of the three mappings, which the body checksum reads in full, plus the managed heap's growth): 20.007 MB, the same in every round. ADR-0023's memory (private working set of the app after 30 s idle) is ticket 090's.
- **Baseline** (CI run [48113875439](https://github.com/AlexLikholay/lang-switcher/actions/runs/48113875439) on `c712e93`, `ubuntu-latest`, median of 7 rounds; lowest–highest round): decision p50 8.3 µs (8.2–9.2), p99 40.3 µs (40.1–45.4); lexicon lookup 146.9 ns (139.1–165.1); character-model query 649.9 ns (634.9–665.7); pack open en 3.07 ms, ru 8.53 ms, uk 11.44 ms (uk 11.19–13.56); memory 20.007 MB. The step took 2 min 44 s with the corpus download (no cache yet).
- **Noise:** the second CI run ([48117052772](https://github.com/AlexLikholay/lang-switcher/actions/runs/48117052772) on `ce35c85`, another runner) against the baseline: at most 3.3 % (lexicon lookup −3.3 %, decision p99 +0.5 %). In the 4-vCPU cloud container two runs (5 rounds) differed by at most 12 % (lookups −11.4 %, character model −11.9 %); rounds within a run spread up to 47 % (a pack open), which the median absorbs.
- **Slowdown:** a temporary spin (not committed) adding 30 % of each decision's time before `EngineMetric.Decision` is recorded, and 30 % of each lookup's time in `LexiconSection`, made `perf-check` against a clean cloud run fail with exit 3: decision p50 +47.9 %, p99 +57.6 %, lexicon lookup +126.5 % (the spin's own clock reads add to the 30 %); the other metrics passed.
- **CI:** [run 48118860051](https://github.com/AlexLikholay/lang-switcher/actions/runs/48118860051) (push) on `aae3692`: both jobs green (Linux 6.7 min, Windows 3.0 min); on `ubuntu-latest` 2491 tests in 8 projects, on `windows-latest` 2926 in 11, none failed or skipped. Its `perf-check` against the committed baseline passed, at most +4.3 % (lexicon lookup; decision p99 41.5 µs, +3.0 %).
- **Open for later tickets:** 054 (make `perf-check`'s exit code fail the job; notes there); 090 (the app's memory and cold start per ADR-0023); 058 changes the packs, so the baseline is re-taken there by a deliberate commit (`data/perf/README.md`), or 054's gate reports the packs as differing.
