# 006 — Intermittent E2E tracer and other failures on `windows-latest` [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` CI runs; a fix in the host's code may need the dev machine) |
| Size | M |
| Status | Done |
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
- [x] Each failure above has a named cause, from its diagnostics where it has them. Named for the E2E failures (another
      project's load) and the watcher (test fault). **Not named** for the engine-stop timeout, the lexicon allocation and the 467 ms
      injection (each 1–2 of 100, not reproduced locally, absent from the third measurement): closed with diagnostics that name
      them if they recur, by the user's decision of 2026-12-09; open in RISKS R22.
- [x] The repeated runs (`flake-rate.yml`, 100 Windows runs) after the change: none of these tests fails. Run 48360297578: no
      failure in 100 Windows and 40 Linux runs (the second measurement, before the diagnostics, had 3).
- [x] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup. No defect found; the
      setup faults (projects beside E2E, the watcher test's count) fixed in the setup.
- [x] No test skipped, retried or loosened.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (for a defect found): no defect; the new `InjectionSent` metric's test failed first
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R22, ticket status, ROADMAP board, ARCHITECTURE test layout, `ci.yml` comments, notes for 075 and 100); commit message references `#006`
- [x] Report: causes, runs, test counts, deferred items, open questions

## Implementation notes (2026-12-09)
- **Causes, from the diagnostics of [run 48336655943](https://github.com/AlexLikholay/lang-switcher/actions/runs/48336655943) (100 `windows-latest` runs):**
  - E2E (`RuddshchAndSpace` 18, `GhbdtnRfrTypedFast` 2, `Latency` 1): **another test project's load beside E2E.Tests.** All 21
    failures ran while `Core.Tests`, `Architecture.Tests` or `EvalHarness.Tests` ran; none of the runs without a neighbour failed.
    `RuddshchAndSpace` is always the process's first E2E test, so its decision is the process's first: 45–105 ms (JIT; 47–58 ms
    with no neighbour, every later decision 0.2–0.4 ms); with the injection it passed the 150 ms watchdog under load. In the two
    others the decisions were fast and the first conversion's injection and switch (46–119 ms and 69–78 ms, `SwitchUnconfirmed`)
    held the second boundary past the watchdog. Fail-open as designed: a setup fault, not a defect. The slow first decision is
    noted for 075 and 100 (warm-up or publish mode).
  - `ForegroundProcessWatcherTests.Dispose_EndsTheNotifications` (2): **test fault.** In both failures the previous test's window
    closed 2 ms before; the foreground change it caused was reported while `Dispose` ran, and the test counted it from its
    subscription. It now counts from `Dispose`'s return, which is the contract.
  - `EngineTests.EngineWorkAndAwaitedContinuations_…` (1): not named. The engine's synchronization context was checked (no lost
    wake-up: every post queues its work before its permit); 75 full `Core.Tests` runs under CPU load in the cloud container did not
    reproduce it. Its timeout message now gives the thread pool's state.
  - `LexiconTests.ALookup_AllocatesNothing` (1): not named; its message now gives the collections during the lookups.
- **Fix:** the desktop session lock becomes the test run lock (`tests/Shared/TestRunLock.cs`, linked into every test project by
  `tests/Directory.Build.props`, the way to hold it by the `TestRunLock` property): every project holds one permit of a session-wide
  semaphore; `Desktop` (Platform.Windows.Tests, LanguagePacks.Tests) also the desktop mutex, as before; `Alone` (E2E.Tests) every
  permit at once or none, so no other project runs beside it. Windows only. Wall time of the Windows test step: E2E (median 23 s)
  no longer overlaps the others.
- **CI:** [run 48347361575](https://github.com/AlexLikholay/lang-switcher/actions/runs/48347361575) at `9927b8d`: both jobs green;
  `windows-latest` 3,029 tests in 11 projects, every E2E test with no other project beside it; `ubuntu-latest` 2,593 in 8.
- **After** ([run 48347379113](https://github.com/AlexLikholay/lang-switcher/actions/runs/48347379113) at `9927b8d`, 100
  `windows-latest` and 40 `ubuntu-latest` runs): E2E 1 failure (was 21), the watcher 0 (was 2), the engine stop 0 (was 1),
  `ubuntu-latest` none. Still failing:
  - `Latency_OfCorrectionsAndNoActions_IsMeasured` 1 of 100, **alone** (no other project): one injection took 467 ms (p50 2.1 ms),
    so the boundary held behind it was force-opened. Cause open: the runner (a VM stall) or something in the injection path.
  - `LexiconTests.ALookup_AllocatesNothing` 2 of 100: 1,248 and 5,616 bytes counted on the test thread, **no** collection during
    the lookups, so not the collector. Cause open (hypothesis: the runtime's tiered compilation on that thread; the lookup itself
    allocates nothing).
  The acceptance criterion "none of these tests fails in 100 runs" is not met yet.
- **Diagnostics for the two open causes** (`e5f3fe1`): the gate records how long Windows took to insert a correction
  (`KeyboardHookMetric.InjectionSent`: the `SendInput` call on the hook thread, the hook's own calls for its events included;
  two `InputGateTests`, red first), and the E2E session's state gives the process's collections and their pause during the
  session; `ALookup_AllocatesNothing` reports, when it fails, the bytes after each of ten batches of 100 lookups and the
  runtime's events on its thread meanwhile (methods compiled, ready-to-run entry points, types loaded, exceptions;
  `TestSupport/RuntimeEventRecorder`, checked with a planted allocation). In the cloud container 300 fresh processes of the
  test's lookups beside lexicon work on other threads never allocated.
- **Third measurement** ([run 48360297578](https://github.com/AlexLikholay/lang-switcher/actions/runs/48360297578) at
  `e5f3fe1`, 100 `windows-latest` and 40 `ubuntu-latest` runs): **no failure** in 303,100 Windows test results. Every E2E
  test ran with no other project beside it. Injection max 16.4 ms (p99 13.4), of it `SendInput` max 8.5 ms; decision p99
  67 ms (the first decision of the process), otherwise under 1 ms; at most 9.6 ms of collection pauses in a session, no
  gen 2 collection. The 467 ms injection and the lexicon allocation did not recur; their causes remain unnamed, and the
  diagnostics above name them if they do. CI: [run 48360299481](https://github.com/AlexLikholay/lang-switcher/actions/runs/48360299481)
  at `e5f3fe1`, both jobs green.
- **Closed** on 2026-12-09 by the user's decision, with the three unnamed causes open in RISKS R22 and their diagnostics in place.
- **Open for later tickets:** 075 and 100: the first decision of a process (45–105 ms on `windows-latest`) is noted there.
  054 / H8: CI as a required check: E2E no longer fails beside other projects; the three unnamed causes are watched.
- **CI of the finished change:** [run 48365100914](https://github.com/AlexLikholay/lang-switcher/actions/runs/48365100914) at
  `5c2acd1`: both jobs green, `ubuntu-latest` 2,593 tests in 8 projects, `windows-latest` 3,031 in 11, none skipped.
