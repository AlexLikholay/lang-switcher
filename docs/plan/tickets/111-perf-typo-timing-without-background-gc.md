# 111 — No background collection in the typo-candidate timing [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009, 018, 110) |
| Environment | `cloud` (measured through CI runs on `ubuntu-latest`) |
| Size | S |
| Status | Done |
| Blocked by | 110 |
| Blocks | — |

## Goal
`eval perf` times the typo candidates of each language right after it typed the slice, and .NET's background garbage collection
sometimes pauses the timing thread there. A maximum is compared by the lowest process of each side (ADR-0052), so `Perf gate`
fails falsely once such a pause meets all nine processes of the head. Opened on 2026-12-22 by the user's decision, from ticket
110's open point. The measurement should start with no collection running or due.

## Evidence (ticket 110)
- [Run 51136086017](https://github.com/AlexLikholay/lang-switcher/actions/runs/51136086017) (20 runners, 180 processes a side,
  instrumented per sample): 46 pauses of 0.15–0.92 ms on the head, none on the reference, each within the first 60 words of a
  language; up to 7 of a runner's 9 head processes had one.
- Which language it meets depends on what the process allocated before: with an instrument that allocated more, it met ru in all
  nine head processes on two runners. A harmless change to the harness or the engine can therefore move it.
- In 170 uninstrumented measurements at most 6 of a side's 9 processes were disturbed by anything.
- Not shown: that this pause causes ru's excess on the uninstrumented head (42 against 19 of 360 maxima).

## Scope
**In**
- `PerfCommand`: before each language's typo-candidate timing, a full blocking collection, with the array of durations allocated
  before it (89 KB for ru and uk: the large object heap). Check that no background collection runs or starts during the timing.
- Decide with the measurements whether the lookup and character-model passes need the same.
- The perf reference `94e38b4` is measured with its own harness, which keeps the old timing. Measure what the difference does to
  the changes; if the reference must move, that is a deliberate commit of its own and the user's decision (ADR-0039).

**Out:** the statistic of ADR-0052, the 20 % bound, the nine pairs, the decision's latency (its collections are part of what is
measured).

**Not allowed** (CLAUDE.md): raising the bound, dropping a metric, moving the reference to make a run pass.

## References
ADR-0039, ADR-0052; ARCHITECTURE §11.1; RISKS R22; `docs/TEST-STABILITY.md` (*Allocation counts run alone*); tickets 018, 081, 110.

## Projects and interfaces
`tools/EvalHarness` (`PerfCommand.cs`, `README.md`), `tests/EvalHarness.Tests`; `.github/workflows/perf-rate.yml` for the runs.

## Acceptance criteria
- [x] Per-sample measurement on `ubuntu-latest` (20 runners, as 110's; an instrument that allocates nothing beside the timing):
      no background-collection pause in the head's typo-candidate timing.
- [x] ru's excess on the uninstrumented head is measured again: gone, or its other cause named.
- [x] At least 40 repetitions of the gate on an unchanged commit (`perf-rate.yml`): 0 failures; the changes of the p99s and maxima
      against 110's run 51126135382.
- [x] A red demonstration: a slowdown of candidate generation above 20 % still fails the gate.

## Test plan
`EvalHarness.Tests` (the existing `eval perf` tests; no wall clock asserted); `perf-rate.yml` on an unchanged commit; the
instrumented run and the red run on throwaway branches, with the user's approval.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#111`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-22)
- **Changed:** `QuietTiming.MetBackgroundCollection` (new) runs a timing right after a full blocking collection, which first
  waits for a background collection that runs already, and collects again after it, because the runtime tells of a background
  collection only once it has ended. `PerfCommand` times each language's typo candidates through it, the array of durations
  allocated before. `perf.md` says in how many of the timings a background collection ran, so every gate run shows it.
- **Per-sample measurement** (throwaway branch `claude/111-diagnostics`, `ab3c6ef`, [run 51149182124](https://github.com/AlexLikholay/lang-switcher/actions/runs/51149182124),
  20 runners, 180 processes a side, 10.8 million words timed a side; 110's instrument, native buffers): **no pause of any
  collection in the head's timing**. The reference, with its old harness, had 190 (152–550 µs), 4 of them without a
  generation 0 collection counted beside them, the other 186 with one: the full collection spares the head these as well.
- **The perf reference stays.** Its pauses met at most 6 of a runner's 9 processes in one language's measured round and were
  the maximum in 2 of 540, so its lowest process (ADR-0052) is free of them.
- **The lookup and character-model passes need no collection before them:** none of 3,600 passes a side held a pause or a
  collection.
- **ru's excess on the uninstrumented head is gone.** Maxima more than 25 % above their side's lowest, reference against
  head, by 110's count:

  | | 110 ([run 51126135382](https://github.com/AlexLikholay/lang-switcher/actions/runs/51126135382), 40 repetitions) | 111 ([run 51148939183](https://github.com/AlexLikholay/lang-switcher/actions/runs/51148939183), 39 repetitions) |
  |---|---|---|
  | en | 31 / 43 of 360 (p = 0.17) | 23 / 20 of 351 (p = 0.74) |
  | ru | 19 / 42 of 360 (p = 0.007) | 22 / 16 of 351 (p = 0.47) |
  | uk | 25 / 29 of 360 (p = 0.77) | 16 / 13 of 351 (p = 0.71) |

  (p: sign flips per repetition.) That fits the background collection as its cause; one run each, so chance is not excluded.
  The spikes left are on the CPU all the time, as in 110: the machine.
- **Repeated runs on one commit** (`7872e6c`): [run 51148939183](https://github.com/AlexLikholay/lang-switcher/actions/runs/51148939183): 0 of 39
  failed, and [run 51167662430](https://github.com/AlexLikholay/lang-switcher/actions/runs/51167662430): 0 of 3; together
  **0 of 42 failed** (0 by the old rule; 110: 2 of 40), a background collection in none of 378 head processes. Highest changes, 110's in brackets: maxima +7.9 % (+9.7 %),
  p99s of the typo candidates +5.9 % (+5.4 %), `lexiconLookup.mean` +12.9 % (+12.9 %). The first
  run's 40th job measured nothing (its cache restore hung until the job's 45 minutes were over), hence the second run.
- **Red demonstration:** branch `claude/111-red-demo` (`2a20fe3`, 110's slowdown: about every second edited form looked up
  once more), [run 51149182750](https://github.com/AlexLikholay/lang-switcher/actions/runs/51149182750): only `Perf gate` failed: the maxima +45.7 to +47.5 %, the p99s +42.3 to
  +44.3 %, `decision.p99` +30.8 %.
- **Tests:** 2 new (`QuietTimingTests`) and 1 extended (`PerfCliTests`), each seen red first. TEST-STABILITY §1: *Allocation
  counts run alone* (a collection without parallelization: another test's allocations would start collections) and *Failures
  name their cause* (the collector's state in the message). 10 of 10 local runs beside Core.Tests; `flake-rate`
  [run 51148977712](https://github.com/AlexLikholay/lang-switcher/actions/runs/51148977712): 0 failures in 50 `windows-latest` and 20 `ubuntu-latest` runs. `dotnet build
  -warnaserror` and `dotnet test`: 3803 tests in 8 projects, none failed or skipped (3801 before).
- **CI:** [run 51148942174](https://github.com/AlexLikholay/lang-switcher/actions/runs/51148942174) (push) on `7872e6c`: every job green; `Perf gate`'s maxima −2.2 to +0.2 %, a
  background collection in 0 of its 27 timings.
- **Open for later tickets:** none.
- The branches `claude/111-diagnostics` and `claude/111-red-demo` are left for the user to delete.
