# 007 — Intermittent Platform.Windows desktop failures since 074 [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` CI runs and `flake-rate.yml`; a fix in the platform's code may need the dev machine) |
| Size | M |
| Status | Todo |
| Blocked by | 006 |
| Blocks | — (CI must be green on `master`; human task H8 makes it a required merge check) |

## Goal
Since ticket 074 two `RequiresDesktop` tests of `Platform.Windows.Tests`, from tickets 071 and 073, fail now and then on
`windows-latest`, and once on `master` after 074's merge. Nothing in their output says why. Find out whether 074 raised
their failure rate, name the cause of each failure, and fix it: in the tests' setup if the setup is wrong, in the code
(with a test that fails before the fix) if it is a defect. Opened on 2026-12-11 at the user's request after 074's merge.

## Evidence
Every Windows job of `CI` since ticket 071 (2026-12-10) passed until 074's commits; of the six Windows jobs on 074's
code, three failed, each with one test (the other 637 of `Platform.Windows.Tests` and every other project passed):

| Run (attempt) | Commit | Test | Failure |
|---|---|---|---|
| [48886541760](https://github.com/AlexLikholay/lang-switcher/actions/runs/48886541760) (1, `pull_request`) | `653e773` | `WindowsLayoutServiceTests.TheUsersSwitchHotkey_IsReportedAsTheUsers_AndTheServicesOwnSwitchIsNot` | `TimeoutException`: Alt+Shift injected as test input reached the source as four keystrokes (Alt↓ Shift↓ Shift↑ Alt↑, passed by the gate), but no `LayoutChanged` came within 5 s: Windows did not switch the window's thread, or the service did not see it |
| 48886541760 (2) | `653e773` | `WindowsTextVerifierTests.CyrillicText_IsReadExactly(richEdit: False)` | `Unavailable` instead of `Ok` at line 60: the first verification of `руддщ` missed the verifier's 30 ms deadline |
| 48886541760 (3) | `653e773` | — | green |
| [48886534601](https://github.com/AlexLikholay/lang-switcher/actions/runs/48886534601) (`push`) | `653e773` | — | green |
| [48885191424](https://github.com/AlexLikholay/lang-switcher/actions/runs/48885191424) (`push`) | `bb1a4ae` | — | green |
| [48889423076](https://github.com/AlexLikholay/lang-switcher/actions/runs/48889423076) (`master`, the merge `b81009b`) | `b81009b` | `WindowsTextVerifierTests.CyrillicText_IsReadExactly(richEdit: False)` | as attempt 2 |

Before 074: the Windows jobs of 071, 072 and 073 (at least 8 runs from 2026-12-10 to 2026-12-11, `48663522919` to
`48821937560`) had no failure. Each job ran on another runner; `runnervm97w80` in the TRX file names is the image's host
name, the same on every runner, not one machine.

What 074 changed around these tests (`Platform.Windows.Tests`, all in this project's run, which runs alone, ticket 071):
`InputGate` gained chords, the mask key and the key capture (inactive in these tests: no binding, no capture); new tests
run before or beside them: `InputGateHotkeyTests` (unit), `HotkeyRegistrationTests` (no collection: `RegisterHotKey` of
Ctrl+Alt+Shift+F24 and Ctrl+Alt+Shift+Pause on threads of their own, in the parallel phase, before the two collections
that disable parallelization) and `WindowsHotkeyTests` (`KeyboardInputCollection`: a Ctrl chord with the mask key `E8`,
Pause swallowed, a capture of Right Ctrl). The verifier test has no keyboard source. Three failures in six is the signal;
a cause is not shown yet.

## Scope
**In**
- Measure first: `flake-rate.yml` (Windows only, `Platform.Windows.Tests` alone if a filter input is added) on 073's merge
  `ea72a84` and on 074's merge `b81009b`, the same number of runs each, to tell whether 074 raised the rate of either
  test, and which tests fail at all.
- If it did: find which part (a new test leaving state behind, the time the project now takes, the gate's new path), for
  example by measuring 074's merge with the new test classes left out one at a time on a throwaway branch.
- Make each failure report its cause (content-free, ADR-0011): the switch test the window's foreground and focus, the
  thread's layout before and after, the service's reads; the verifier test the time each verification took and what the
  UIA thread was doing.
- Fix the cause; a defect gets a test that fails before the fix.
- No retry, no skip, no loosened timeout or deadline (CLAUDE.md); the verifier's 30 ms is ADR-0032's.

**Out:** the E2E tracer failures (006, done); the timing budgets (005, done).

## References
CLAUDE.md; ARCHITECTURE §4.1, §5.5 (verification, layout changes), §11.3; ADR-0011, ADR-0020, ADR-0032, ADR-0040;
tickets 005, 006, 071, 073, 074; RISKS R22; `.github/workflows/flake-rate.yml`.

## Projects and interfaces
`tests/LangSwitcher.Platform.Windows.Tests` (`WindowsLayoutServiceTests`, `WindowsTextVerifierTests`, `HotkeyRegistrationTests`,
`WindowsHotkeyTests`); `src/LangSwitcher.Platform.Windows` if a defect; `.github/workflows/flake-rate.yml`.

## Acceptance criteria
- [ ] The failure rate of both tests is measured on 073's and on 074's merge, and whether 074 raised it is answered.
- [ ] Each failure above has a named cause, from diagnostics where needed.
- [ ] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup.
- [ ] Repeated runs after the change (`flake-rate.yml`, 100 Windows runs): neither test fails.
- [ ] No test skipped, retried or loosened.

## Test plan
`flake-rate.yml` runs before and after; the new diagnostics in the TRX of each failure.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first (for a defect) and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board, RISKS R22); commit message references `#007`
- [ ] Report: what was done, the measurements, deferred items, open questions
