# 105 — Undo on the second Backspace [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 027, 033, 034 |
| Blocks | 106, 109, 104 |

## Goal
At the end of a sentence the user deletes the Space a correction left, to type a full stop, and today that Backspace
undoes the correction (ADR-0025). The user's decision of 2026-12-21: inside the undo window the **first** Backspace only
deletes the Space, as it would without the app; the **second** Backspace undoes the correction. This is the undo rule for
every automatic correction.

## Scope
**In**
- A new ADR amending ADR-0025, written first and accepted by the user. Questions it must answer, to ask the user where
  the decision above does not settle them:
  - does the 3 s count from the correction or start again with the first Backspace;
  - what the undo types once the Space is gone (the as-typed text without its Space is proposed);
  - a key other than Backspace after the first one closes the window (proposed: yes, so `привет` Backspace `.` gives
    `привет.`).
- Core: the undo window has two steps; the hook holds a Backspace only at the second step (gate arming's undo pending,
  ADR-0021, CONTEXT).
- Every kind of automatic correction: layout, typo, combined, retroactive pair (both words restored). The rule of undos
  and the deletion rule (ADR-0043) keep counting what they count today.

**Out:** the window's length as a setting (106); undo from the journal (ADR-0028, unchanged); Enter and Tab, which open
no undo window.

## References
ADR-0021, 0025, 0028, 0043, 0050; ARCHITECTURE §5.5, §5.6; CONTEXT: undo window, undo, gate arming.

## Projects and interfaces
`Core` (undo window, `Engine`), `Platform.Abstractions` only if undo pending must tell the two steps apart (no Windows
types), `Platform.Fake`, golden suite; existing undo tests change their expectations under the new ADR only.

## Acceptance criteria
- [x] The ADR, accepted by the user. ADR-0050, 2026-12-22.
- [x] `ghbdtn␣` → `привет␣`, Backspace → `привет`, `.` → `привет.` (golden). `undo/full-stop-after-the-first-backspace`; `UndoWindowTests.TheFirstBackspace_OnlyDeletesTheSpace_AsAKeyTheGateNeverHeld`.
- [x] `ghbdtn␣` → `привет␣`, Backspace, Backspace → the as-typed text, the layout back, exceptions as ADR-0043 has
      them (golden). `undo/ghbdtn`, `undo/then-again`, `undo/records-an-exception`, `undo/third-of-3-records-an-exception`.
- [x] The same for a typo, a combined and a pair correction. Golden `undo/full-stop-after-the-first-backspace-typo`, `-combined`, `-pair`; `typo/пирвет-undo`, `typo/gbhdtn-combined-undo`, `undo/pair`.
- [x] The window closes after its timeout between the two Backspaces; the second is then an ordinary Backspace. `UndoWindowTests.TheSecondBackspace_UndoesOnlyWithin3sOfTheCorrection` (6); golden `undo/none-when-3-seconds-end-between`.
- [x] Every older undo test changed only as the ADR says, each named in the notes.

## Test plan
Core tests and golden streams on the fake platform; an E2E test on Windows lands with 106.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (counts below)
- [x] EvalHarness gates (below)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#105`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-22)
- **Decisions of the user (2026-12-22),** ADR-0050: the 3 s count from the correction; the undone word stays as typed, with an
  option, off by default, that has it corrected again; a Backspace held down only deletes. The last two were not in this
  ticket: without the first, the Space after an undo would have corrected the same word again at once; without the second,
  the hook's auto-repeat would have undone the correction in the middle of deleting the word.
- **Design:**
  - Core: the undo window has steps (`UndoStep`); undo pending is published at the release of the first Backspace.
    `TokenBuffer.Save` and `Restore` put the buffer back as it was before the Space, the previous token included, so that an
    undone pair is a pair again. `Token.IsUndone`, `NoActionReason.Undone`, `EngineSettings.CorrectsUndoneTokens`. The undone
    word stays the last word for "add last word to dictionary" until another key changes it.
  - Platform: `GateRelease.TokenKeys`. The gate holds a boundary from 2 printable keys on, and its count ended with the Space:
    without the number, a Space right after an undo would never be held and the option would do nothing. Undo pending needed no
    second state.
- **Changed expectations of older tests,** each by ADR-0050:
  - *Two Backspaces and no Space after the undo:* `UndoWindowTests`, the undo tests of `TypoHintTests`, `RetroactivePairTests`,
    `DecisionPolicyCombinedTests`, `EngineSettingsLiveTests`, `CorrectedEventTests`, `HotkeyTests`, `RetypedWordTests`,
    `DeletionRuleTests` and `ManualConversionTests` (which converts the undone word as the current token); golden `undo/*` and
    the four `typo/*-undo*` rows; the golden action `undo`; `PrivacySentinelTests` (2).
  - *Tests that a window is closed* press Backspace twice, since one is ordinary now in any case:
    `AKeyOrAResetTrigger_ClosesTheWindow_…` (before the first Backspace and between the two), `ACorrectionWithAnEnterOrTabBoundary_…`,
    `NoActionAtASpace_…`, `AManualConversion_ClosesTheUndoWindow_…`, `ASelectionConversion_ClosesTheUndoWindow`; golden
    `undo/none-after-enter`, `undo/none-after-3-seconds`.
  - *No undo pending right after a correction:* `CorrectionFlowTests` and `EngineStatesTests` (the arming); `AppHostTests` (4)
    wait for the journal's entry instead.
  - *Reason `Undone` instead of `Incomplete`:* golden `undo/then-deleted-but-one-letter` and `…-unreadable`; the text is the same.
- **Checked by mutations:** 23 in Core and both gates, each reverted. Three survived at first and got tests: an undo inserted in
  part whose text six Backspaces would seem to delete, the last word after a conversion that was not confirmed, and the undone
  mark after a reset trigger.
- **Tests:** Core.Tests 1893 (+40), Platform.Fake.Tests 713 (+7), Platform.Windows.Tests 686 (+8). On Linux 3740 in 8 projects,
  none failed or skipped. One earlier local run had `CharModelBenchmarkTests` over its 20 µs once; this ticket does not touch
  its project, it passed 5 of 5 alone (p99 8.2–15.2 µs), in the next full run and in CI. Its measured value was not kept.
- **EvalHarness gates:** all pass on the gate split, `normal.verified`, locally and every set in CI; thresholds unchanged. On the
  real packs the new typo and combined golden rows differ from the fixture's, as the older `пирвет` rows do: a review list
  (ticket 050), no failure.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* `AppSession.WaitForTheCorrection` waits for the journal's entry, recorded in the engine's turn that
    opens the window; `AppSession.Undo` waits for undo pending between the two Backspaces.
  - *Failures name their cause:* both fail with the session's state.
  - The others do not apply: the Core, Fake and gate tests run on fake time.
- **Repeated runs** (§2): Core.Tests and Platform.Fake.Tests 10 of 10 each locally beside LangPackBuilder.Tests; at `c8d166c`,
  50 `windows-latest` runs each, 0 failures: `AppHostTests` and `PrivacySentinelTests`
  ([51088747684](https://github.com/AlexLikholay/lang-switcher/actions/runs/51088747684)), `InputGateTests`
  ([51088752918](https://github.com/AlexLikholay/lang-switcher/actions/runs/51088752918)).
- **CI:** [run 51089358594](https://github.com/AlexLikholay/lang-switcher/actions/runs/51089358594) (push) on `5d5ddbe`: all 9 jobs
  green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4766 tests in 11 projects, on
  `ubuntu-latest` 3740 in 8, none failed or skipped.
- **Known limitation** (ADR-0050): two Backspaces faster than the engine publishes undo pending delete the Space and a letter.
- **Open for later tickets** (also noted there): 106 (the option's stored setting and control, the window's length, the E2E test
  of `привет.`).
