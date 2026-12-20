# 034 — Exceptions after a corrected word is deleted [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 033, 070, 072, 073 |
| Blocks | 093 |

## Goal
The second optional rule of ADR-0043, decision 4: deleting exactly the corrected word by Delete, by typing or by pasting over
the selection records its exceptions. Off by default.

## Scope
**In**
- Knowing the selection before the key that deletes it: the keys pass the hook at once, so it must have been read before.
  Measure first, on the applications of spike 016, which way is in time (UIA's selection events, or a read after each input
  that may change the selection) and what it costs. Nothing is read while the rule is off.
- The rule in `Core`: its conditions are ADR-0043's; a selection not read in time records nothing.
- Its setting, off by default; layout and typo corrections alike.

**Out:** a cut, a paste by mouse, a Backspace over the selection; the setting's control (093).

## References
ADR-0043, ADR-0044; ADR-0027, ADR-0032; ARCHITECTURE §4.1, §5.6, §6; spike 016.

## Projects and interfaces
`Core`, `Platform.Abstractions`, `Platform.Windows`, `Platform.Fake`, `UserData`, `App`, their tests.

## Acceptance criteria
- [x] Rule on: the corrected word selected (double click, Shift+arrows), then Delete, a printable key, Ctrl+V or Shift+Insert: its exceptions are recorded once. `DeletionRuleTests.TheCorrectedWordSelectedAndDeleted_RecordsItsException_Once` (5), `TheWordWithOrWithoutItsSpace_…`, `ATypoCorrection_…`; on Windows `AppHostTests.ACorrectedWord_SelectedWithTheKeysAndDeleted_…` (4), `…SelectedWithTheMouseAndTypedOver_…`; the manual round.
- [x] Nothing is recorded for: two words, Ctrl+A over other text, part of the word, a cut, Backspace, a word typed since the correction, another focus, an unreadable field, a late reading. `DeletionRuleTests.AnotherSelection_…` (6), `CtrlA_…`, `AnotherInput_…` (13), `SomethingElseSinceTheCorrection_…`, `AFieldWhoseSelectionCannotBeRead_…`, `ADeletionBeforeTheSelectionSettled_…`, `ALateReading_…`, `ASettlingOverWithAnInputBeforeIt_…`; `AppHostTests.TwoWordsSelectedAndDeleted_…`.
- [x] Rule off: no selection is read and nothing is recorded. `DeletionRuleTests.ByDefault_…`.
- [x] The hook and decision budgets hold. `TheMouseCallback_TakesLessThanHalfAMillisecond_AtP99`, `TheCallbacks_AllocateNothing_…`; the perf gate; in use p99 13–23 µs (mouse).

## Test plan
Core tests on the fake platform; `RequiresDesktop` tests on real controls; a manual round in Notepad, Word, a browser and
Telegram.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#034`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-20)
- **Measured first** (a throwaway probe on the dev machine; RISKS log): a new selection is shown through UI Automation within 24 ms of the press that made it, within 55 ms of a burst of nine. UIA's `TextSelectionChanged` event came for every input too, but later than a reading finds the selection, and one that does not come cannot be told from no change. **Chosen:** one reading 100 ms after the last input that could change the selection, through 072's reader; spike 016's slowest application shows a typed letter after 79 ms.
- **Design:**
  - Core: `CorrectedWord` (the correction followed, the settling, whether its word is selected), `SelectionKeys` (what a key does to a selection), `Engine.FollowCorrectedWord`, the engine input `SelectionSettled`, `EngineSettings.ExceptionAfterDeletion`, `EngineMetric.SelectionRead`.
  - Platform: a new input event `MouseUp`, once no mouse button is down (`MouseButtons`): a reading after the press alone would miss what a drag adds to the selection. It resets nothing.
  - UserData: `ExceptionRules.AfterDeletion` (`exceptionRules.afterDeletion`); App: `EngineConfiguration`.
- **Read narrowly, each towards recording nothing:**
  - The corrected word is the whole token's text, punctuation included: of `привет,` a double click selects only part.
  - A retroactive pair is several words: its correction is not followed.
  - Only modifiers, the layout switch, the mouse, navigation keys and Ctrl+A may come between the correction and the deletion; Ctrl+C or Win+Space ends the following.
- **Changed expectation of an older test:** `WindowsKeyboardSourceTests.AClickInTheTestWindow_…` expects the new `MouseUp` after `MouseDown`.
- **Manual rounds** (the user, physical keys and mouse, real packs): recorded in Notepad, Google's search field, the browser's address bar and Telegram, two words each (double click and Delete; Ctrl+Shift+Left, then typing, Ctrl+V or Shift+Insert), and in Word in the middle of a sentence; two words together in Notepad recorded nothing.
  - *Word's capital:* in new documents `конечно` and `машина` were shown as `Конечно` and `Машина`, and deleting them recorded nothing. The user decided that the first letter's case does not count: ADR-0044. That change came after the rounds; it is proved by `AWordWhoseFirstLetterTheApplicationCapitalised_IsTheCorrectedWord` (4), not tried in Word again.
  - *`cgfcb,j` at a sentence start in Word* is not corrected at all (`VerifyMismatch`): an older, safe case, noted in 098.
- **Tests:** Core.Tests 1687 (+77), Platform.Fake.Tests 705 (+3), UserData.Tests 173 (+1), App.Tests 191 (+2), Platform.Windows.Tests 678 (+7), E2E.Tests 36 (+6); 4352 in 11 projects, none failed or skipped: all of them on the dev machine before ADR-0044's change (4348), Core.Tests again after it.
- **Checked by mutations:** 24 in Core, each reverted. Seven survived at first: six got tests, one showed a check made twice, which is removed. One more survives and changes nothing: an old settling's timer left running, whose number is refused.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E tests wait for undo pending before they select, and for the reading before they delete.
  - *Timing bounds:* a reading that ends at its 30 ms deadline on the runner rightly records nothing, so `AppSession.SelectUntilRead` selects once more then; no limit was changed.
  - *Leave the session as found:* the paste tests read the session's clipboard and write nothing to it.
  - *Failures name their cause:* they fail with the session's state; it named the one failure, the drag test's own first version, whose cursor moved only after the release.
  - The others do not apply: the Core tests run on fake time.
- **Repeated runs** (§2): Core.Tests, UserData.Tests and Platform.Fake.Tests 10 of 10 each locally beside LangPackBuilder.Tests, Core.Tests again after ADR-0044's change; at `fc758d7`, 50 `windows-latest` runs each, 0 failures: the six E2E tests ([50618546807](https://github.com/AlexLikholay/lang-switcher/actions/runs/50618546807)); `MouseButtonsTests`, `InputGateResetTests`, `WindowsKeyboardSourceTests` and `HookResilienceTests` ([50618554236](https://github.com/AlexLikholay/lang-switcher/actions/runs/50618554236)); `EngineConfigurationTests` ([50618561343](https://github.com/AlexLikholay/lang-switcher/actions/runs/50618561343)).
- **CI:** [run 50622992301](https://github.com/AlexLikholay/lang-switcher/actions/runs/50622992301) (push) on `ed35272`: all 9 jobs green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4352 tests in 11 projects, on `ubuntu-latest` 3447 in 8, none failed or skipped. Earlier, before ADR-0044's change, [50618547294](https://github.com/AlexLikholay/lang-switcher/actions/runs/50618547294) on `fc758d7`, green too.
- **Open:** the selection is compared by its text, so another occurrence of the same word, selected and deleted right after the correction, counts as the corrected one.
- **Open for later tickets** (also noted there): 093 (the switch), 098 (`cgfcb,j` in Word).
