# 110 — Perf gate failures on single-sample maxima [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009, 018) |
| Environment | `cloud` (measured through CI runs on `ubuntu-latest`) |
| Size | S |
| Status | In progress |
| Blocked by | 018 |
| Blocks | — |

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
- [ ] The cause of the spikes is named, with the measurements that show it; ru's excess on the head is confirmed or explained away.
- [ ] The ADR, accepted by the user.
- [ ] `perf-check` treats the maxima as the ADR says (unit tests), and a p99 more than 20 % above the reference still fails.
- [ ] At least 40 repetitions of the gate on an unchanged commit (`perf-rate.yml`): 0 failures, and the count the old rule
      would have had on the same data.
- [ ] A red demonstration: a slowdown of candidate generation above 20 % still fails the gate.

## Test plan
`EvalHarness.Tests` (deterministic, no wall clock); `perf-rate.yml` on an unchanged commit; a red run on a throwaway branch.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green
- [ ] EvalHarness gates
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#110`
- [ ] Report: what was done, test counts, deferred items, open questions
