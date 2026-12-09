# 005 — Intermittent CI failures: timing budgets and desktop tests [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (the Windows part is diagnosed through `windows-latest` CI runs) |
| Size | M |
| Status | Done |
| Blocked by | 003 |
| Blocks | 006; — (054 and human task H8 make CI a required merge check: an intermittent red then blocks merges) |

## Goal
CI is red only when the code is wrong. Today a commit that changes nothing a test measures fails now and then,
mostly on `windows-latest`, and the run is green again on the next push. That trains everyone to ignore red runs,
which is exactly what a quality gate (054) must not do. Find out why each of these tests is unstable, and make it
stable without loosening a threshold, skipping a test or retrying it blindly (CLAUDE.md).

## Evidence (found on 2026-12-09, ticket 058's session)
Every failed CI run of the repository up to then was read (`gh api …/actions/runs?status=failure`). Apart from the
red runs a change caused and fixed itself, these failed with no change to what they test:

| Run | Commit | Runner | Test | Failure |
|---|---|---|---|---|
| [48289334159](https://github.com/AlexLikholay/lang-switcher/actions/runs/48289334159) | `079b946` (058, a docs-only commit; the pull-request run of the same commit passed) | windows-latest | `LanguagePacks.Tests.PackLoadTimeTests.OpeningATenMegabytePack_AndResolvingItsSections_TakesLessThan50Ms` | median 51.08 ms against 50 (min 16.33, max 98.57, 10 runs) |
| [47524832973](https://github.com/AlexLikholay/lang-switcher/actions/runs/47524832973) | `be516d1` (**`master`**; no later commit touched E2E, App or Platform.Windows) | windows-latest | `E2E.Tests.TracerHostTests.RuddshchAndSpace_OnRussian_BecomesHello_AndTheLayoutSwitchesToUs` | `руддщ ` stayed as typed |
| [47381695963](https://github.com/AlexLikholay/lang-switcher/actions/runs/47381695963) | `4a7c20a` (041) | windows-latest | `E2E.Tests.TracerHostTests.Latency_OfCorrectionsAndNoActions_IsMeasured` | one `ghbdtn` let through: the 5M-form lexicon benchmark beside it delayed a held boundary past the 150 ms watchdog; 041 made LanguagePacks.Tests take the desktop session lock (comment in `ci.yml`) |
| [47368048835](https://github.com/AlexLikholay/lang-switcher/actions/runs/47368048835) | `412d286` (031) | windows-latest | `E2E.Tests.TracerHostTests.WhenADecisionFaults_…` | "The host did not arm the gate for the test window." |
| [48148801452](https://github.com/AlexLikholay/lang-switcher/actions/runs/48148801452) | `98d2235` (055) | windows-latest | `EvalHarness.Tests.PerfCliTests.Perf_WritesEveryMetric_…` | fixed in 055: Windows trimmed the working set while the packs loaded, so the memory metric was negative |

Seen only in the cloud container, in many sessions (tickets 044, 046, 058):
`CharModelBenchmarkTests.AQuery_TakesAtMost20MicrosecondsAtP99` (p99 21–34 µs against 20) and `PackLoadTimeTests`
(51.9 ms against 50), passing when run alone; on 2026-12-09 the cause was the Roslyn compiler server still compiling
after a build.

Two causes stand out:
1. **Wall-clock budgets asserted inside ordinary test projects** that `dotnet test` runs in parallel on a 2-vCPU
   shared runner: `PackLoadTimeTests` (median < 50 ms), `CharModelBenchmarkTests` (p99 ≤ 20 µs),
   `LexiconBenchmarkTests` (p99 ≤ 10 µs), `WindowsKeyboardSourceTests` (p99 < 0.5 ms), `WindowsLayoutServiceTests`
   (assertions on how long a switch took). The ARCHITECTURE §11.2 budgets are right; where and how they are measured
   is the problem (RISKS R22). Ticket 053 already moved the perf benchmarks of the real packs into `eval perf`, a
   process of its own after the tests, with rounds and a baseline; the unit-level budgets above were left where they were.
2. **Desktop tests on the hosted Windows runner** (E2E tracer, `RequiresDesktop`): a word is sometimes left as typed
   or the gate is not armed for the test window. The tracer fails open by design (a late decision lets the key through),
   so on a loaded runner a test meant to see a conversion sees none. Whether the cause is CPU starvation, focus, or a
   race in the tests' own setup is not known.

## Scope
**In**
- Measure the flake rate first: run the whole test step repeatedly on both runners (a `workflow_dispatch` job with a
  run count, or a matrix of repeats) on an unchanged commit, and record per test how often it fails. Done when each
  test above has a measured failure rate (at least 20 Windows runs).
- **Timing budgets:** for each asserted wall-clock budget, find what makes it noisy (parallel test projects, the
  compiler server, the first run's JIT, the runner's CPU) and make the measurement stable: e.g. run these tests in a
  collection of their own, not in parallel with other projects, after a warm-up; or move the assertion to the perf job
  of 053/054 (`eval perf`, rounds, a baseline) and keep only a report in the unit test. **Never raise a budget.** Moving
  an assertion out of `dotnet test` changes where a budget is gated (ADR-0015, R22): propose it to the user, with an
  ADR if it changes a recorded decision.
- **Desktop tests:** for each E2E or `RequiresDesktop` failure above, find its cause from the tests' output (add
  content-free diagnostics where they are missing: which step timed out, the gate's state, the foreground window, how
  late the decision was) and fix the cause, in the tests' setup or in the code. If the cause is a real defect (a race
  in arming the gate, for example), it is a bug, not a flake: fix it with a test.
- No automatic retry of failed tests (it hides real failures, and a gate with retries is a looser gate): only with
  the user's decision and an ADR.

**Out:** the quality gates themselves (054); the perf baseline (053, 054).

## References
CLAUDE.md (hard rules, commands); ARCHITECTURE §11.2, §11.3; ADR-0015, ADR-0020; RISKS R22; tickets 003, 011, 015,
041, 053, 055; `.github/workflows/ci.yml` (the comments on `RequiresDesktop` and the desktop session lock).

## Projects and interfaces
`.github/workflows/ci.yml`; `tests/LangSwitcher.LanguagePacks.Tests` (`PackLoadTimeTests`, `CharModelBenchmarkTests`,
`LexiconBenchmarkTests`); `tests/LangSwitcher.E2E.Tests` (`TracerHostTests`, `TracerSession`);
`tests/LangSwitcher.Platform.Windows.Tests` (`WindowsKeyboardSourceTests`, `WindowsLayoutServiceTests`);
`tests/Shared/Desktop`.

## Acceptance criteria
- [x] The flake rate of each test above measured before the change (both runners, ≥ 20 Windows runs), reported: 92 Windows
      and 27 Linux runs (notes).
- [x] Each one's cause found and named; a real defect fixed with a test that fails before the fix. Timing budgets: named,
      no defect (notes). E2E: no failure in 92 runs, so no cause can be named yet; diagnostics added, the cause is ticket
      006 (split, decision of 2026-12-09).
- [x] No threshold raised, no test skipped, deleted or retried; any budget whose assertion moves is agreed with the
      user (ADR where it changes a recorded decision). No assertion moved: the budgets stay in `dotnet test` (decision of
      2026-12-09); their statistic is the median of five rounds.
- [x] After the change, the same repeated runs on an unchanged commit: no failure in ≥ 20 runs on each runner. For the
      timing budgets, 0 failures in 100 `windows-latest` and 40 `ubuntu-latest` runs. Not for every test: the E2E tracer
      tests and three others failed on `windows-latest` (notes); they are ticket 006's, by the split of 2026-12-09.

## Test plan
The repeated CI runs before and after; unit tests for any defect found; the CI log of each run linked in the notes.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (for a defect found): no defect found; the timing tests failing before the change, in CI and in the cloud container, are the red side
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (`ci.yml` comments, ARCHITECTURE §11, RISKS R22, ticket status, ROADMAP board); commit message references `#005`
- [x] Report: flake rates before and after, causes, test counts, deferred items, open questions

## Open questions
- ~~Should the unit-level budgets stay asserted in `dotnet test` (made stable there), or move to the perf job?~~ They
  stay, made stable: decision of the user, 2026-12-09.

## Implementation notes (2026-12-09)
- **Measuring** (`.github/workflows/flake-rate.yml`): the build and test steps of `ci.yml`, repeated per runner (a
  planning job builds the matrix: by default 100 `windows-latest` and 40 `ubuntu-latest` runs; `workflow_dispatch` takes
  other counts), and a report job that lists every failed test per runner with its message's first line, and every
  run's measurement of the timing tests. It runs on demand from `master` and on a push that changes the file. Twenty
  runs per runner were the ticket's minimum; the user decided on about 100 Windows runs per measurement, since 20 cannot
  see a rate of a few percent.
- **Before, on unchanged test code:**
  - [Run 48320139180](https://github.com/AlexLikholay/lang-switcher/actions/runs/48320139180) at `e95d4ee`: 20 + 20 runs,
    no failure. The CI run of the same commit, [48320139025](https://github.com/AlexLikholay/lang-switcher/actions/runs/48320139025),
    failed on Windows: `PackLoadTimeTests` median 59.13 ms (min 15.18, max 226.62).
  - [Run 48322859695](https://github.com/AlexLikholay/lang-switcher/actions/runs/48322859695) at `c20ddd0`: 71 Windows and
    7 Linux runs had results before the account's Actions spending limit stopped the other jobs (they never started;
    the report job neither, so its report was made from the downloaded artifacts with the same script).
    `CharModelBenchmarkTests` failed once on Windows (run 54, p99 32.2 µs).
  - Together: **`windows-latest` 92 runs: `CharModelBenchmarkTests` 1, `PackLoadTimeTests` 1, every other test 0 (E2E
    included). `ubuntu-latest` 27 runs: none.** Measured on Windows: character-model p99 min 6.9, median 10.2, p90 11.9,
    max 32.2 µs; pack load median min 8.7, median 12.0, p90 16.4, max 47.9 ms (and 59.1 in the CI run); lexicon p99 at
    most 4.6 µs; hook callback p99 at most 130 µs (budget 500).
  - In the cloud container the full `dotnet test` failed 3 of 3 times (`CharModelBenchmarkTests`, p99 30.7–32.8 µs),
    also with the projects run one after another (`-m:1`, 3 of 4). The project alone gave p99 10–26 µs; no garbage
    collection and no allocation during the timed loop, and the process's CPU time equalled the wall time: the slow
    queries are slow executions (the memory hierarchy under a neighbour's load), not preemption.
- **Cause** of the timing failures: a single measurement taken beside other load. In the same process, xUnit ran the
  timing tests in parallel with the rest of LanguagePacks.Tests, the 5M-form lexicon build included; `dotnet test` ran
  the other test projects alongside. One window of load decided the one value held to the budget.
- **Fix** (budgets unchanged): `PackLoadTimeTests`, `CharModelBenchmarkTests` and `LexiconBenchmarkTests` are in
  `TimingCollection` (no parallelization: xUnit runs it after the project's parallel collections, one test at a time),
  and each measures `Rounds.Count` = 5 rounds of its unchanged workload and holds the median of the rounds' statistic
  (p99, median) to its budget, as `eval perf` does (ticket 053); every round is printed. After the change, in the cloud
  container: the full `dotnet test` 8 of 8 green (2,593 tests), p99 9.7–11.6 µs, pack load 6.9–10.4 ms.
- **Not changed:** `WindowsKeyboardSourceTests` (hook callback p99 ≤ 130 µs in 92 runs against 0.5 ms) and
  `WindowsLayoutServiceTests` (in a collection without parallelization since 013; no failure in 92 runs).
- **Desktop tests:** no E2E failure in 92 Windows runs, so their cause cannot be named from a run yet. Every tracer
  session now writes its content-free state to the test's output when it ends, and a session whose gate was never armed
  puts it in its failure: whether the test window has the foreground and which process does, armed, the engine's run,
  the layouts of the window's threads and the current one, and the latency log's summary. Ticket 006 (split by the
  user's decision) finds the cause from it.
- **The repository became public on 2026-12-09** (the user's decision, after an audit of the history found no secret):
  the measurement before ran out of the private repository's Actions minutes. Public repositories get larger standard
  runners (GitHub's documentation: 4 vCPUs instead of 2), and the `windows-latest` image moved from 20261129.326 to
  20261207.335 between the measurements, so before and after differ in the runner too, not only in the change. The
  local runs in the cloud container (3 of 3 red before, 8 of 8 green after, same machine) are the evidence that is the
  change's alone.
- **After** ([run 48336655943](https://github.com/AlexLikholay/lang-switcher/actions/runs/48336655943) at `175f1b1`, 100
  `windows-latest` and 40 `ubuntu-latest` runs): the three timing tests never failed. Windows: character-model p99
  (median of the rounds) min 3.7, median 6.9, p90 8.7, max 13.0 µs (budget 20); pack load min 7.6, median 10.4, p90 12.6,
  max 15.4 ms (budget 50); lexicon p99 at most 2.2 µs (budget 10); hook callback p99 at most 183 µs (budget 500). Linux:
  at most 7.7 µs, 8.3 ms, 1.7 µs. `ubuntu-latest` had no failure at all.
- **Other failures in the same runs** (`windows-latest`, out of this ticket's timing part; ticket 006 takes them):
  `TracerHostTests.RuddshchAndSpace_…` 18 of 100, `GhbdtnRfrTypedFast_…` 2, `Latency_…` 1;
  `ForegroundProcessWatcherTests.Dispose_EndsTheNotifications` 2; `EngineTests.EngineWorkAndAwaitedContinuations_…`
  1 ("The engine did not stop within 00:00:10"); `LexiconTests.ALookup_AllocatesNothing` 1. The E2E sessions' state
  names the E2E cause: in each `RuddshchAndSpace` failure the session's only decision took 57–77 ms (0.2–0.4 ms when it
  passes), the watchdog opened the held boundary at 150 ms (`GateForceOpened` 1, `NoActionReason.GateTimeout`), and the
  word stayed as typed (fail-open). All 18 failures ran while `Core.Tests` or `Architecture.Tests` ran beside it; none of
  the 30 runs where no other project ran beside it failed. Before, on the smaller runners, the test overlapped another
  project in 2 of 71 runs.
- **CI:** [run 48336655395](https://github.com/AlexLikholay/lang-switcher/actions/runs/48336655395) at `175f1b1`: both
  jobs green.
- **CI of the finished change:** [run 48341723687](https://github.com/AlexLikholay/lang-switcher/actions/runs/48341723687)
  at `a49f457`: both jobs green, `ubuntu-latest` 2,593 tests in 8 projects, `windows-latest` 3,029 in 11, none skipped.
