# 009 — Intermittent test failures left after 008 [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` runs of `flake-rate.yml`; a fix in the platform's code may need the dev machine) |
| Size | M |
| Status | Todo |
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
- [ ] Each failure above has a named cause, from diagnostics where needed (notes).
- [ ] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup.
- [ ] Repeated runs after the change (`flake-rate.yml`, 100 Windows and 40 Linux runs): none of these tests fails.
- [ ] No test skipped, retried or loosened.

## Test plan
`flake-rate.yml` runs before and after each change, filtered where a test is bisected; the self-check of
`docs/TEST-STABILITY.md` §1 for every changed test.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason (for a defect)
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (RISKS R22, `docs/TEST-STABILITY.md` if a new kind of cause, ticket status, ROADMAP board); commit message references `#009`
- [ ] Report: causes, fixes, the runs before and after, deferred items, open questions
