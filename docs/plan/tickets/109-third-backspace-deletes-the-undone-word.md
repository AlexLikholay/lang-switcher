# 109 — A third Backspace deletes the undone word [cloud]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 105 |
| Blocks | 106, 104 |

## Goal
A user who undid a correction often wants the word gone, to type it anew. After the undo's second Backspace (ADR-0050) a
third one deletes the whole undone word, instead of one letter (the user's wish; an option).

## Decisions of the user (2026-12-22)
1. **Time:** the third Backspace counts within a window of its own, from the undo, as the undo window may be almost over by
   then. 3 s by default, with a length of its own that the user can set (proposed by the user).
2. **What ends it:** any other non-modifier key, a click, a focus change, as for the undo window. Backspace then deletes a
   letter again.
3. **Only a new press counts,** as in ADR-0050. A Backspace held down deletes letter by letter.
4. **A retroactive pair is deleted whole,** both words and the Space between them: the user took back one correction of both,
   and `yt` left alone is no word they want.
5. **The text is checked first** where the field can be read: the undone text stands right before the caret. Otherwise the
   Backspace is an ordinary one.
6. **The option is off by default,** as the other options of undo.

## To ask the user before code
- The range of the window's length: 1 to 10 s, whole seconds (accepted with ADR-0051, 2026-12-22).

## Scope
**In**
- A new ADR amending ADR-0050 with the decisions above, written first and accepted by the user.
- Core: the window after an undo and its step; undo pending again from the second Backspace's release on; the plan that
  deletes the undone text, types nothing and keeps the layout the undo restored.
- Every kind of correction: layout, typo, combined, pair.
- Afterwards the token is empty and the token before it the previous one; the word typed anew is decided as the first time
  (ADR-0043). The rule of undos counts nothing more, and the deletion records no exception.
- `EngineSettings`: the option and the window's length, applied live.

**Out:** the stored settings and their controls (106); undo from the journal (ADR-0028).

## Notes
- **From 105:** `TokenBuffer.Saved` has the undone token and the one before it; for a pair the text to delete is the undone
  correction's as-typed text, both words. `ReplacementPlan` with an empty text has not been used under a closing yet: check it on
  both platforms. The second Backspace is held, so its release reaches the engine as the key-up the gate swallows.
- Where the text cannot be read, the undo itself goes on (ADR-0025's ticket 027): nothing came between it and the third
  Backspace, so the deletion is proposed to do the same. The ADR says so or not.

## References
ADR-0021, 0025, 0043, 0050; ARCHITECTURE §5.1, §5.6; CONTEXT: undo window, undo, undone token, gate arming.

## Projects and interfaces
`Core` (`Engine`, `TokenBuffer`, `EngineSettings`), `Platform.Fake`, golden suite; `Platform.Abstractions` only if a deletion needs
to be told from an undo.

## Acceptance criteria
- [x] The ADR, accepted by the user. ADR-0051, 2026-12-22.
- [x] Option on: `ghbdtn␣`, three Backspaces → empty text, the layout before the correction; `ghbdtn␣` typed anew converts
      (golden). `undo/third-backspace`, `-then-again`, `-after-a-word`, `-unreadable-then-again`;
      `DeletionWindowTests.TheThirdBackspace_DeletesTheUndoneText_AndKeepsTheLayoutTheUndoRestored`.
- [x] The same for a typo and a combined correction; `yt ,ele␣` corrected as a pair, three Backspaces → both words gone and the
      text before them untouched (golden). `undo/third-backspace-typo`, `-combined`, `-pair`, each with `-then-again`.
- [x] Option off, the default: the third Backspace deletes one letter (golden). `undo/third-backspace-off-by-default`.
- [x] After the window's timeout, any other key, a click or a focus change, and for a Backspace held down: letter by letter.
      `AnyOtherKeyOrAResetTrigger_ClosesTheWindow` (9), `TheWindow_LastsItsOwnLength_FromTheUndo` (6),
      `TheUndosBackspaceHeldDown_DeletesLetterByLetter_AndClosesTheWindow` (2); golden `undo/third-backspace-after-its-window`.
- [x] Where the text before the caret is not the undone text, the Backspace is ordinary.
      `WhereTheTextBeforeTheCaretIsAnother_TheBackspaceIsOrdinary`.

## Test plan
Core tests on fake time and golden streams; `InputGateTests` if the gate changes; repeated runs per `docs/TEST-STABILITY.md` §2.
An E2E test on Windows lands with 106.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (counts below)
- [x] EvalHarness gates (in CI, below)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#109`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-22)
- **Design:** the deletion window is the engine's undo window in a second role (`UndoWindow.DeletesUndoneText`), so everything
  that closes the one closes the other, and the gate needs no change: undo pending is published a second time. Undo and
  deletion share `Engine.ReplacesTheBackspaceAsync` (verify, inject, release the Backspace where it fails).
  `TokenBuffer.DeleteCurrent` leaves the buffer as if the keys had been taken back one by one; after a pair the previous token
  goes too, as it was the pair's short word. `CorrectionOutcome.UndoneTextDeleted` is new.
- **An empty plan text on both platforms:** already covered on Windows (`CorrectionEventsTests.Of_OnlyDeletes_WhenThePlanTypesNothing`,
  `InputGateTests.UndoPending_IsArmedAgainByANewPublication_…`); the fake platform needed nothing.
- **Golden format:** the setup key `third=deletes`; `-` in `expected` stands for an empty text.
- **Checked by mutations:** 14, each reverted. One survived at first and got a test: settings applied live must leave an open
  undo window alone (`SettingsAppliedWithTheOptionOff_LeaveAnOpenUndoWindow`).
- **Tests:** Core.Tests 1949 (+56: 44 in `DeletionWindowTests`, 12 golden cases). On Linux 3796 in 8 projects, none failed or
  skipped. No older test changed.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests run on fake time and the fake platform, with no wall
  clock, thread or session of their own, so no check applies but *Failures name their cause*: each asserts the text or a count.
- **Repeated runs** (§2): Core.Tests 10 of 10 locally beside LangPackBuilder.Tests.
- **CI:** [run 51106203962](https://github.com/AlexLikholay/lang-switcher/actions/runs/51106203962) (push) on `8e49402`: all 9 jobs
  green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4822 tests in 11 projects, on
  `ubuntu-latest` 3796 in 8, none failed or skipped.
- **Open for later tickets** (also noted there): 106 (the stored settings, their controls and mapping, the E2E test).
