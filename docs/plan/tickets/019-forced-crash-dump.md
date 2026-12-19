# 019 — A forced crash sometimes leaves a dump in `CrashDumps` [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails (CI stability, as 005–009, 018) |
| Environment | `cloud` (measured through CI runs on `windows-latest`) |
| Size | M |
| Status | Done |
| Blocked by | 090 |
| Blocks | 104 (what the release notes or the privacy statement say about dumps); CI must be green on `master` |

## Goal
`AppProcessTests.AForcedCrash_LeavesNoDump_AndACrashRecordWithoutTheMessage` (ticket 090, ADR-0029) fails now and then on
`windows-latest`. Its first failure that names the file shows a **memory dump of the app** written by the crash. A dump
can hold typed text (ADR-0029, RISKS R18, impact H), so this is a possible privacy defect, not only a flaky test. Opened on
2026-12-19 by the user's decision, after `master` failed at ticket 090's merge. Name why a dump is written, why only
sometimes, and what the app (or the documentation) does about it, **without weakening the test**.

## Evidence
| Run | Commit | Result |
|---|---|---|
| [flake-rate 50172413971](https://github.com/AlexLikholay/lang-switcher/actions/runs/50172413971) | `206c467` | 4 of 100 `windows-latest` runs failed: files of ours written since the start under the WER folders or `CrashDumps`, not named (090's notes) |
| [flake-rate 50177889336](https://github.com/AlexLikholay/lang-switcher/actions/runs/50177889336) | `2ed790b` | 0 of 50 (the assertion now lists each file and its size) |
| [CI 50177839781](https://github.com/AlexLikholay/lang-switcher/actions/runs/50177839781) (push) | `2ed790b` | passed |
| [CI 50183950358](https://github.com/AlexLikholay/lang-switcher/actions/runs/50183950358) (push, `master`, job `Build and test (windows-latest)`) | `c0567c8` (merge of #75) | **failed**: `Files written since the start: C:\Users\runneradmin\AppData\Local\CrashDumps\LangSwitcher.App.exe.7084.dmp (3473927 bytes).` Exit code `0x80131623` (`COR_E_FAILFAST`, the app's `Environment.FailFast`). Runner image `windows-2025-vs2026` 20261213.340.1. Every other test passed (4051 of 4052). |
| [flake-rate 50183950502](https://github.com/AlexLikholay/lang-switcher/actions/runs/50183950502) | `c0567c8` | the crash test passed in 100 of 100 `windows-latest` runs (one run failed on an unrelated test, `WindowsSelectionReaderTests.ASelectionOverLines_…`: a 29.2 ms gen 0 collection in the test process during the read, RISKS R22) |

So far: 5 failures in about 250 `windows-latest` runs, the one named a 3.4 MB `<exe>.<pid>.dmp` in
`%LOCALAPPDATA%\CrashDumps`. That folder and name are the defaults of WER's `LocalDumps`
(`HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps`), which Windows documents apart from the rest of WER;
090 recorded that `WerAddExcludedApplication` may not stop them (known limitation, left for 104). What does not fit that
explanation: if `LocalDumps` were set on the runner, every run would leave a dump, not about 2 %. Not yet known: whether
`LocalDumps` is set on the image, whether PID 7084 was the app's, and what else could write that file (WerFault's queued
processing, the .NET runtime's own dump settings, an exclusion that is not yet in effect when the crash comes).

## Scope
**In**
- Read the runner's settings in a CI step (content-free, no secrets): the `LocalDumps` key and its per-application subkeys
  (HKLM, and the per-user key under HKCU), WER's own settings (`Disabled`, `DontShowUI`, the queue and consent values), the
  `DOTNET_DbgEnableMiniDump` / `COMPlus_DbgEnableMiniDump` environment variables of the job, and the excluded applications
  of the current user at the moment of the crash.
- In the test, log the app's PID and, on a failure, whether the dump's name carries it; record when the dump was written
  against the process's exit (before, or after the test's scan, which would make the scan's timing decide the outcome).
- Repeat the test alone (`flake-rate.yml`, its E2E filter) until a failure rate before the change is measured, as 005–009 did.
- Name the mechanism and why it is intermittent. Then, in this order of preference: (1) a change in the app that stops the
  dump on a machine set up like the runner (e.g. the order of the exclusion and the crash handlers, or a way of ending the
  process that WER does not dump), within ADR-0029; (2) if Windows gives the app no way to stop it (an administrator's
  `LocalDumps`), a new ADR that amends ADR-0029 on what the app promises and what the test asserts on such a machine, for
  the user to decide, and the wording for 104's release notes or privacy statement.
- If a dump is written in a run, check (on the runner, never uploading it) whether it holds the sentinel, and report only
  yes or no.

**Out:** the installed build and real users' machines (104); the selection reader's flake (R22, ticket 009's class).

**Not allowed** (CLAUDE.md): skipping or quarantining the test, dropping the `CrashDumps` folder from its scan, deleting
dumps before the scan, re-running until green, or uploading a dump as an artifact (it may hold typed text).

## References
ADR-0011, ADR-0027, ADR-0029; RISKS R18; `docs/TEST-STABILITY.md`; tickets 090 (implementation notes, *Repeated runs*,
*Known limitations*), 104 (*From 090*), 005–009.

## Projects and interfaces
`tests/LangSwitcher.E2E.Tests/AppProcessTests.cs` (`AForcedCrash_…`, `AssertExcludedFromErrorReporting`),
`src/LangSwitcher.App/AppProcess.cs` (crash handling, `FailFast`), `src/LangSwitcher.Platform.Windows/WindowsErrorReporting.cs`,
`.github/workflows/ci.yml`, `.github/workflows/flake-rate.yml`.

## Acceptance criteria
- [x] The runner's dump settings are recorded here (from a CI step), and the dump of run 50183950358 is explained: who wrote
      it, why, and why only in some runs. (Who and why: named. Why only 1.5 % of runs: not named inside WER, and moot once the
      crash no longer reaches WER; see the notes.)
- [x] Either the forced crash leaves no dump on `windows-latest` (at least 100 repeated runs of the test, 0 failures, the run
      recorded here, with the failure count before the change for comparison), or a new ADR accepted by the user says what
      the app promises where Windows writes a dump regardless, and the test asserts exactly that.
- [x] The test still fails when a dump of the app is written (a red demonstration, e.g. a throwaway branch that sets a
      per-application `LocalDumps` key on the runner), and still asserts no message and no sentinel in the crash record
      and the Application event log.
- [x] RISKS R18 and 104's *From 090* note updated with the outcome.

## Test plan
`E2E.Tests` (`RequiresDesktop`) on `windows-latest` through CI and `flake-rate.yml`; `App.Tests` and
`Platform.Windows.Tests` for any change to crash handling or the WER exclusion.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests)
- [x] New or changed tests pass their repeated runs (`docs/TEST-STABILITY.md` §2: 50 `windows-latest` `flake-rate` runs at least)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R18, ADR if any, 104's notes, ticket status, ROADMAP board); commit message references `#019`
- [x] Report: the mechanism, the settings found, repeated-run counts before and after, the red demonstration, deferred items, open questions

## Implementation notes (2026-12-19)
- **The runner's settings** (printed by the crash test on every run since `3cf4b1b`, `ErrorReportingProbe`, content-free):
  `HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting` has `DontShowUI=1`, `ForceQueue=1`, `Consent\DefaultConsent=1`
  and a **`LocalDumps` key with no values of its own**; its subkeys are Service Fabric's (`Fabric.exe` and 19 more, each with
  `DumpFolder` and `DumpType=2`), installed with the image's Service Fabric SDK. No WER policies, `AeDebug` without a
  debugger, the runtime's dump variables unset, `HKCU\…\ExcludedApplications` holding `LangSwitcher.App.exe=1`.
- **Who wrote the dump, and why.** WER's local dumps: the `LocalDumps` key's presence alone turns them on for every
  application, with the defaults (`%LOCALAPPDATA%\CrashDumps`, `<exe>.<pid>.dmp`): the dump of run 19 was
  `LangSwitcher.App.exe.6484.dmp` for app process 6484, created 407 ms before the process's exit and last written 53 ms
  before it (the process is held while the dump is written), run 57 384/40 ms, the same pattern. Every run, failing or
  not, went through the runtime's fatal error (`.NET Runtime 1025`, the app's `FailFast`), no WER process was alive at the
  exit, and no Application Error or WER event was logged.
- **Why only sometimes: not named.** Failing and passing runs had identical settings and the same exclusion; the
  exclusion kept WER from the local dump in 197 of 200 crashes. What decides the other 3 lies inside WER and was not
  found from outside it. It stopped mattering with the change: the crash no longer reaches WER.
- **The change.** The crash handler writes its content-free record, then ends the process as an ordinary termination
  (`WindowsErrorReporting.EndProcessUnreported`, `TerminateProcess`, exit code 4, `AppProcess.ExitCodes.Crashed`): the
  runtime's fatal error and WER never see a crash, so no local dump whatever the machine's WER settings, and no runtime
  report quoting the message (090's finding, kept). `FailFast` with the fixed message stays for a refused termination.
  ADR-0029's decision holds unchanged (exclusion, no runtime dumps, content-free log); this is how the app keeps its
  consequence "no memory dumps of the app exist locally". Crashes that never reach the managed handler (a stack overflow,
  a fault inside the runtime) still go to WER, where only the exclusion stands; noted for 104.
- **Tests.** `AppProcessTests.AForcedCrash_…` now also asserts the exit code `Crashed` and that no Application event of the
  runtime, Application Error or WER names the app (`ErrorReportingProbe.CrashReportEvents`), and prints the settings,
  the app's PID, the error-reporting processes at the exit, the events' sources and ids and `CrashDumps`' files against
  the exit on every run. `ChildApp.ExitTimeUtc` added. Counts unchanged (E2E.Tests 25).
- **Test first, red for the right reason:** [CI 50480853546](https://github.com/AlexLikholay/lang-switcher/actions/runs/50480853546)
  on `32f5996` (the assertion without the change): `The crash was reported: .NET Runtime 1025.`
- **Before and after** (`flake-rate.yml`, `project` E2E.Tests, `filter` `AForcedCrash`, 200 `windows-latest` runs each):
  before, [50479440905](https://github.com/AlexLikholay/lang-switcher/actions/runs/50479440905) on `3cf4b1b`: **3 of 200**
  failed, each a dump in `CrashDumps`; after, [50482098786](https://github.com/AlexLikholay/lang-switcher/actions/runs/50482098786)
  on `083fb32`: **0 of 200** (exit code 4, no Application event, no `CrashDumps` folder).
- **Red demonstration:** the dump assertion caught the 3 dumps of the before run; the events assertion failed on every
  run of the old crash path (above). A dump of the app can no longer be produced on purpose from the forced crash, as it
  no longer reaches WER.
- **The sentinel in a dump:** not checked; no dump was written after the probe could look for one, and none can be now.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1) for the changed test: *failures name their cause* (the dump's file,
  size and times, the settings, the events by source and id: content-free); *leave the session as found* (the app ends as
  the killed-app test's does: the OS removes its hooks; the test then types on US and checks nothing is held); no timing
  bound and no new thread in the test.
- **Repeated runs of the solution** (`docs/TEST-STABILITY.md` §2): [50482108958](https://github.com/AlexLikholay/lang-switcher/actions/runs/50482108958)
  on `083fb32` (50 `windows-latest`, 20 `ubuntu-latest`): the crash test 0 failures; `WindowsFocusContextProviderTests.AHangingUiaProvider_…`
  2 of 50 (UIA's read of the hung window ended with the hang, 5030 ms, or at 1599 ms, past UIA's 50 ms timeout: ticket 009's
  UIA lateness, RISKS R22; both after E2E.Tests in the session). To attribute it, the E2E process tests then the focus
  provider's tests alone, 100 runs on each commit ([50484572087](https://github.com/AlexLikholay/lang-switcher/actions/runs/50484572087)
  on `c0567c8`, [50484573593](https://github.com/AlexLikholay/lang-switcher/actions/runs/50484573593) on `083fb32`): the hang
  test 0 of 100 on both (`AFocusChangeBetweenTwoWindows_…` could not take the foreground in 55 and 58 of 100 on both: an
  artefact of that narrowed order, the same before and after the change, not seen in full runs); then the whole solution on
  both commits at the same time, 50 `windows-latest` runs each: `083fb32` **0 of 50**
  ([50486066177](https://github.com/AlexLikholay/lang-switcher/actions/runs/50486066177)), `c0567c8` 2 of 50
  ([50486064190](https://github.com/AlexLikholay/lang-switcher/actions/runs/50486064190): the crash test's dump, and the
  switch-hotkey test of 007/008). The hang test's failures are the known lateness, not this change.
- **CI:** [run 50482100136](https://github.com/AlexLikholay/lang-switcher/actions/runs/50482100136) (push) on `083fb32`:
  every job green; `windows-latest` 4052 tests in 11 projects (E2E.Tests 25, `Platform.Windows.Tests` 657), `ubuntu-latest`
  3280 in 8, none failed or skipped.
  The notes' commit: [run 50488287011](https://github.com/AlexLikholay/lang-switcher/actions/runs/50488287011) (push) on `e2f3c7a`: every job green, perf gate included.
