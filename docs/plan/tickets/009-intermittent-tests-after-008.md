# 009 — Intermittent test failures left after 008 [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` runs of `flake-rate.yml`; a fix in the platform's code may need the dev machine) |
| Size | M |
| Status | Done (UIA lateness open, R22) |
| Blocked by | 008 |
| Blocks | — (CI must be green on `master`; human task H8 makes it a required merge check) |

## Goal
Ticket 008 ended with 0 failures in 140 runs. Its notes left two causes unnamed (`AHangingUiaProvider_…` and the
switch-hotkey test, each seen once), and R22 has kept three since 006 (`ALookup_AllocatesNothing`, the engine stop, the
467 ms injection). The `flake-rate.yml` runs of ticket 075 and of the merges after 008 failed again, each time in tests that
075 and #60 did not touch. Opened on 2026-12-13 by the user's decision after 075's merge. Name the cause of each failure
below and fix it: in the test's setup if the setup is wrong, in the code (with a test that fails before the fix) if it is a
defect.

## Evidence
`flake-rate.yml` runs of the solution (100 `windows-latest` runs each; 40 `ubuntu-latest` where named):

| Test | Runs | Failure | What is known |
|---|---|---|---|
| `WindowsFocusContextProviderTests.AHangingUiaProvider_GetsAnUnknownSnapshotAtTheDeadline_AndBlocksNothing` | 2 of 100 in [49094313547](https://github.com/AlexLikholay/lang-switcher/actions/runs/49094313547) (075's branch at `d5f3f10`, 40 Linux runs too); 0 of 100 in [49098863081](https://github.com/AlexLikholay/lang-switcher/actions/runs/49098863081) (`1887e70`) and in [49123123343](https://github.com/AlexLikholay/lang-switcher/actions/runs/49123123343) (`master` at `fa33dee`); 1 of 100 on 073 (008's evidence) | "UIA's read did not end by its timeout while the window hung" | The snapshot from Win32 alone came on time (54–55 ms after the default one, the 50 ms deadline met) and UIA had failed no read by then; the read of the hung window's focus did not end within UIA's 50 ms timeout, nor within the test's wait. The test's output: published snapshots, timings, UIA's failed reads |
| `WindowsTextVerifierTests.CyrillicText_IsReadExactly(richEdit: True)` | 1 of 100 in [49123123343](https://github.com/AlexLikholay/lang-switcher/actions/runs/49123123343) (`fa33dee`, run 22) | "The Edit control was not classified as readable within 5 s" | UIA's client created in 0.23 ms, its focus read ended after 401.43 ms, past UIA's 50 ms timeout and the provider's deadline (`DeadlinePassed` 1, classification 401.5 ms): the focus kept the snapshot without capabilities, as a focus is classified once. The test warms the read path on a provider of its own first (007), so this is not the cold first read 007 fixed. Same family as the row above: a UIA call on the runner far past its 50 ms timeout |
| `LexiconTests.ALookup_AllocatesNothing` (LanguagePacks.Tests) | 1 of 140 in [49123123343](https://github.com/AlexLikholay/lang-switcher/actions/runs/49123123343) (run 65, `windows-latest`); 1–2 of 100 in 006's runs | "5952 bytes allocated during the lookups; after each batch of 100: 0, 0, 0, 5952, …; collections: 0, 0, 0" | R22 since 006: bytes counted on the test thread with no collection; the runtime events on that thread during it name only the test's own recorder (JIT, type load), not the lookup. 5,952 bytes at once, between the third and fourth batch |
| `CharModelBenchmarkTests.AQuery_TakesAtMost20MicrosecondsAtP99` (LanguagePacks.Tests) | 1 of 140 in [49029646740](https://github.com/AlexLikholay/lang-switcher/actions/runs/49029646740) (`master` at `e5123b2`, #60's merge, run 97) | "p99 24.70 µs" | The median of five rounds' p99 since 005 (typical 10–13 µs on `windows-latest`); in the timing collection, after the project's other tests |

Not seen in these runs, left open by 008 and R22: the switch-hotkey test without E2E before it, `EngineTests` not stopping
within 10 s, the 467 ms injection with no neighbour. If one comes back during this ticket, it is in scope.

## Scope
**In**
- Measure with `flake-rate.yml` (`project`, `filter`, `before` to bisect what disturbs a test), as 007 and 008 did.
- For the two UIA rows: find what holds a UIA call past its 50 ms timeout on the runner (the provider's UIA thread, the
  test window's thread, the hang test's window, load from parallel test collections), and whether a focus whose
  classification failed this way should be read again (ADR-0032; a product decision for the user if it changes the
  provider's behaviour).
- Make each failure report its cause (content-free, ADR-0011), then fix it; a defect gets a test that fails before the fix.
- No retry, no skip, no loosened timeout, deadline or budget (CLAUDE.md, decisions of 2026-11-30 and 2026-12-09 in R22).

**Out:** the failures 005–008 fixed; ticket 075's soak allocation (fixed in 075).

## References
CLAUDE.md; `docs/TEST-STABILITY.md`; ARCHITECTURE §4.1, §11.2, §11.3; ADR-0011, ADR-0020, ADR-0032; tickets 005, 006, 007,
008, 041, 042, 070, 071, 075; RISKS R22; `.github/workflows/flake-rate.yml`.

## Projects and interfaces
`tests/LangSwitcher.Platform.Windows.Tests`, `tests/LangSwitcher.LanguagePacks.Tests`; `src/LangSwitcher.Platform.Windows`
or `src/LangSwitcher.LanguagePacks` if a defect.

## Acceptance criteria
- [ ] Each failure above has a named cause, from diagnostics where needed (notes). Named: the character model benchmark
      (other test projects beside it), the allocation test (a background collection started by another test), the
      compiler server beside the tests. The two UIA rows: narrowed to UIA answering 0.2–3.7 s late on the runner with the
      test process unpaused, once beside a service host using more than a processor; not named. `AHangingUiaProvider_…`
      not seen again.
- [x] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup. No defect;
      three setup faults.
- [x] Repeated runs after the change (`flake-rate.yml`, 100 Windows and 40 Linux runs): none of these tests fails (0 of 140,
      [49145445197](https://github.com/AlexLikholay/lang-switcher/actions/runs/49145445197); the run before, with
      diagnostics only changed since, 1 of 140, `CyrillicText(richEdit: True)`).
- [x] No test skipped, retried or loosened.

## Test plan
`flake-rate.yml` runs before and after each change, filtered where a test is bisected; the self-check of
`docs/TEST-STABILITY.md` §1 for every changed test.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (for a defect): no defect found
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop` (CI below)
- [x] EvalHarness gates: n/a
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (RISKS R22, `docs/TEST-STABILITY.md`, ticket status, ROADMAP board); commit message references `#009`
- [x] Report: causes, fixes, the runs before and after, deferred items, open questions

## Implementation notes (2026-12-13)
- **Method.** Diagnostics first, then `flake-rate.yml` on this branch (solution, 100 `windows-latest` + 40 `ubuntu-latest`
  unless named): diagnostics `480112d` ([49129451895](https://github.com/AlexLikholay/lang-switcher/actions/runs/49129451895), 1 failure),
  `781da9b` ([49133431884](https://github.com/AlexLikholay/lang-switcher/actions/runs/49133431884), 1), `462230f`
  ([49136318997](https://github.com/AlexLikholay/lang-switcher/actions/runs/49136318997), 3), `8a43aa5`
  ([49139490092](https://github.com/AlexLikholay/lang-switcher/actions/runs/49139490092), 0), `5c87f5c`
  ([49142530983](https://github.com/AlexLikholay/lang-switcher/actions/runs/49142530983), 1), final `476b7ef`
  ([49145445197](https://github.com/AlexLikholay/lang-switcher/actions/runs/49145445197), **0**). Two filtered experiments
  on 10 `windows-latest` runs each ([49132669633](https://github.com/AlexLikholay/lang-switcher/actions/runs/49132669633),
  [49133038532](https://github.com/AlexLikholay/lang-switcher/actions/runs/49133038532)), removed afterwards.
- **`CharModelBenchmarkTests` — setup fault, load from other test projects.** Each round now reports what it shared the
  machine with (`RoundLoad`). In 500 `windows-latest` rounds, 211 ran beside `UserData.Tests`, `Core.Tests` or
  `EvalHarness.Tests` (median p99 8.8 µs; 6.5 µs without them): `LanguagePacks.Tests` is a `Desktop` project, which the
  `Shared` projects may run beside, and its timing collection came while they still ran. The failure's three slow rounds in
  a row fit such a burst. The timing collection now takes the session alone while it runs (`TestRunLock.Alone()`: the
  project gives back its permit, then takes every permit at once or none, so it holds none while it waits; nothing off
  Windows). After: no test project beside a round, worst median of a run 10.5 µs; the 20 µs budget is unchanged.
- **`LexiconTests.ALookup_AllocatesNothing` — setup fault, a background collection started by another test.** The bytes
  are now read after each lookup, and the runtime's events of every thread are listed between two marks on the event
  pipe's own clock (ticket 006's window was taken from `DateTime.UtcNow`, a different clock, and let in later events). The
  failure ([49136318997](https://github.com/AlexLikholay/lang-switcher/actions/runs/49136318997), run 67): 8,008 bytes
  with one lookup, while another thread, a parallel test building a lexicon, made the runtime suspend for `GC_PREP` (the
  start of a background collection). `GC.GetAllocatedBytesForCurrentThread` counts the unused rest of the thread's 8 KB
  allocation quantum when a collection takes the context back, and `GC.CollectionCount` counts a background collection
  only once it ends. Every failure since 006 was one jump under a quantum (1,248–8,008 bytes). The test moved to
  `LexiconAllocationTests`, in the timing collection, where nothing else in the process allocates while it counts. Not a
  defect of the lookup.
- **Compiler server beside the tests — setup fault in CI.** The machine sampler below found `VBCSCompiler`, left by the
  build step, using CPU in 931 of 1,500 E2E sessions (68 of 100 runs; up to 3.3 s of CPU in 6.7 s), beside the projects
  that run alone. `ci.yml` and `flake-rate.yml` now run `dotnet build-server shutdown` after the build; after: 0 of 1,500.
- **UIA reads far past their timeouts (`CyrillicText_IsReadExactly(richEdit: True)`, `AWindowThatHangs_…`'s warm-up,
  E2E's 986 ms injection) — cause narrowed, not named.** The timed reads now give the element's facts and a timed probe,
  a watcher pings the window's thread, and every desktop failure names the machine's busiest processes
  (`MachineActivity`, `tasklist /svc` for a busy service host). What the failures show:
  - `CyrillicText(richEdit: True)` (2 of 840 runs here, 1 in the evidence; each time right after `AWindowThatHangs_…`): the
    test's provider read the RichEdit through UIA in 179–401 ms and got an element without the RichEdit's own provider:
    control type Edit, keyboard focus, writable (MSAA state `0x100004`), class `RICHEDIT50W`, no text pattern. A probe's
    `GetFocusedElement` right after took 186–190 ms and its pattern queries answered "none" in 0.01 ms, so UIA had settled
    on that view. The window's thread answered every ping at once meanwhile (its only slow answer, 744–795 ms, came when
    the RichEdit was created, before the warm-up); the process was not paused (no collection, longest gap 17 ms). The
    provider classifies a focus once, so the snapshot stayed unreadable.
  - `AWindowThatHangs_…` ([49136318997](https://github.com/AlexLikholay/lang-switcher/actions/runs/49136318997), run 33):
    for about 10 s UIA's client took 3.26 s to create and its reads 1.0–3.7 s; a plain Edit control came without its text
    pattern too, so this is not the RichEdit's. The next test read at once.
  - The one failure with the machine sampler ([49142530983](https://github.com/AlexLikholay/lang-switcher/actions/runs/49142530983), run 20):
    one `svchost` used 11.0 s of CPU in the last 10.3 s, beside Defender (`MsMpEng`) and `SecurityHealthService`; the
    machine was a third busy, so not starved. Which services that host ran was not yet named (the `tasklist` lookup came
    with `476b7ef`, whose 140 runs had no failure).
  - Not reproduced alone: a client created right after the process's others were released (0 of 1,200 reads), and a
    RichEdit read right after a provider's call to a hung Edit (0 of 400).
  - Product decision of the user (2026-12-13): the provider is not changed. A read again within its 500 ms would most
    likely give the same view (the probe at about 365 ms did); the cost is a missed correction, never a false one. Noted
    for ticket 100 (real applications); if it shows there, a new ADR, e.g. a lazy reclassification when the verifier or
    the selection reader asks.
- **`WindowsSelectionReaderTests.ASelectionOverLines_KeepsItsLineBreaks`** (no selection, once in
  [49133431884](https://github.com/AlexLikholay/lang-switcher/actions/runs/49133431884), run 97): its failure named no cause;
  the selection tests now report each read's time, the UIA thread's state, the diagnostics, the timed reads (selection
  reads included), the window's thread and the machine. Not seen again in 560 runs.
- **`AHangingUiaProvider_…`**: not seen in 840 runs; its failure now waits for the read's end and gives the timed reads
  and the machine's activity. Left open in RISKS R22.
- **Tests:** `Platform.Windows.Tests`, `LanguagePacks.Tests` (161), counts unchanged (one test moved to
  `LexiconAllocationTests`); support added: `RoundLoad`, `WindowThreadPing`, `MachineActivity`, `TestRunLock.Alone()`;
  `RuntimeEventRecorder` rewritten.
- **CI of the change:** [run 49145447121](https://github.com/AlexLikholay/lang-switcher/actions/runs/49145447121) at
  `476b7ef`: every job green; `windows-latest` 3,550 tests in 11 projects, `ubuntu-latest` 2,807 in 8, none failed or
  skipped.
  With the docs, [run 49150745342](https://github.com/AlexLikholay/lang-switcher/actions/runs/49150745342) at `e6bf0c0`:
  every job green.
- **Closed** on 2026-12-13 by the user's decision, with the UIA rows narrowed and left open in RISKS R22: their failures
  now name the machine's busiest processes and a busy service host's services, so the next one names what ran beside it.
