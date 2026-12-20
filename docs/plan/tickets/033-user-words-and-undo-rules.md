# 033 — User words, undo without an exception, typing a word again [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | M |
| Status | Done |
| Blocked by | 027, 028, 061, 071, 085, 091 |
| Blocks | 034, 093 |

## Goal
A word the user added to the dictionary converts, and a correction taken back or deleted leaves no trace: the same word typed
again converts again (ADR-0043).

## Scope
**In**
- Decision 1: the user's word overrides Evidence.
- Decision 2: an undo records no exception by default; it removes the correction's label.
- Decision 3: an incomplete token after a Backspace is proved whole by count or by reading; the verifier's new question in
  `Platform.Abstractions`, `Platform.Windows` and `Platform.Fake`.
- Decision 4, first rule: exceptions after N undos, layout and typo alike; counters in memory; settings (off, N = 3, 1–10) in
  `UserSettings`, `SettingsStore` and `EngineSettings`.

**Out:** exceptions after other deletions (034); the settings' controls (093).

## References
ADR-0043; ADR-0013, 0014, 0025, 0027, 0035; ARCHITECTURE §5.1, §5.4 steps 6–7, §5.5 step 2, §5.6, §5.7 step 8, §8.

## Projects and interfaces
`Core`, `Platform.Abstractions` (`ITextVerifier`), `Platform.Windows`, `Platform.Fake`, `UserData`, `App`
(`EngineConfiguration`), their tests; golden suite.

## Acceptance criteria
- [x] `asdfjkl;␣` on US with `фіваолдж` in the user lexicon converts after English labels, and where the text cannot be read; without the entry it stays as typed. Golden `en-uk/asdfjkl-user-lexicon-after-english`, `forbidden/asdfjkl-no-user-word`; on the real packs `data/eval/regression/user-words.tsv` (3 cases); `ScoredTokenTests.AWordOfTheUserLexicon_ConvertsUnderAct_AsNoOtherWordDoes`.
- [x] A user word still yields to the filter, the veto, an exception, the Margin and verification; typo and pair sets are unaffected. `ScoredTokenTests.AWordOfTheUserLexicon_StillNeedsTheMargin_AndAScore`, `…TheTieBreakPicks_…`, `WithUnavailableThresholds_…`; golden `forbidden/hello-user-word-on-its-keys`, `forbidden/ghbdtn-user-word-with-an-exception`.
- [x] Correction, Backspace: text and layout restored, no exception, the label removed; the word deleted letter by letter and typed again converts again. `UndoWindowTests.ByDefault_AnUndoRecordsNoException_AndTheSameWordConvertsAgain`, `TheUndo_RemovesTheCorrectionsLabelFromTheContextHistory`; golden `undo/then-again`, `undo/then-deleted-and-again` (readable and not).
- [x] The corrected word selected, deleted with Backspace and typed again converts where the text can be read, and stays as typed where it cannot. `RetypedWordTests.ACorrectedWordSelectedAndDeleted_IsConvertedAgain`, `WhereTheTextCannotBeRead_…`; on Windows `AppHostTests.ACorrectedWord_SelectedDeletedAndTypedAgain_IsCorrectedAgain`.
- [x] Forbidden: keys joined to text before them (one Backspace too few or too many, a selection inside a word) stay as typed. `RetypedWordTests.KeysJoinedToTextBeforeThem_StayAsTyped` (3), `OneBackspaceMoreThanTheWord_…`, `WhereTheTextCanBeRead_TheCountAloneProvesNothing` and the rest of the class; 7 golden cases.
- [x] With the rule on, the N-th undo records the exception and the one before does not; the same for a typo correction; nothing is persisted before that. `UndoWindowTests.TheThirdUndoOfACorrection_…`, `UndosOfOtherWords_AreCountedApart`; `TypoHintTests.TheSecondUndoOfATypoCorrection_…`; `UndoCountersTests`.
- [x] Settings: defaults, range, invalid values, round trip. `SettingsStoreTests`, `EngineConfigurationTests.TheUndosBeforeAnException_AreTheSettings_OnlyWhereTheRuleIsOn`.
- [x] EvalHarness gates green, thresholds unchanged. CI below; `data/thresholds/thresholds.json` untouched.

## Test plan
Core unit tests and replayed streams; golden pairs and forbidden cases; `SettingsStoreTests`; `Platform.Windows.Tests` for the
verifier on real controls (`RequiresDesktop`); repeated runs per `docs/TEST-STABILITY.md` §2.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] EvalHarness gates
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE, CONTEXT, tickets, ROADMAP board); commit message references `#033`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-20)
- **Decisions of the user (2026-12-20):** ADR-0043, after the questions on the undo, the proof, the counter's place and typos.
- **Tightened while implementing:** the first text of ADR-0043 took the count of the Backspaces as a proof in any field. A browser's address bar completes what is typed, and the first Backspace deletes the completion, so the count is one short and the word joined a letter left over (`heпривет` in `WhereTheTextCanBeRead_TheCountAloneProvesNothing`). Where the text can be read, the reading decides now, whatever the count.
- **Design:**
  - Core: `ScoredToken.HasEvidence`; `TokenBuffer` counts what is left of the previous token (`ShowPrevious` names the text on screen, `Token.FollowsDeletion`); `Engine.DecideAsync` decides such a token as a complete one and `ConvertAsync` asks the proof; `UndoCounters`; `ContextHistories.RemoveNewest`; `EngineSettings.UndosBeforeException`.
  - Platform: `ITextVerifier.WordBeforeCaretIsAsync`; on Windows the same read as verification, which asked for one character more already.
  - UserData: `UserSettings.ExceptionRules` (`exceptionRules.afterUndos`, `.undos`); App: `EngineConfiguration`.
- **Changed expectations of older tests,** each by ADR-0043: the tests of an undo's exceptions turn the rule on (`UndosBeforeException = 1`, golden `undos=1`; the privacy sentinel too); the undo's label test expects it removed; golden `forbidden/incomplete-token` deleted the whole text of a readable field, which now converts (`en-ru/ghbdtn-in-place-of-deleted-text`): the forbidden case leaves a letter before the caret, and the old one stays for a field that cannot be read.
- **Measured** (real packs, throwaway program): ADR-0043's context.
- **Tests:** Core.Tests 1610 (+65), Platform.Fake.Tests 702 (+7), UserData.Tests 172 (+8), App.Tests 189 (+2), Platform.Windows.Tests 671 (+13), E2E.Tests 30 (+1); 4256 in 11 projects, none failed or skipped, on the dev machine.
- **Checked by mutations:** 22 in Core, each reverted; six survived at first and got tests (the label of a manual conversion after an undo, the direction of a counter, an incomplete previous token, the length on screen after an undo and a typo text, a proved token converted manually).
- **Stability self-check** (`docs/TEST-STABILITY.md` §1):
  - *Published is not idle:* the E2E test waits for undo pending before it selects the word, so that the correction is over.
  - *Leave the session as found:* it uses the session's own window and layouts.
  - *Failures name their cause:* it fails with the session's state; `WindowsTextVerifierTests` with the reads and their times.
  - *Cold first paths:* both read through the warm-up of their fixtures.
  - The others do not apply: the Core tests run on fake time.
- **Repeated runs** (§2): Core.Tests, UserData.Tests and Platform.Fake.Tests 10 of 10 each locally beside LangPackBuilder.Tests; at `79a3ed3`, 50 `windows-latest` runs each: `WindowsTextVerifierTests`, `TextVerificationTests` and `CaretTextComparisonTests` ([50603005036](https://github.com/AlexLikholay/lang-switcher/actions/runs/50603005036)) and `EngineConfigurationTests` ([50603027500](https://github.com/AlexLikholay/lang-switcher/actions/runs/50603027500)), 0 failures; `AppHostTests` and `PrivacySentinelTests` ([50603016593](https://github.com/AlexLikholay/lang-switcher/actions/runs/50603016593)), **2 failures of 50**, both `PrivacySentinelTests` at its first word, before its undo; the new E2E test passed 50 of 50.
  - *Cause:* the first verification ended at its 30 ms deadline (32.5 and 32.8 ms; `VerificationDiagnostic.DeadlinePassed`, `NoActionReason.VerifyUnavailable`), so the word stayed as typed, which is safe. That path is not this ticket's: the same tests on `master` without it (`0549eb4`, 100 runs, [50604288660](https://github.com/AlexLikholay/lang-switcher/actions/runs/50604288660)) failed 2 times with the same diagnostics (31.2 and 35.3 ms), in two other tests of `AppHostTests`. It is the late UIA read on the CI runner that ticket 009 left open (RISKS R22); no limit was changed and no test weakened.
- **CI:** [run 50602997146](https://github.com/AlexLikholay/lang-switcher/actions/runs/50602997146) (push) on `79a3ed3`: all 9 jobs green (both test jobs, packs, five quality gates, perf gate); on `windows-latest` 4256 tests in 11 projects, on `ubuntu-latest` 3366 in 8, none failed or skipped.
- **Open:** a token typed right after a click, Delete or a navigation key still counts as complete, though it may join text beside the caret (ADR-0043, not decided there). `WordBeforeCaretIsAsync` would tell where the text can be read.
- **Open for later tickets** (also noted there): 034, 092, 093.
