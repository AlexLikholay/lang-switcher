# 007 — Intermittent Platform.Windows desktop failures since 074 [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` CI runs and `flake-rate.yml`; a fix in the platform's code may need the dev machine) |
| Size | M |
| Status | Done |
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
- [x] The failure rate of both tests is measured on 073's and on 074's merge, and whether 074 raised it is answered: it did not (notes).
- [x] Each failure above has a named cause, from diagnostics where needed: the verifier's cold first read; Windows ignoring
      Alt+Shift after E2E unloaded the Russian layout it had used.
- [x] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup. No defect; both
      setup faults fixed in the setup.
- [x] Repeated runs after the change (`flake-rate.yml`, 100 Windows runs): neither test fails **for the causes named**:
      the hotkey test 0 of 200, the verifier's deadline 0 of 200. **Not met in full:** `CyrillicText(richEdit: True)` failed
      1 of 100 in each of two measurements for a third cause (no readable classification within 5 s after the hang test),
      seen before 074 too; closed so by the user's decision of 2026-12-12, the cause moved to ticket 008.
- [x] No test skipped, retried or loosened.

## Test plan
`flake-rate.yml` runs before and after; the new diagnostics in the TRX of each failure.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first (for a defect) and observed failing for the right reason: no defect found
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop` (CI below)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board, RISKS R22, notes for 075 and 100, ticket 008); commit message references `#007`
- [x] Report: what was done, the measurements, deferred items, open questions

## Implementation notes (2026-12-12)
- **Tooling:** `flake-rate.yml` takes `commit` (a full SHA, built and tested with the workflow's own steps), `project` and
  `filter` (one test project, narrowed), and `before` / `before-filter` (another project's tests first, in the same
  session). Runs on demand get a concurrency group of their own.
- **Did 074 raise the rate? No.** `flake-rate` on `windows-latest`, 100 runs each:

  | Measured | Switch-hotkey test | `CyrillicText` Edit / RichEdit |
  |---|---|---|
  | 073's merge `ea72a84`, `Platform.Windows.Tests` alone ([48893132863](https://github.com/AlexLikholay/lang-switcher/actions/runs/48893132863)) | 0 | 3 / 4 |
  | 074's merge `b81009b`, alone ([48893135635](https://github.com/AlexLikholay/lang-switcher/actions/runs/48893135635)) | 0 | 6 / 3 |
  | 074 + diagnostics `6a8e8e3`, alone ([48893247952](https://github.com/AlexLikholay/lang-switcher/actions/runs/48893247952)) | 0 | 8 / 5 |
  | 073's merge, solution ([48909526310](https://github.com/AlexLikholay/lang-switcher/actions/runs/48909526310)) | 22 | 5 / 4 |
  | 074 + diagnostics `1431096`, solution ([48909524311](https://github.com/AlexLikholay/lang-switcher/actions/runs/48909524311)) | 23 | 8 / 2 |

  Both tests failed as often before 074; the eight green runs of 071–073 were luck (0.78⁸ ≈ 0.14 for the hotkey test).
  Other tests that fail now and then, on 073 as on 074: `WindowsSelectionReaderTests.ASelectionOverLines_KeepsItsLineBreaks`
  (1–7 %), `FocusSchedulingTests.WithoutUia_…` (1–3 %), `WindowsClipboardBridgeTests.TheSelection_IsCopied_…(richEdit: True)`
  (1–3 %), `ClipboardBridgeTests.ASynthesizedFormat_IsNotWrittenBack` (0–7 %, project alone only), the hang tests (1–2 %).
- **The verifier test: cause named, a setup fault.** In 17 of 17 failures with diagnostics the first verification found the
  UIA thread free, its read outlived the 30 ms deadline (`DeadlinePassed`), and the two after it were `Busy`. Timed reads
  (`1431096`): the first successful read through a control's text path in the test process took 30.7–58.3 ms (RichEdit's
  own provider in `CyrillicText(richEdit: True)`, UIA's Win32 Edit proxy in `CyrillicText(richEdit: False)`, the first
  tests after the hang test, which never completes a read), every later one 3–5 ms. `ASelectionOverLines` is the first
  selection read and fails the same way (`null`). The busy-flag race between a classification's publication and the UIA
  thread freeing itself was ruled out (the thread was free when asked). Fix (`275b031`): each verifier and selection test
  reads its Edit control once on a provider of its own before it measures (`UiaReadWarmUp`); the deadline and the measured
  provider's diagnostics are unchanged. The product's first verification after it starts would be `Unavailable` (fail-safe:
  no conversion): noted for 075 and 100.
- **The switch-hotkey test: the disturbing tests found, the mechanism in Windows not yet.** Diagnostics: the test window has
  the foreground and the focus, receives Alt↓ Shift↓ Shift↑ Alt↑, no key is down, `HKCU\Keyboard Layout\Toggle` has no
  values (Windows' default Alt+Shift), US and Russian are listed, and the thread stays on US for 5 s: Windows did not act on
  the hotkey. It fails only after E2E.Tests ran in the same session (23 of 76 solution runs with E2E before
  Platform.Windows.Tests, 0 of 24 with E2E after; 0 of 300 with the project alone). Bisected with `before`, 40 runs each, the
  hotkey test alone after: nothing 0, all of E2E 15, either half 7; one test each: `SmokeTests` 0, `HelloAndSpace…` 0,
  `InAProcessThatIsNot…` 0, `GhbdtnAndSpace_BecomesPrivet…` 0, `RuddshchAndSpace_OnRussian…` 9,
  `AWordTypedSlowly_AfterAWordTypedOnRussian…` 13, `GhbdtnAndSpace_InAControlOnAThreadOfItsOwn…` 13. What the three have in
  common and the others lack: they activate Russian on a test window's thread with `ActivateKeyboardLayout` (`ActivateLayout`
  / `ActivateEditLayout`), a layout E2E loaded with `KLF_NOTELLSHELL` and unloads at the end.
- **The trigger: E2E unloading Russian.** No difference in the user's settings between passing and failing runs (40 runs
  after `AWordTypedSlowly_AfterAWordTypedOnRussian…`, 4 failed: `Preload` `1=00000409`, no substitutes, languages `en-US`
  in all), so the state is Windows' own, not the registry's. Two experiments (commits on this branch, each reverted at once),
  80 runs each, the hotkey test after that E2E test: E2E leaving Russian loaded at the end
  ([48933812009](https://github.com/AlexLikholay/lang-switcher/actions/runs/48933812009), `1b46e53`) **0 of 80**; switching
  to Russian by request instead of `ActivateKeyboardLayout`, still unloading it
  ([48933952718](https://github.com/AlexLikholay/lang-switcher/actions/runs/48933952718), `e9c1a66`) 8 of 80. After an E2E
  process unloaded the Russian layout it had loaded (`KLF_NOTELLSHELL`) and used, Windows sometimes ignores Alt+Shift in a
  later process that loads it again. How Windows keeps that state is not known.
- **After the warm-up** ([48935058947](https://github.com/AlexLikholay/lang-switcher/actions/runs/48935058947), `d85e3a3`,
  solution, 100 `windows-latest` runs): `CyrillicText` and the other verifier tests with results **0 of 100** (were 9–10),
  `ASelectionOverLines` 0 (was 1–2); still failing: the switch-hotkey test 27 (not fixed yet), `AWindowThatHangs…` 2 (1–2
  before, its window not classified in time), `ASynthesizedFormat_IsNotWrittenBack` 2, `AFocusChangeWithoutAWinEvent…` 1.
- **Fix of the switch-hotkey test (decision of the user, 2026-12-12):** `TracerSession` keeps a Russian layout it loaded
  until the Windows session ends (where Russian is installed, as on the dev machine, nothing changes; the CI runner's session
  ends with its job). The experiment above had 0 of 80 that way.
- **After both fixes** ([48939935898](https://github.com/AlexLikholay/lang-switcher/actions/runs/48939935898), `cc94443`,
  solution, 100 `windows-latest` and 40 `ubuntu-latest` runs): the switch-hotkey test **0 of 100** (was 22–27).
  `CyrillicText(richEdit: True)` 1 of 100, in another way, seen before the fixes too (1–3 of 100 in the verifier tests and
  the hang test): the Edit control was not classified as readable within 5 s, here by the warm-up's provider, in the test
  right after the hang test. Its message now gives the foreground and focus, the UIA thread's state and the provider's
  diagnostics (`FocusClassificationWait`). Others, as on 073: `TheSelection_IsCopied…(richEdit: True)` 2,
  `ASynthesizedFormat…` 1, `WithoutUia…` 1, `AFocusWhoseSelectionCannotBeRead…` 1; `ubuntu-latest` `ALookup_AllocatesNothing`
  1 of 40 (R22, ticket 006). CI [48939937906](https://github.com/AlexLikholay/lang-switcher/actions/runs/48939937906) on
  `cc94443`: every job green.
- **With the classification diagnostics** ([48942217023](https://github.com/AlexLikholay/lang-switcher/actions/runs/48942217023),
  `1036734`, solution, 100 `windows-latest` runs): the switch-hotkey test 0, no verifier deadline failure (0 of 200 since the
  warm-up). Two runs failed in the classification wait, the third cause (CI [48942218587](https://github.com/AlexLikholay/lang-switcher/actions/runs/48942218587): every job green):
  - `CyrillicText(richEdit: True)`, right after the hang test: the snapshot is the Edit control's but without text
    capabilities, after 5 failed UIA reads and one deadline (classification 735 ms); foreground and focus are the test
    window's, the UIA thread idle. UIA's reads failed for a while after the window that hung, and the provider classifies a
    focus once (by design: no capability, nothing verified), so the test's 5 s wait ends without a readable snapshot.
  - `AWindowThatHangs…` itself: the snapshot is another window's (classification 2,101 ms, one failed read, one
    deadline) while the test window has the foreground and its Edit control the focus. Not explained yet.
  Seen 1–3 of 100 before the fixes too, on 073 as well. Others, as on 073: `TheSelection_IsCopied…(richEdit: True)` 3,
  `WithoutUia…` 2.
- **Closed** on 2026-12-12 by the user's decision; the classification failures and the other intermittent tests are
  ticket 008.
- **Open for later tickets:** 075 and 100: the first verification (and selection read) of a process reads cold, 30–58 ms
  on `windows-latest`, past the 30 ms deadline: `Unavailable`, no conversion (fail-safe); noted there. 008: the rest.
- **Tests:** `Platform.Windows.Tests` 638, unchanged in number (diagnostics and setup only; `UiaReadWarmUp`,
  `FocusClassificationWait` added as test support); E2E.Tests 16.
- **CI of the finished change:** [run 48955909429](https://github.com/AlexLikholay/lang-switcher/actions/runs/48955909429)
  at `83aa310`: every job green (the five quality gates and the perf gate); `windows-latest` 3,528 tests in 11 projects,
  `ubuntu-latest` 2,807 in 8, none failed or skipped.
