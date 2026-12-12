# 008 — Intermittent test failures left after 007 [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` runs of `flake-rate.yml`; a fix in the platform's code may need the dev machine) |
| Size | M |
| Status | Done |
| Blocked by | 007 |
| Blocks | — (CI must be green on `master`; human task H8 makes it a required merge check) |

## Goal
Ticket 007 fixed the two failures it was opened for (the verifier's cold first read, the switch hotkey after E2E unloaded
Russian). Its measurements found other `Platform.Windows.Tests` failing now and then, on 073's merge as on 074's, so not
caused by either, and the measurement after its merge one UserData timing test on `ubuntu-latest`. Opened on 2026-12-12 by the user's decision when 007 was closed. Name the cause of each and fix it: in the
test's setup if the setup is wrong, in the code (with a test that fails before the fix) if it is a defect.

## Evidence
`flake-rate.yml`, 100 `windows-latest` runs of the solution each (ticket 007's notes have every run):

| Test | 073 `ea72a84` | after 007, `cc94443` | after 007, `1036734` | What is known |
|---|---|---|---|---|
| `WindowsTextVerifierTests` (and the selection tests), the Edit control not classified as readable within 5 s | 1–3 | 1 | 2 | Right after the hang test: the Edit control's snapshot without text capabilities after 5 failed UIA reads (classification 735 ms); the provider classifies a focus once. In the hang test itself: the snapshot of another window (classification 2,101 ms) while the test window has the foreground and the focus. `FocusClassificationWait` reports the state |
| `WindowsClipboardBridgeTests.TheSelection_IsCopied_AndTheClipboardWithTextHtmlAndABitmap_IsRestoredByteForByte(richEdit: True)` | 1 | 2 | 3 | `Assert.Single() Failure: The collection was empty` |
| `FocusSchedulingTests.WithoutUia_EveryFocusGetsTheSnapshotFromWin32Alone_AndItIsCounted` | 3 | 1 | 2 | `No snapshot was published.` (fake readers) |
| `ClipboardBridgeTests.ASynthesizedFormat_IsNotWrittenBack` | — | 1 | — | 0–7 of 100 with the project alone; `Strings differ` |
| `SelectionReadingTests.AFocusWhoseSelectionCannotBeRead_IsNoSelection_WithoutARead(…)` | — | 1 | — | |
| `WindowsFocusContextProviderTests.AHangingUiaProvider_GetsAnUnknownSnapshotAtTheDeadline_AndBlocksNothing`, `AFocusChangeWithoutAWinEvent_IsFoundByPolling_AndCounted` | 1 | — | — | 1 of 100 here and there |

Also on `ubuntu-latest`, seen once after 007's merge ([run 48960151509](https://github.com/AlexLikholay/lang-switcher/actions/runs/48960151509),
`master` at `be4ac4c`, 100 `windows-latest` and 40 `ubuntu-latest` runs; on Windows there the switch-hotkey and `CyrillicText`
tests 0 of 100, `WithoutUia…` and `AWindowThatHangs…` 1 each):

| Test | Runs | Failure |
|---|---|---|
| `UserData.Tests.NonBlockingTests.WithTheWriterDelayedBy1Second_EngineSideCallsReturnWithin1Millisecond` (ticket 060's budget) | 1 of 40 | "The median of the slowest rounds took 1.087 ms (attempts: 1.087, 1.498, 0.047, 0.007, 3.058 ms)": three of five attempts had a round over the 1 ms budget, none near the writer's 1 s delay, so not a wait on the writer; the medians of other runs were well under it |

## Scope
**In**
- Measure with `flake-rate.yml` (`project`, `filter`, `before` to bisect what disturbs a test).
- Make each failure report its cause (content-free, ADR-0011), then fix it; a defect gets a test that fails before the fix.
- No retry, no skip, no loosened timeout or deadline (CLAUDE.md).

**Out:** the failures 007 fixed; R22's causes left open by 006 (`ALookup_AllocatesNothing`, the engine stop, the 467 ms injection).

## References
CLAUDE.md; ARCHITECTURE §4.1, §6, §11.3; ADR-0011, ADR-0020, ADR-0032; tickets 005, 006, 007, 060, 070, 071, 072; RISKS R22;
`.github/workflows/flake-rate.yml`.

## Projects and interfaces
`tests/LangSwitcher.Platform.Windows.Tests`, `tests/LangSwitcher.UserData.Tests`; `src/LangSwitcher.Platform.Windows` or `src/LangSwitcher.UserData` if a defect.

## Acceptance criteria
- [x] Each failure above has a named cause, from diagnostics where needed (notes).
- [x] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup. One defect (the
      polling count), five setup faults.
- [x] Repeated runs after the change (`flake-rate.yml`, 100 Windows and 40 Linux runs): none of these tests fails (0 of 140,
      [48973876962](https://github.com/AlexLikholay/lang-switcher/actions/runs/48973876962)).
- [x] No test skipped, retried or loosened.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first (for a defect) and observed failing for the right reason (CI [48969001811](https://github.com/AlexLikholay/lang-switcher/actions/runs/48969001811))
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop` (CI below)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ticket status, ROADMAP board, RISKS R22, notes for 075 and 100); commit message references `#008`
- [x] Report: what was done, the measurements, deferred items, open questions

## Implementation notes (2026-12-12)
- **Method.** The failures' TRX files from 007's runs gave the full messages; where they did not name a cause, the failure
  messages were extended (content-free) and measured with `flake-rate.yml` on this branch: diagnostics `c10ff8f`
  ([48966640657](https://github.com/AlexLikholay/lang-switcher/actions/runs/48966640657), solution, 100 + 40), first fixes
  `3bd8df9` ([48969619486](https://github.com/AlexLikholay/lang-switcher/actions/runs/48969619486), solution, 100 + 40),
  pauses `1c4de0c` ([48971597631](https://github.com/AlexLikholay/lang-switcher/actions/runs/48971597631), project alone,
  100), final `e92ee5a` ([48973876962](https://github.com/AlexLikholay/lang-switcher/actions/runs/48973876962), solution,
  100 + 40: **no failure**).
- **`FocusSchedulingTests.WithoutUia_…` — setup fault.** The provider's constructor starts its threads, and without UIA the
  snapshot from Win32 alone is published at once, sometimes before the test added its handler, which then waited 5 s for
  nothing. The test reads `Current`, as the engine (ticket 021) and the harness do. 0 of 300 since.
- **`SelectionReadingTests.AFocusWhoseSelectionCannotBeRead_…` — setup fault.** `NotReadable` was 0 with no read and no
  selection after 2 ms: the request was refused as `Busy`. The UIA thread publishes the start's classification and is free
  only when it takes its next work; `FocusProviderHarness.Started` returned in between. It now also waits until the UIA
  thread is free (as `TextVerificationTests` already did). ADR-0032's "busy answers at once" is unchanged.
- **`FocusSchedulingTests.AFocusChangeWithoutAWinEvent_…` — defect.** Seen once in the diagnostics run (it was 1 of 100 on
  073 too): the snapshot came, `ChangeFoundByPolling` was 0. The provider counted it after the publication, though
  `Publish` counts the event a publication stands for before the handlers run. New test
  `AFocusChangeFoundByPolling_IsCountedBeforeItsSnapshotIsPublished` (a handler reads the counter) failed in CI
  [48969001811](https://github.com/AlexLikholay/lang-switcher/actions/runs/48969001811) (`Expected 1, Actual 0`), passes
  after `OnFocusEvent` hands the count to `Publish`.
- **Classification failures in `WindowsTextVerifierTests` (hang test, `CyrillicText(richEdit: True)` after it) — setup
  fault, cold UIA.** Timed reads (`TimedUiaReader`, with a probe of each failed read): the warm-up's client took 201 ms to
  create (0.3 ms otherwise) and its focus reads failed after 62–1,067 ms each, past UIA's 50 ms timeouts, while a probe's
  `GetFocusedElement` succeeded; after 500 ms the provider stops reading again and classifies the focus once, without
  capabilities. `WindowsTextVerifierTests` is the first class with real UIA in the process (the hang test its first test,
  `CyrillicText(richEdit: True)` the first RichEdit); in 100 runs the hang test took 2.15 s, 2.49 and 3.50 s when cold
  reads were long, and the test after it 0.15 s, 0.51 and 0.88 s then. `UiaReadWarmUp` now reads the focused element with a
  client of its own until UIA answers for the window's Edit control (at most 10 s) before its provider classifies it.
  0 of 200 since. Noted for 075 and 100.
- **`ClipboardBridgeTests.ASynthesizedFormat_…` — setup fault, load.** The fake application's 5 ms copy came 28–91 ms after
  the copy command, or the bridge did not see it by its 100 ms deadline; a thread of its own changed nothing (2 of 100), the
  process was not stalled (longest gap between a 1 ms watcher's wake-ups 24–27 ms, GC paused 14–18 ms), and the test ran each
  time at the densest moment of the project's parallel phase. The class was the only timing-bound test on fakes outside
  `KeyboardInputCollection` (`SelectionReadingTests`, `TextVerificationTests`, `FocusSchedulingTests` are in it); it is in it
  now, the fake back on its timer. 0 of 100 since.
- **`WindowsClipboardBridgeTests.TheSelection_IsCopied_…(richEdit: True)` — setup fault, cold copy.** A clipboard watch:
  foreground and focus right, no key down, nobody holding the clipboard; the RichEdit's own copy (OLE) changed the clipboard
  110–314 ms after Ctrl+Insert (1–3 ms otherwise, the Edit's always), with the process not paused (no collection, no gap
  over 17 ms). It is the process's first RichEdit copy. The test now copies the selection once, unmeasured, first. 0 of 100
  since. Noted for 075 and 100.
- **`NonBlockingTests` (`ubuntu-latest`) — setup fault, load.** An attempt takes about 0.5 ms, so the five attempts ran
  within about 5 ms and one window of load (the migration, transfer and `Parallel.For` tests beside it, other test projects)
  could hit three of them, as in the failure (1.087, 1.498, 0.047, 0.007, 3.058 ms). The class runs in a `TimingCollection`
  of its own (as LanguagePacks' timing tests, ticket 005) and the attempts are 50 ms apart; the budget, rounds and attempts
  are unchanged. It prints what it measured, with the GC's collections and pauses; `flake-rate.yml` lists it with the timing
  tests. Final run: medians 0.051 ms typical, 0.066 ms at most; 2 of 200 attempts over 1 ms; no collection.
- **Seen once each in the intermediate runs, outside this ticket's list:** `WindowsLayoutServiceTests.TheUsersSwitchHotkey_…`
  (007's test) 1 of 100 at `c10ff8f`, with E2E after `Platform.Windows.Tests`, so not 007's cause; the test before it
  (`ALayoutLoadedAndThenUnloaded_…`) loads and unloads a layout, as E2E did in 007; not reproduced since (0 of 300). And
  `WindowsFocusContextProviderTests.AHangingUiaProvider_…` ("UIA's read did not end by its timeout while the window hung"),
  1 of 100 at `3bd8df9`, as on 073; 0 of 200 since. Neither has a named cause; they are left open in RISKS R22.
- **Tests:** `Platform.Windows.Tests` 639 (+1, the polling count); support added: `TimedUiaReader`, `ClipboardWatch`,
  `ProcessPauses`; `UserData.Tests` 150 (`TimingCollection` added).
- **CI of the change:** [run 48973878199](https://github.com/AlexLikholay/lang-switcher/actions/runs/48973878199) at
  `e92ee5a`: every job green; `windows-latest` 3,529 tests in 11 projects, `ubuntu-latest` 2,807 in 8, none failed or skipped.
