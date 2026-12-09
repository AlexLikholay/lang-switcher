# 005 — Intermittent CI failures: timing budgets and desktop tests [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (the Windows part is diagnosed through `windows-latest` CI runs) |
| Size | M |
| Status | Todo |
| Blocked by | 003 |
| Blocks | — (054 and human task H8 make CI a required merge check: an intermittent red then blocks merges) |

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
- [ ] The flake rate of each test above measured before the change (both runners, ≥ 20 Windows runs), reported.
- [ ] Each one's cause found and named; a real defect fixed with a test that fails before the fix.
- [ ] No threshold raised, no test skipped, deleted or retried; any budget whose assertion moves is agreed with the
      user (ADR where it changes a recorded decision).
- [ ] After the change, the same repeated runs on an unchanged commit: no failure in ≥ 20 runs on each runner.

## Test plan
The repeated CI runs before and after; unit tests for any defect found; the CI log of each run linked in the notes.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (for a defect found)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (`ci.yml` comments, ARCHITECTURE §11, RISKS R22, ticket status, ROADMAP board); commit message references `#005`
- [ ] Report: flake rates before and after, causes, test counts, deferred items, open questions

## Open questions
- Should the unit-level budgets (`PackLoadTimeTests`, `CharModelBenchmarkTests`, `LexiconBenchmarkTests`) stay
  asserted in `dotnet test` (made stable there), or move to the perf job and only be reported in the tests, as the E2E
  latency already is (RISKS R22)? The user decides.
