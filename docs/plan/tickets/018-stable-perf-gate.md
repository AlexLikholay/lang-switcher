# 018 — Intermittent Perf gate failures on unchanged code [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009) |
| Environment | `cloud` (measured through CI runs on `ubuntu-latest`) |
| Size | M |
| Status | Done |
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
- [x] The cause of each failure in *Evidence* is named, with the measurements that show it, and the suspected bias of
      `lexiconLookup.mean` since 2026-12-14 is confirmed as a real change or explained away.
- [x] The gate on unchanged code: at least 30 repeated `Perf gate` runs on one commit, 0 failures (the run recorded here);
      the same count before the change, for comparison.
- [x] A slowdown of more than 20 % of a measured path still fails the gate (red demonstration, the run recorded here).
- [x] Any change to what the gate checks (a metric reported instead of gated, another statistic) is a new ADR accepted by
      the user; otherwise ADR-0039 holds as it is.

## Test plan
`EvalHarness.Tests` for any change of `perf`/`perf-check` (unit tests, deterministic: no wall clock in their assertions);
repeated CI runs of `Perf gate` on an unchanged commit; a red demonstration branch.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (no EvalHarness code changed; the repeated runs before the change and the red run are the evidence)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] EvalHarness gates unchanged in what they check (unless the user accepts a new ADR)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §11.1, `tools/EvalHarness/README.md`, RISKS R22, ticket status, ROADMAP board); commit message references `#018`
- [x] Report: causes, repeated-run counts before and after, the red demonstration, deferred items, open questions

## Implementation notes (2026-12-16)
- **Causes, measured.**
  - *The machine, not the code.* On a shared runner the memory-latency-bound metrics (`lexiconLookup.mean`: a binary
    search per state of the DAFSA in the mapped pack; `charModelQuery.mean`) move by 20–35 % with the machine over seconds
    to minutes: in run 49847878403 the head's third process measured the lookup +30 %, the character model +15 % and
    `decision.p50` +14 % at once. In one process two copies of the packs, one loaded once and one reloaded each cycle,
    measured in alternate passes (a throwaway program in the cloud container, 14 cycles of 6 passes each) moved together
    from 148 to 176 ns while their difference stayed within ±3.4 %, and an arithmetic loop beside them stayed within 1 %:
    neither the mapping nor the pack is the cause. No collection ran during the passes (counted per round in an
    instrumented local run, not committed); turning Dynamic PGO off (`DOTNET_TieredPGO=0`) changed nothing systematic.
  - *Three pairs were too few for that drift.* Over the 136 CI runs since ADR-0039 (red demonstrations aside) a single
    pair's lookup change exceeded 20 % in 2.7 % of pairs, and the median of three failed in 1.5 % of runs, seven times
    what independent pairs would give: a disturbed stretch covers more than one process (about a minute each, 3 rounds),
    and the order R H | H R | R H puts two heads, then two references, next to each other. The 088 failures are this:
    run 49839463424 pairs −0.6, +38.6, +20.6 % (references 2 and 3, adjacent, fast); run 49847878403 +23.3, +2.4, +31.8 %.
  - *A maximum is one sample.* `typoCandidates.<language>.max` is the slowest of thousands of cores, so one preemption decides
    it: +20.8 % at 088's merge, +73 % in 084's red demonstration (which did not reach candidate generation), and +143 %
    in this ticket's repetitions on an unchanged commit.
  - *The bias since 2026-12-14 is explained away.* The lookup's code (`LexiconSection`, `LexiconForms`) is unchanged
    since the reference `94e38b4`; over the 120 pairs of the 40 repetitions below the lookup's median change is −0.3 %
    (−0.2 % over the 360 pairs of the new scheme), and no position in the order shows a drift (136 CI runs: under 1 % per
    position). The +3.5 % median of 2026-12-14 to 16 was the runners those 34 runs got.
- **Changed** (ADR-0039 holds: the same metrics, the 20 % bound, the median of the pairs' changes): the measurement moved
  from `ci.yml` into `tools/perf-gate.sh` (pairs and rounds as inputs, the reference first in odd pairs), and `Perf gate`
  now measures **9 pairs of 1 round** each after a warm-up, with `dotnet build-server shutdown` before (shorter processes
  taken in turn, and a median of nine that one disturbed stretch cannot move). Measuring takes 11.4 min instead of 7.2
  (the job about 16 min instead of 7). No EvalHarness code changed, so no unit test changed; the scheme is measured by
  `.github/workflows/perf-rate.yml` (new): the gate's measurement repeated on one commit, one runner per repetition, per
  scheme, with a report of the failed repetitions and each metric's spread.
- **Repeated runs on an unchanged commit:** [run 49862179570](https://github.com/AlexLikholay/lang-switcher/actions/runs/49862179570)
  on `955711e`, 40 repetitions per scheme:
  - before, 3 pairs of 3 rounds: **3 of 40 failed** (`typoCandidates.ru.max` +22.1 %, +25.9 %; `typoCandidates.en.max`
    +143.1 % with `ru.max` +21.8 %); highest lookup change +13.3 %;
  - after, 9 pairs of 1 round, build servers shut down: **0 of 40 failed**; highest changes `lexiconLookup.mean` +14.4 %,
    `typoCandidates.*.max` +10.7 %, every other metric within +5.8 %.
  - The first 3, 5 and 7 pairs of the same runs would have failed 4, 1 and 1 of 40 (`typoCandidates.en.max` +46 %): nine
    pairs are needed. Taking each process's lowest round instead of the median (3 pairs of 3, the same data) would also
    have failed 0 of 40 at no extra time, but it is another statistic (a new ADR); the user chose the nine pairs
    (2026-12-16).
- **Red demonstration:** on the throwaway branch `claude/018-red-demo` (`3b8b5a3`: every lexicon lookup also tries the
  exact form once more), [run 49875724435](https://github.com/AlexLikholay/lang-switcher/actions/runs/49875724435): only
  `Perf gate` failed (9 pairs of 1 round): `lexiconLookup.mean` +41.0 % (every pair +30.6 … +48.2 %), and the typo stage,
  which looks its candidates up, `typoCandidates.en.p99` +54.6 %, `.en.max` +55.5 %, `.uk.p99` +20.6 %; every other job
  green. The branch is left for the user to delete (the session cannot delete remote branches).
- **CI:** [run 49875625668](https://github.com/AlexLikholay/lang-switcher/actions/runs/49875625668) (push) on `6a87710`:
  every job green; `Perf gate` 15.4 min, 9 pairs, highest change +1.5 % (`typoCandidates.en.max`). Locally on the synced
  branch `dotnet build -warnaserror` and `dotnet test`: 3250 tests in 8 projects, none failed or skipped (no .NET code
  changed by this ticket).
  The documented head `f2f8bc3`: [run 49880789724](https://github.com/AlexLikholay/lang-switcher/actions/runs/49880789724), every job green.
- **Open for later tickets:** none; `perf-rate.yml` stays for measuring the gate again (e.g. after moving the reference).
- **Open questions:** none.
