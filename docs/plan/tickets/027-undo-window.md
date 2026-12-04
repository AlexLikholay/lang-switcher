# 027 — Undo window [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 026 |
| Blocks | 032, 060, 074 |

## Goal
Backspace right after an automatic correction undoes it, exactly as ADR-0025 defines, and teaches an exception.

## Scope
**In**
- Open the undo window only after an automatic correction whose boundary was Space; publish "undo pending" via `SetArming`.
- `UndoRequested` within 3 s → plan restoring as-typed text + Space; restore the previous layout; add an exception (K with Shift/Caps ignored, from → to, source `undo`) through `IUserStore`.
- Close on any non-modifier key other than Backspace, any buffer reset trigger, or the 3 s timeout; modifier-only presses do not close it.
- No undo window after Enter or Tab.

- **From 013:** inject the undo plan under the `UndoRequested` epoch: once it reached the target it takes the place of the Backspace, so no opening replays that Backspace, the watchdog's included (`InputGateTests.Inject_UnderAnUndoRequest_ReplacesTheBackspace`).
- **From 014:** until this ticket the engine never publishes undo pending, and an `UndoRequested` is released with its Backspace while the buffer takes a key back (`EngineTests.AnUndoRequestTheEngineDidNotAskFor_IsReleasedWithItsBackspace`); the undo replaces that.
- **From 020:** on the fake platform, `SetArming(new GateArming(…, IsUndoPending: true))` makes the fake gate hold the next Backspace as `UndoRequested` (any other non-modifier key ends undo pending); `KeystrokeScript.Wait(3000)` lets the window run out on fake time.
- **From 021:** without an undo window, an `UndoRequested` released with its Backspace is a Backspace to the buffer: it takes a key of the token back, or, with the token empty (just after a correction's Space, say), it deletes text the buffer never saw, so the next token is incomplete and the previous token dropped. The undo restores the as-typed text and its Space instead: decide here what the buffer holds afterwards.
- **From 023:** the policy matches exceptions on the candidate's core keys (`IUserStore.HasException(core keys, from, to)`; the store ignores Shift and Caps Lock), so that `ghbdtn`, `Ghbdtn` and `ghbdtn/` share one exception: add the exception for the core keys of the candidate the correction converted to, from the current layout's language to its language. `Decision.Convert` does not carry them yet: the journal entry needs the token's keys and that candidate's core. A text candidate can have layouts of two languages (`так`: ru and uk, the layout not switched): decide which directions its undo forbids. The engine takes the `IUserStore` (the constructors' sixth argument).
- **From 025:** the correction undone left its target language in the context history of its focus (ADR-0026 names what is recorded, not what undo does), so later ties there lean its way. Decide here, and ask the user, whether undo takes that label out or replaces it with the source language; `ContextHistories` (Core) has no way to take a label out yet.
- **From 026:** the engine publishes gate arming from `Engine.PublishArming` (from each focus snapshot, on change) with undo pending always false: an applied correction must now also publish undo pending, and a following key must end it. The correction journal (`Engine.Journal`, `CorrectionJournalEntry`) holds the as-typed text, the text, the boundary, the source and target layouts and whether the switch was confirmed, but no keys: undo needs what to delete (the plan's text and boundary, ADR-0025/0028) and records itself in the journal as an undo. Only an applied correction is journalled; after `Partial` the buffer forgot its previous token (`TokenBuffer.ForgetPrevious`), so no undo or retroactive step may reach it.

**Out:** platform-side Backspace swallowing (012/074); persistence (060).

## References
ARCHITECTURE §5.6; ADR-0014, ADR-0025; CONTEXT: undo, undo window, exception.

## Projects and interfaces
`Core` (undo state machine), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [x] `ghbdtn␣` corrected, then Backspace within 3 s → surface `ghbdtn␣`, previous layout restored, exception recorded. `UndoWindowTests.GhbdtnSpaceCorrected_ThenBackspaceWithin3s_RestoresGhbdtnSpace_TheLayout_AndRecordsAnException` (exception `ghbdtn` en→ru, source `undo`), `TheUndo_IsVerified_AndInjectedUnderItsOwnClosing_InThePlaceOfTheBackspace`, `TheUndo_IsJournalledAsAnUndo`, `TheUndo_ReplacesTheCorrectionsLabelInTheContextHistory_WithTheSourceLanguage`, `ATextOfTwoLanguages_IsForbiddenInBothDirections` (and `…_EvenWhereTheContextPickedOne`); verification and platform results: `WhenTheApplicationChangedTheCorrectedText_TheUndoMismatches_AndTheBackspaceIsOrdinary`, `WhereVerificationCannotTell_TheUndoGoesOn`, `WhereTheFocusCannotReadItsText_TheUndoGoesOn_WithoutAskingTheVerifier`, `AnUndoThePlatformRefuses_ReleasesTheBackspace_AndRecordsNothing`, `WhenTheWatchdogOpenedTheUndosClosingFirst_NothingIsInjected_GateTimeout`, `WhenTheLayoutCannotBeRestored_TheTextIsStillRestored_AndTheSwitchIsCounted`; `ContextHistoriesTests` (2).
- [x] Afterwards `ghbdtn␣` and `Ghbdtn␣` are not converted (exception honoured); en→uk is unaffected. `UndoWindowTests.AfterTheUndo_GhbdtnAndGhbdtnCapitalised_AreNotConverted_ButEnToUkIs` (`Привет` in the lexicon; `ghbdsn` still becomes `привіт`; the only exception is en→ru).
- [x] Backspace after 3 s of fake time → ordinary Backspace (no undo, no exception). `UndoWindowTests.ABackspace_UndoesOnlyWithin3s` (2999 ms: undo; 3000 ms: ordinary; undo pending published and ended).
- [x] Shift pressed and released before Backspace → still undo; a letter key before Backspace → no undo. `UndoWindowTests.ModifierOnlyPressesBeforeTheBackspace_StillUndo` (Shift and Right Ctrl), `AKeyOrAResetTriggerBeforeTheBackspace_ClosesTheWindow_SoTheBackspaceIsOrdinary` (8: a letter, Space, a navigation key, Ctrl+Backspace, a click, foreign input, the user's layout switch, another focus), `ABackspaceAfterTheUndo_IsOrdinary_TheUndoOpensNoWindow`.
- [x] Correction with an Enter or Tab boundary → no undo window ("undo pending" never published). `UndoWindowTests.ACorrectionWithAnEnterOrTabBoundary_OpensNoUndoWindow` (2), `NoActionAtASpace_OpensNoUndoWindow`.

## Test plan
Replayed streams with fake time on the fake platform; golden pairs above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (20 failing against stubs that compiled: no undo window, no label replacement)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1401 tests on Linux in 8 projects, 1833 on Windows in 11 (CI)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.1, §5.6; CONTEXT: undo window, undo, exception, correction journal; tickets 028, 030, 032, 060, 074, 092; ROADMAP board); commit message references `#027`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decisions (user, 2026-12-04)**, asked before the tests were written:
  - *Context history:* the undo replaces the correction's label (the newest) with the source language, as a veto would record it; where the correction recorded none (a text of several languages), the undo records the source language.
  - *Directions:* the undo forbids every language of the text's layouts (the eligible candidates that type the text converted to), whichever the tie-break picked: `так` gives en→ru and en→uk.
  - *Verification:* where the focus can read its text, the undo is verified (the text before the caret ends with the correction's text and Space); `Mismatch` releases the Backspace as typed, `Unavailable` does not stop the undo.
  - *Buffer:* after an undo the token buffer is left as it is: its previous token is the as-typed token with its Space.
- **Read from the docs, not decided anew:** the window opens only for an applied correction (026: only an applied correction is journalled); a Backspace the gate let pass while the window is open closes it like any other non-modifier key; a focus snapshot that is a buffer reset trigger closes it, a snapshot of the same focus does not; the undo's injection results follow the correction's (`NotInserted` releases the Backspace, `GateTimeout`, `Partial`).
- **Design** (Core internal):
  - `Engine`: an `UndoWindow` (its number, the correction's journal entry, a timer on the engine's `TimeProvider` that posts `UndoWindowTimeout` as an engine input after 3 s); `OpenUndoWindow` before the correction's opening, `CloseUndoWindow` on what closes it; `PublishArming()` from the followed focus and the window; `UndoAsync` verifies, injects under the `UndoRequested` epoch, switches back, adds the exceptions through `IUserStore` (now a field of the engine), replaces the label, journals the undo and opens without the closing key.
  - `DecisionPolicy.UndoExceptionsFor` gives the exceptions of a conversion, inside the decision's timed span; `Decision.Convert` is unchanged.
  - `UndoException` (core keys, from, to; prints no keys); `CorrectionJournalEntry` gains `SourceLanguage`, `UndoExceptions`, `IsUndo`; `CorrectionOutcome.Undone`; `ContextHistories.ReplaceNewest`; `Engine.ContextHistories` (internal, read by the tests).
- **Tests:** Core.Tests 675 (`UndoWindowTests` 28 cases, `ContextHistoriesTests` 2, `CorrectionJournalTests` 1; `CorrectionFlowTests`' arming test now also expects the undo pending of each Space correction; `TestUserData` keeps each exception's source).
- **Checked:** 10 mutations, each failing the tests meant for it, then reverted (no undo pending, keys not closing the window, reset triggers not closing it, a focus change not closing it, modifiers closing it, a window after Enter/Tab, no timeout, the label appended instead of replaced, `Unavailable` stopping the undo, the exceptions limited to the target language). Keys not closing the window survived at first: the fake gate ends undo pending by itself, so `AKeyOrAResetTriggerBeforeTheBackspace_…` now asserts the engine's publications too.
- **Known limitations** (each owned by the ticket named): a manual conversion must close an open undo window (028); the tracer drops the exceptions (`TracerUserData`, 060/090); journal Undo and "Never like this" (092).
- **CI:** [run 47317578025](https://github.com/AlexLikholay/lang-switcher/actions/runs/47317578025) (push) on `dc720c2`: both jobs green (Linux 89 s, Windows 152 s); on `ubuntu-latest` 1401 tests in 8 projects, on `windows-latest` 1833 in 11, none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 028, 030, 032, 060, 074, 092.
