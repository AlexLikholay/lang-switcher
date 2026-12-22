# 111 — No background collection in the typo-candidate timing [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009, 018, 110) |
| Environment | `cloud` (measured through CI runs on `ubuntu-latest`) |
| Size | S |
| Status | Todo |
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
- [ ] Per-sample measurement on `ubuntu-latest` (20 runners, as 110's; an instrument that allocates nothing beside the timing):
      no background-collection pause in the head's typo-candidate timing.
- [ ] ru's excess on the uninstrumented head is measured again: gone, or its other cause named.
- [ ] At least 40 repetitions of the gate on an unchanged commit (`perf-rate.yml`): 0 failures; the changes of the p99s and maxima
      against 110's run 51126135382.
- [ ] A red demonstration: a slowdown of candidate generation above 20 % still fails the gate.

## Test plan
`EvalHarness.Tests` (the existing `eval perf` tests; no wall clock asserted); `perf-rate.yml` on an unchanged commit; the
instrumented run and the red run on throwaway branches, with the user's approval.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#111`
- [ ] Report: what was done, test counts, deferred items, open questions
