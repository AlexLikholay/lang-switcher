# 018 — Intermittent Perf gate failures on unchanged code [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009) |
| Environment | `cloud` (measured through CI runs on `ubuntu-latest`) |
| Size | M |
| Status | Todo |
| Blocked by | 054 |
| Blocks | — (CI must be green on `master`; human task H8 makes `Perf gate` a required merge check) |

## Goal
`Perf gate` (ticket 054, ADR-0039) fails now and then on commits that change no measured code, so a red run no longer says
"slower". Opened on 2026-12-16 by the user's decision, after `master` failed at ticket 088's merge. Name why the gate's
verdict moves on unchanged code and make it stable **without loosening it**: a real slowdown of more than 20 % must still
fail (RISKS R22: a noisy gate tempts loosening).

## Evidence
`eval perf-check` verdicts of the `CI` workflow's `Perf gate` (each change the median of three reference/head pairs on one
runner, ADR-0039), from the `perf` artifacts of the 47 runs between 2026-12-13 and 2026-12-16:

| Run | Commit | What changed | Failed metric (change) |
|---|---|---|---|
| [49839463424](https://github.com/AlexLikholay/lang-switcher/actions/runs/49839463424) attempt 1 (push) | `f0e32a0` | ticket 088's notes only (3 lines of Markdown) against `b83a44c`, which passed | `lexiconLookup.mean` +20.6 % (pairs −0.6, +38.6, +20.6 %) |
| the same, attempt 2 | `f0e32a0` | — | passed (`lexiconLookup.mean` −4.2 %) |
| [49839521349](https://github.com/AlexLikholay/lang-switcher/actions/runs/49839521349) (pull_request) | `f0e32a0` | — | passed (+4.0 %) |
| [49847878403](https://github.com/AlexLikholay/lang-switcher/actions/runs/49847878403) (push, `master`) | `ae1b01e` | merge of #72: the tree of `f0e32a0` | `lexiconLookup.mean` +23.3 % (pairs +23.3, +2.4, +31.7 %), `typoCandidates.en.max` +20.8 % |
| [49615706887](https://github.com/AlexLikholay/lang-switcher/actions/runs/49615706887) (084's red demonstration) | `claude/084-red-typo-gate` | thresholds only, which do not reach candidate generation | `typoCandidates.en.max` +73 % (084's notes) |

What the artifacts show:

- **`lexiconLookup.mean`** (the mean cost of a lookup, timed as whole passes over a slice's words, ticket 053) varies by up
  to 31–34 % between the rounds of one measurement (min to max over the median, `perf.md`), on the reference as on the head.
  Its change against the reference: 13 runs on 2026-12-13 between −8.3 and +11.9 % (median −0.9 %, one ≥ 10 %); 34 runs
  from 2026-12-14 to 2026-12-16 between −6.1 and +23.3 % (median about +3.5 %, five ≥ 10 %, two ≥ 20 %). The two failures
  measured code that neither commit touched (no change under `src/` or `tools/LangPackBuilder` since the reference).
- **`typoCandidates.<language>.max`** is the largest single sample of a run: its change swung from −31.2 % to +73 % on
  commits that do not reach candidate generation (084's notes: "a maximum's noise").
- The other metrics (`decision.p50`, `decision.p99`, `charModelQuery.mean`, `packOpen.*`, the p99s of typo candidates)
  stayed within about ±12 %. Memory is exact.
- ADR-0039's own measurements (ticket 054): three interleaved pairs stayed within ±8 % locally and ±7.3 % in CI; the
  runners of one class differ by about 40 % in speed. Not every metric is that stable today.

## Scope
**In**
- Find why `lexiconLookup.mean` spreads so far within one measurement (pass length against the clock's resolution and the
  runner's bursts, the slice, warm-up, GC, the order of the measurements in `eval perf`, CPU frequency) and whether its
  change carries a bias since 2026-12-14 (the median moved from about −1 % to about +3.5 %): a real small slowdown, or a
  difference between the head's and the reference's harness (ticket 081 added the typo-candidate measurements, the reference
  moved to `94e38b4` on 2026-12-15).
- Repeat the gate on unchanged code to measure its false-failure rate before and after (`flake-rate.yml`, or a dispatch
  input of its own for `Perf gate`), as 005–009 measured flaky tests.
- Make the measurement stable, in this order of preference: (1) measure better (longer or more passes, more rounds, the
  median of more pairs, warm-up, isolation), keeping the 20 % bound; (2) where a metric cannot be measured to that bound
  (a maximum is one sample), propose what to do with it (report it, gate its p99, or measure it otherwise) in a new ADR
  that amends ADR-0039, for the user to decide.
- A red demonstration on a throwaway branch: a deliberate slowdown of a measured path above 20 % (as 054 and 084 showed)
  still fails the gate after the change.

**Out:** the absolute budgets (ADR-0015) and the decision's 5 ms p99, which stay as they are; the unit tests' own timing
assertions (005, 009); moving the perf reference to make a run pass (ADR-0039: the reference moves only on purpose).

**Not allowed** (CLAUDE.md): raising the 20 % bound, re-running until green, skipping the gate, or dropping a metric from it
without a new ADR and the user's decision.

## References
ADR-0015, ADR-0023, ADR-0039; ARCHITECTURE §11.1 (*Performance*, *The gates in CI*), §11.2; RISKS R22;
`docs/TEST-STABILITY.md`; tickets 005, 009, 053, 054, 081, 083, 084, 088.

## Projects and interfaces
`tools/EvalHarness` (`Perf.cs`, `PerfCommand.cs`, `perf-check`), `tests/EvalHarness.Tests`, `.github/workflows/ci.yml`
(`Perf gate`), `.github/workflows/flake-rate.yml`, `data/perf/reference.json`, `tools/EvalHarness/README.md`
(*Performance*).

## Acceptance criteria
- [ ] The cause of each failure in *Evidence* is named, with the measurements that show it, and the suspected bias of
      `lexiconLookup.mean` since 2026-12-14 is confirmed as a real change or explained away.
- [ ] The gate on unchanged code: at least 30 repeated `Perf gate` runs on one commit, 0 failures (the run recorded here);
      the same count before the change, for comparison.
- [ ] A slowdown of more than 20 % of a measured path still fails the gate (red demonstration, the run recorded here).
- [ ] Any change to what the gate checks (a metric reported instead of gated, another statistic) is a new ADR accepted by
      the user; otherwise ADR-0039 holds as it is.

## Test plan
`EvalHarness.Tests` for any change of `perf`/`perf-check` (unit tests, deterministic: no wall clock in their assertions);
repeated CI runs of `Perf gate` on an unchanged commit; a red demonstration branch.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] EvalHarness gates unchanged in what they check (unless the user accepts a new ADR)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ARCHITECTURE §11.1, `tools/EvalHarness/README.md`, RISKS R22, ticket status, ROADMAP board); commit message references `#018`
- [ ] Report: causes, repeated-run counts before and after, the red demonstration, deferred items, open questions
