# 006 — Intermittent E2E tracer failures on `windows-latest` [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` CI runs; a fix in the host's code may need the dev machine) |
| Size | M |
| Status | Todo |
| Blocked by | 005 |
| Blocks | — (054 and human task H8 make CI a required merge check) |

## Goal
Split from ticket 005 (decision of 2026-12-09): the E2E tracer tests fail now and then on `windows-latest` with no change to
what they test, and nothing in their output says why. Find the cause of each failure from the content-free diagnostics
005 added, and fix it: in the tests' setup if the setup is wrong, in the code (with a test that fails before the fix) if
it is a defect. A late decision lets a key through by design (fail-open); a test that expects a conversion must then not
depend on the runner's load, or say so.

## Evidence
From ticket 005 (`docs/plan/tickets/005-flaky-ci-tests.md`):

| Run | Test | Failure |
|---|---|---|
| [47524832973](https://github.com/AlexLikholay/lang-switcher/actions/runs/47524832973) (`master`) | `TracerHostTests.RuddshchAndSpace_OnRussian_BecomesHello_AndTheLayoutSwitchesToUs` | `руддщ ` stayed as typed |
| [47381695963](https://github.com/AlexLikholay/lang-switcher/actions/runs/47381695963) | `TracerHostTests.Latency_OfCorrectionsAndNoActions_IsMeasured` | one `ghbdtn` let through (a held boundary delayed past the 150 ms watchdog by the lexicon benchmark beside it; 041 made LanguagePacks.Tests take the desktop session lock) |
| [47368048835](https://github.com/AlexLikholay/lang-switcher/actions/runs/47368048835) | `TracerHostTests.WhenADecisionFaults_…` | "The host did not arm the gate for the test window." |

005 measured 92 Windows runs of the test step on unchanged commits (2026-12-09): no E2E failure. The rate is under about
3 % per run, too low to catch on demand at the CI minutes one measurement costs.

Since 005 every tracer session writes its state to the test's output when it ends, and a session whose gate was never
armed puts it into its failure message: whether the test window has the foreground and which process does, whether the
gate is armed and the engine runs, the layouts of the window's threads and the current one, and the latency log's summary
(held closings, decisions, injections, `GateForceOpened` for the watchdog's openings). The TRX of every CI run holds it.

## Scope
**In**
- Watch CI: when an E2E test fails, read the session's state from the run's `test-results-windows-latest` TRX and name the
  cause (watchdog opening under load, gate not armed because the foreground was elsewhere, the layout read before the
  activation took effect, …).
- Add diagnostics where a failure leaves the cause open (content-free, ADR-0011).
- Fix the cause; a defect gets a test that fails before the fix (ARCHITECTURE §11.3 layers: Core replay first where it
  can show it).
- No retry, no skip, no loosened timeout or watchdog (CLAUDE.md); a change to the watchdog's 150 ms is an ADR.

**Out:** the timing budgets (005).

## References
CLAUDE.md; ARCHITECTURE §5.1 (input gate), §11.3; ADR-0011, ADR-0016, ADR-0020; tickets 005, 012, 015, 026, 041;
`.github/workflows/flake-rate.yml`.

## Projects and interfaces
`tests/LangSwitcher.E2E.Tests` (`TracerSession`, `TracerHostTests`); `src/LangSwitcher.App/Tracer`; `tests/Shared/Desktop`.

## Acceptance criteria
- [ ] Each E2E failure seen in CI since 005 has a named cause from its diagnostics (or the ticket records that none
      recurred in the runs watched, with their count).
- [ ] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup.
- [ ] No test skipped, retried or loosened.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (for a defect found)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R22, ticket status, ROADMAP board); commit message references `#006`
- [ ] Report: causes, runs, test counts, deferred items, open questions
