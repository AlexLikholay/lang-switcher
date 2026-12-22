# 110 — Perf gate failures on single-sample maxima [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009, 018) |
| Environment | `cloud` (measured through CI runs on `ubuntu-latest`) |
| Size | S |
| Status | Done |
| Blocked by | 018 |
| Blocks | 111 |

## Goal
`Perf gate` still fails now and then on code that changes no measured path, after ticket 018: on
`typoCandidates.<language>.max`, the slowest single sample of thousands. Opened on 2026-12-22 by the user's decision, after it
failed on PR #90 (ticket 109). A red gate must mean "slower" again, and a real slowdown of more than 20 % must still fail.

## Evidence
Each change is the median of nine reference/head pairs on one runner:

| Run | Commit | Failed metric | The same language's p99 |
|---|---|---|---|
| [51109497919](https://github.com/AlexLikholay/lang-switcher/actions/runs/51109497919) attempt 1 (pull_request) | `7554f6c` | `typoCandidates.ru.max` +33.1 % (pairs +85, +2, +15, +33, −7, +48, +74, +133, −4 %) | +0.8 % |
| the same, attempt 2 | `7554f6c` | passed (`ru.max` −1.8 %) | −0.5 % |
| [51109477110](https://github.com/AlexLikholay/lang-switcher/actions/runs/51109477110) (push), at the same time | `7554f6c` | passed (`ru.max` +3.3 %) | +0.8 % |
| [50864686519](https://github.com/AlexLikholay/lang-switcher/actions/runs/50864686519) (push, `master`) | `011552f` | `typoCandidates.en.max` +34.9 %; the same tree passed twice as `5673efd` before the merge | −0.9 % |

- The metric times `TypoCandidates` directly; neither it nor `PerfCommand`'s measurement changed since the reference `94e38b4`.
- In 17 runs of 2026-12-21 and 22 (153 processes a side) a maximum was more than 25 % above its run's median in 14 (reference)
  and 20 (head) processes for en, 12 and 25 for ru, 13 and 6 for uk. Noise by the look of it, but ru's excess on the head is
  not explained: the head measures other packs than the reference.
- Ticket 018's 40 repetitions of the present scheme had no failure, with `max` at most +10.7 %: too few to show this rate.

## Scope
**In**
- Tell noise from a bias in `ru.max`: what a spike is (a preemption, a collection, a page of the pack touched first), and
  whether the head's packs cause more of them.
- A new ADR amending ADR-0039, written first and accepted by the user. Proposed: `typoCandidates.<language>.max` is reported
  and no longer gated; `typoCandidates.<language>.p99` stays gated at 20 %, as every other metric. Its price: a slowdown of
  a few rare tokens only is seen in the report, not by the gate. To weigh against it: another statistic for the maximum (for
  example the lowest maximum of several rounds), which keeps it gated.
- `eval perf-check` as the ADR says; the report still shows the maxima, marked as not gated.

**Out:** the 20 % bound, the pairs of ticket 018, the decision's 5 ms budget, the other metrics.

**Not allowed** (CLAUDE.md): raising the bound, re-running until green, moving the perf reference to make a run pass, or
dropping the metric from the gate before the ADR is accepted.

## References
ADR-0015, ADR-0023, ADR-0035, ADR-0039; ARCHITECTURE §5.7, §11.1, §11.2; RISKS R22, R29; tickets 018, 054, 081.

## Projects and interfaces
`tools/EvalHarness` (`Perf.cs`, `PerfCommand.cs`, `README.md`), `tests/EvalHarness.Tests`, `tools/perf-gate.sh` and
`.github/workflows/perf-rate.yml` only if the measurement changes.

## Acceptance criteria
- [x] The cause of the spikes is named, with the measurements that show it; ru's excess on the head is confirmed or explained away.
- [x] The ADR, accepted by the user.
- [x] `perf-check` treats the maxima as the ADR says (unit tests), and a p99 more than 20 % above the reference still fails.
- [x] At least 40 repetitions of the gate on an unchanged commit (`perf-rate.yml`): 0 failures, and the count the old rule
      would have had on the same data.
- [x] A red demonstration: a slowdown of candidate generation above 20 % still fails the gate.

## Test plan
`EvalHarness.Tests` (deterministic, no wall clock); `perf-rate.yml` on an unchanged commit; a red run on a throwaway branch.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#110`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-22)
- **Decision of the user (2026-12-22):** the maxima stay gated, compared by the lowest of the nine processes of each side
  (ADR-0052), instead of the proposed report-only maxima. The 129 CI measurements it was chosen on are in the ADR.
- **Changed:** `PerfComparator.Compare` (a metric ending in `.max`), its Markdown, and `perf-rate.yml`'s report, which also counts
  the repetitions the old rule would have failed. The measurement, the pairs and the 20 % bound are unchanged.
- **The cause of the spikes**, measured on `ubuntu-latest` with both harnesses instrumented per sample (throwaway branch
  `claude/110-diagnostics`, [run 51136086017](https://github.com/AlexLikholay/lang-switcher/actions/runs/51136086017), 20 runners,
  180 processes a side; wall and CPU time, context switches, page faults, GC pauses, JIT):
  - *Most spiked maxima (61 of 72, more than 25 % above their side's median) ran on the CPU all the time* and met no event: no
    page fault, no switch, no collection. Of the others 7 (en, head) held a collection on the measuring thread, 3 (ru, head) the
    pause below, 1 another switch. The machine, as in ticket 018; what on it is not known.
  - *A pause of the harness's own background collection:* the measuring thread waits, one voluntary switch, as long as
    the runtime's reported pause (within 8 µs). Of the waits above 150 µs (up to 918 µs) all 46 on the head were such pauses (41 in
    uk, where they rarely reach the maximum, 5 in ru), each within the first 60 words of a language; the reference had none. No page of the pack touched first.
- **ru's excess on the head is confirmed, its packs are not the cause.** In the 40 repetitions below 42 against 19 of 360 maxima
  were more than 25 % above their side's lowest (p = 0.009, sign flips per run); in the 130 runs before, 109 against 99
  (p = 0.46). The slowest ru word costs the same with either side's packs (head/reference 0.99). The likely cause is the
  background collection: when it runs depends on what the process allocated before, which differs between the two harnesses,
  and it moved from ru to uk when the instrument itself allocated less. Not shown on the uninstrumented harness.
- **A correction:** the first diagnostic run (51125615021) allocated beside the measurement and read the context switches from the
  wrong fields of `rusage`; its conclusions are replaced by the above.
- **Repeated runs on one commit** (`33792b8`): [run 51126135382](https://github.com/AlexLikholay/lang-switcher/actions/runs/51126135382),
  40 repetitions of 9 pairs of 1 round: **0 of 40 failed; the old rule would have failed 2 of 40** (repetitions 34 and 40). Highest
  changes: maxima +9.7 % (uk), p99s +5.4 %, `lexiconLookup.mean` +12.9 %.
- **Red demonstration:** branch `claude/110-red-demo` (`945b423`: about every second edited form looked up once more),
  [run 51126148554](https://github.com/AlexLikholay/lang-switcher/actions/runs/51126148554): only `Perf gate` failed: the maxima
  +48.3 to +56.0 %, the p99s +44.8 to +50.0 %, `decision.p99` +32.8 %.
- **Tests:** 5 new cases in `PerfComparatorTests`, 3 of them red before the change (the other two guard what stays: 20 % still
  passes, a p99 is still the pairs' median). Deterministic, no wall clock, so of TEST-STABILITY §1 only *Failures name
  their cause* applies (exact values asserted). 10 of 10 local runs green beside Core.Tests. `dotnet build -warnaserror` and
  `dotnet test`: 3801 tests in 8 projects, none failed or skipped (3796 before).
- **CI:** [run 51126376469](https://github.com/AlexLikholay/lang-switcher/actions/runs/51126376469) (push) on `b489850`: every job green.
- **Open for later tickets:** the harness could collect before it times the typo candidates, so that no background collection
  meets them; it changes the measurement: ticket 111 (decision of the user, 2026-12-22).
- The branches `claude/110-diagnostics` and `claude/110-red-demo` are left for the user to delete.
