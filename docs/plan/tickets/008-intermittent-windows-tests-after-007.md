# 008 — Intermittent Platform.Windows failures left after 007 [cloud]

| Field | Value |
|---|---|
| Milestone | M0 — Skeleton & guardrails |
| Environment | `cloud` (diagnosed through `windows-latest` runs of `flake-rate.yml`; a fix in the platform's code may need the dev machine) |
| Size | M |
| Status | Todo |
| Blocked by | 007 |
| Blocks | — (CI must be green on `master`; human task H8 makes it a required merge check) |

## Goal
Ticket 007 fixed the two failures it was opened for (the verifier's cold first read, the switch hotkey after E2E unloaded
Russian). Its measurements found other `Platform.Windows.Tests` failing now and then, on 073's merge as on 074's, so not
caused by either. Opened on 2026-12-12 by the user's decision when 007 was closed. Name the cause of each and fix it: in the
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

## Scope
**In**
- Measure with `flake-rate.yml` (`project`, `filter`, `before` to bisect what disturbs a test).
- Make each failure report its cause (content-free, ADR-0011), then fix it; a defect gets a test that fails before the fix.
- No retry, no skip, no loosened timeout or deadline (CLAUDE.md).

**Out:** the failures 007 fixed; R22's causes left open by 006 (`ALookup_AllocatesNothing`, the engine stop, the 467 ms injection).

## References
CLAUDE.md; ARCHITECTURE §4.1, §6, §11.3; ADR-0011, ADR-0020, ADR-0032; tickets 006, 007, 070, 071, 072; RISKS R22;
`.github/workflows/flake-rate.yml`.

## Projects and interfaces
`tests/LangSwitcher.Platform.Windows.Tests`; `src/LangSwitcher.Platform.Windows` if a defect.

## Acceptance criteria
- [ ] Each failure above has a named cause, from diagnostics where needed.
- [ ] A defect found is fixed with a test that fails before the fix; a setup fault is fixed in the setup.
- [ ] Repeated runs after the change (`flake-rate.yml`, 100 Windows runs): none of these tests fails.
- [ ] No test skipped, retried or loosened.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first (for a defect) and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] EvalHarness gates: n/a
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated (ticket status, ROADMAP board, RISKS R22); commit message references `#008`
- [ ] Report: what was done, the measurements, deferred items, open questions
