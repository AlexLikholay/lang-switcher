# 006 — Intermittent E2E tracer and other failures on `windows-latest` [cloud]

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

005 measured 92 Windows runs of the test step on unchanged commits (2026-12-09), on the private repository's runners: no E2E
failure. After the repository became public (larger runners: 4 vCPUs instead of 2, and a newer `windows-latest` image),
005's measurement after its change ([run 48336655943](https://github.com/AlexLikholay/lang-switcher/actions/runs/48336655943),
100 Windows runs, artifacts and job summary) found, with the diagnostics below:

| Test | Failed runs | What the run says |
|---|---|---|
| `TracerHostTests.RuddshchAndSpace_OnRussian_BecomesHello_AndTheLayoutSwitchesToUs` | 18 of 100 | The session's only decision took 57–77 ms (0.2–0.4 ms when it passes); the watchdog opened the held boundary at 150 ms (`GateForceOpened`, `NoActionReason.GateTimeout`); the word stayed as typed. All 18 ran beside `Core.Tests` or `Architecture.Tests`; none of the 30 runs with no other project beside it failed |
| `TracerHostTests.GhbdtnRfrTypedFast_BecomesPrivetKak_AndTheLayoutEndsInRussian` | 2 of 100 | The second boundary was held 150 ms and force-opened; injection 47–119 ms, `SwitchUnconfirmed` |
| `TracerHostTests.Latency_OfCorrectionsAndNoActions_IsMeasured` | 1 of 100 | 3 force-openings, one `GateTimeout` |
| `ForegroundProcessWatcherTests.Dispose_EndsTheNotifications` | 2 of 100 | a notification counted after `Dispose` (a defect, or a notification already on its way?) |
| `Core.Tests.EngineTests.EngineWorkAndAwaitedContinuations_RunOnTheEngineThread` | 1 of 100 | "The engine did not stop within 00:00:10." |
| `LanguagePacks.Tests.LexiconTests.ALookup_AllocatesNothing` | 1 of 100 | bytes allocated on the test's thread during the lookups |

With CI as a required check (human task H8), the `RuddshchAndSpace` rate alone makes about one Windows run in five red:
this ticket comes before H8.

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

- The three non-E2E failures above: a cause each, fixed (a defect with a test first).

**Out:** the timing budgets (005).

## References
CLAUDE.md; ARCHITECTURE §5.1 (input gate), §11.3; ADR-0011, ADR-0016, ADR-0020; tickets 005, 012, 015, 026, 041;
`.github/workflows/flake-rate.yml`.

## Projects and interfaces
`tests/LangSwitcher.E2E.Tests` (`TracerSession`, `TracerHostTests`); `src/LangSwitcher.App/Tracer`; `tests/Shared/Desktop`.

## Acceptance criteria
- [ ] Each failure above has a named cause, from its diagnostics where it has them.
- [ ] The repeated runs (`flake-rate.yml`, 100 Windows runs) after the change: none of these tests fails.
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
