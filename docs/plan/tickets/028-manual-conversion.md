# 028 — Manual conversion of the last word + learning [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | M |
| Status | Done |
| Blocked by | 023, 026 |
| Blocks | 029, 032, 060, 074 |

## Goal
Double Right Ctrl converts the last word with cycling, switches the layout and learns from repetition (ADR-0014, ADR-0025, ADR-0027).

## Scope
**In**
- Detector: two Right Ctrl press/release cycles, no other key between, ≤ 300 ms apart (configurable); Ctrl is never swallowed.
- Target: the current token, or the just-finished token only if its boundary was Space.
- Candidates: every candidate layout, OOV allowed; veto, thresholds and eligibility bypassed; ordered by score, then the original; identical renderings deduplicated.
- Cycling state; switches the layout to the target; returning to the original restores the layout active before the first press.
- `PasswordField` → no-op; `PasswordStatus.Unknown` → allowed.
- Learning: in-memory counters per (K with Shift/Caps ignored, target language); at 2 → learned user-lexicon entry via `IUserStore`.
- "Add last word to dictionary" command (tray menu, optional hotkey — ARCHITECTURE §5.6): adds the last finished token's on-screen text to the user lexicon of its language (source `manual`); no-op in password or `Unknown` fields.

- **From 013:** a manual conversion is injected without a held gate (`heldGate: null`), after the openings asked for before; the injector refuses it (`NotInserted`) while Ctrl, Alt or Win is down, so convert on the second Right Ctrl release, not its press.
- **From 020:** `KeystrokeScript.Press(KeyKind.RightCtrl)` presses and releases Right Ctrl alone; `FakeTextInjector` applies a plan without a held gate at once, and a switch can take `FakeLayoutService.SwitchLatency`.
- **From 021:** `TokenBuffer.Current` is the current token and `TokenBuffer.Previous` the just-finished one, with the kind of the boundary that ended it (`BoundaryKind.None` when there is none: a reset trigger, a second boundary or a Backspace with no key of the current token to take back drops it). The buffer keeps nothing in a password field or while the focus is not classified. An incomplete token (`Token.IsIncomplete`) is not the text before the caret, so its Backspace count is unknown: converting it manually would damage the text.
- **From 023:** the policy's candidates are the other installed layouts of an enabled language with a pack that interpret the token and type other text than the as-typed text; identical renderings are deduplicated by the whole rendering, edges included (ARCHITECTURE §5.4 step 5). Eligibility looks up the rendering of the candidate's core, and exceptions are matched on the candidate's core keys: a learned user-lexicon entry is that core's rendering, counted per those keys, so that the next automatic decision finds it.
- **From 026:** a manual conversion should go the same way as an automatic one (`Engine.ConvertAsync`): verification only where the focus can read its text (`CanReadText`), a `Mismatch` aborts, then inject, switch, journal, context history. After `Partial` the buffer forgot its previous token (`TokenBuffer.ForgetPrevious`), so there is nothing to convert manually; after an engine fault the buffer was reset and the next token is incomplete.
- **From 027:** after an undo the token buffer keeps the as-typed token as its previous token, with its Space (decision of 2026-12-04), so the manual conversion of the just-finished token reaches it; the exceptions the undo recorded do not bind manual conversion (it bypasses them, ADR-0014). Double Right Ctrl is a modifier-only press and does not close an open undo window: a manual conversion must close it (`Engine.CloseUndoWindow`), or a Backspace after it would undo the automatic correction with text that is no longer before the caret. `DecisionPolicy.UndoExceptionsFor` gives a conversion's exceptions (every language of the text's layouts); `Engine.UndoAsync` shows the undo plan (backspaces for the text and its Space, the as-typed text, Space).

**Out:** selection (029); hotkey assignment and alternatives (074/094).

## References
ARCHITECTURE §5.6; ADR-0013, ADR-0014, ADR-0025, ADR-0027; CONTEXT: manual conversion, implicit learning, user lexicon.

## Projects and interfaces
`Core` (manual conversion, learning), `Core.Tests` on `Platform.Fake`.

## Acceptance criteria
- [x] `ghbdtn` + double Right Ctrl (no boundary) → `привет`, layout ru; again → original `ghbdtn`, previous layout (the identical uk rendering is skipped). `ManualConversionTests.Ghbdtn_DoubleRightCtrl_BecomesПривет_InRussian` (plan under no closing), `Ghbdtn_DoubleRightCtrlAgain_IsTheOriginalAgain_InThePreviousLayout_TheIdenticalUkrainianTextSkipped`; also `TheTexts_AreOrderedByScore_ThenTheOriginal_AndCycleAround`, `IdenticalTexts_AreOneText_InTheLayoutThatScoresBest` (2), `ALayoutOfALanguageDisabledInTheSettings_IsNoText`, `TheJustFinishedToken_IsConverted_AfterASpace_WithItsSpace`, `AfterTheCurrentTokenWasStarted_TheJustFinishedTokenIsNotReached`, `AnIncompleteToken_IsNotConverted`.
- [x] OOV: `vfif` → `маша` although not in the fixture lexicon. `AnOovText_IsConverted`; every other automatic rule bypassed: `EveryAutomaticRule_IsBypassed_AShortWord_AWordOfTheCurrentLanguage_AnException` (`ns` → `ты`, `hello` → `руддщ`, `ghbdtn` with an exception en→ru → `привет`).
- [x] After an Enter boundary, double Right Ctrl does nothing to the previous token. `AfterAnEnterOrTabBoundary_DoubleRightCtrl_DoesNothingToThePreviousToken` (Enter and Tab, on a field without verification).
- [x] Two manual conversions of `ghbdtn` / `Ghbdtn` to ru → learned entry; one conversion then an engine restart → no entry (counter not persisted). `TwoManualConversionsToRussian_OfGhbdtnAndGhbdtnCapitalised_LearnAnEntry` (`Привет`, `learned`), `OneManualConversion_ThenARestart_LearnsNothing`, `ALearnedEntry_MakesTheTextEligible`, `OnlyTheTextACycleEndsOn_IsLearned`; `LearningCountersTests` (5).
- [x] In a password field → nothing happens and nothing is buffered. `InAPasswordField_NothingHappens`, `InAFieldOfUnknownPasswordStatus_TheTokenIsConverted`.
- [x] Right Ctrl, then a letter, then Right Ctrl → not a hotkey; 400 ms apart → not a hotkey. `RightCtrl_ALetter_RightCtrl_IsNoHotkey`, `RightCtrlTwice_IsAHotkeyOnlyWithin300Ms` (300 ms: hotkey; 400 ms: none); `ManualConversionHotkeyTests` (20: release-to-press 300/301 ms, a press held over 300 ms, another key-down or a modifier between, key-ups of other keys, auto-repeat, other modifiers held, Left Ctrl, reset triggers, a focus change, the engine's own switch, four taps as two hotkeys).
- [x] "Add last word" after typing `kek␣` in US → en user-lexicon entry `kek`; afterwards `kek` is vetoed from conversion; in a password field nothing is added. `AddLastWord_AfterKekSpaceInUs_AddsKekToTheEnglishUserLexicon_WhichThenVetoesIt` (with `WithoutTheWord_KekSpaceIsConverted` as its control), `AddLastWord_InAPasswordFieldOrOneOfUnknownStatus_AddsNothing` (2), `AddLastWord_AddsTheCoreOfTheWord_WithoutItsPunctuation`, `AddLastWord_AfterACorrection_AddsTheCorrectedWordToItsLanguage`, `AddLastWord_AfterACorrectionToATextOfTwoLanguages_AddsNothing`, `AddLastWord_AfterTheWordWasDeleted_AddsNothing`.

## Test plan
Replayed streams with fake time on the fake platform; golden pairs above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (39 of the 741 Core tests failed against stubs that compiled: no detection, no cycle, no learning, no marks; the tests that expect nothing to happen passed, as they should; 7 tests added or tightened after the mutations below)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1473 tests on Linux in 8 projects, 1905 on Windows in 11 (CI)
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.6; CONTEXT: manual conversion, conversion cycle, last word, implicit learning, engine input; tickets 029, 030, 032, 041, 060, 074, 091, 092, 094; ROADMAP board); commit message references `#028`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decisions (user, 2026-12-04)**, asked before the tests were written:
  - *Timing:* the second press comes at most 300 ms after the first release; a press held longer than 300 ms is no tap; no other key-down (a modifier's included) and no buffer reset trigger between. It converts on the second release.
  - *Bypassed rules:* every automatic one: length, token filter, veto, exceptions, eligibility and thresholds. The preconditions stay: a complete token with no dead key that the shown layout types, candidates of enabled languages with a pack.
  - *Counting:* once, when the conversion cycle ends, for the text it ends on, unless it is the original: learning, the journal and the context history. Texts passed through on the way are not learned.
  - *Afterwards:* a token converted manually is never decided automatically (`NoAction(ManuallyConverted)`); a switch that is not confirmed forgets the token.
- **Read from the docs, not decided anew** (the safer reading where they say less):
  - *The text on screen* of the previous token is the last word's, not always its rendering in the current layout: a correction that kept the layout (`nfr` → `так`, a text of ru and uk) or whose switch was not confirmed shows its text in another layout. The cycle's original is that text, in the layout active before the first press.
  - *Identical renderings* are one text in the layout that scores best, the first installed of equal ones; the original comes last; the cycle wraps around.
  - *Verification* as for an undo: a mismatch stops the conversion (and forgets the token, since the buffer no longer matches the text), `Unavailable` does not; no verifier call where the focus cannot read its text. A plan the platform refuses (`NotInserted`) ends the cycle; one inserted in part forgets the token.
  - *The learned entry* is the candidate's core rendered in its layout, as the conversion that reached the count typed it (`Ghbdtn` second: `Привет`); the counter's key is the core keys with Shift and Caps Lock ignored, AltGr kept.
  - *The context history:* the kept text's language, in place of the token's own label where it had one (a correction's or a veto's), as the undo does (027).
  - *Add last word:* the tray click is a buffer reset trigger and the menu takes the focus, so the engine keeps the *last word* apart from the buffer: the last finished token (an empty one leaves it), the layout its text is shown in, that text's language and its focus's password status; corrections, undos and manual conversions update it; a Backspace with the current token empty, a fault, a partly inserted plan and a forgotten token drop it. The command adds its core (`kek?` → `kek`), source `manual`, only where the focus was `NotPassword`, and nothing where the language is unknown (a text of ru and uk layouts).
- **Design** (Core internal unless said):
  - `ManualConversionHotkey` (interval a constructor parameter, `DefaultInterval` 300 ms), `LearningCounters` (threshold 2, memory only), `ManualTarget`, `AddLastWordCommand` (an engine input); `DecisionPolicy.ManualTargetsFor`.
  - `Engine.AddLastWordToDictionary()` (public, any thread); private `ConvertManuallyAsync`, `StartCycle`, `EndCycle`, `Forget`, `FollowTokenEnded`, `ShownAfterCorrection`, `AddLastWord`; records `ConversionCycle`, `LastWord`.
  - `Token.IsManual`, `Token.IsLabelled`; `TokenBuffer.Apply(InputEvent)` returns whether a boundary ended the token; `MarkManual`, `MarkLabelled`, `ForgetCurrent`; a token taken back to nothing loses its marks.
  - `NoActionReason.ManuallyConverted` (after `Incomplete`), `CorrectionOutcome.ManuallyConverted`, `CorrectionJournalEntry.IsManual`.
- **Tests:** Core.Tests 747 (72 more): `ManualConversionTests` 44, `ManualConversionHotkeyTests` 20, `LearningCountersTests` 5, `TokenBufferTests` 3 more; `TestUserData.AddedWords`. The solution has 1473 tests on Linux.
- **Checked:** 28 mutations, each failing the tests meant for it, then reverted (the cycle not ending on keys or a focus change, the undo window left open, the Space boundary not required, the shown layout ignored, learning on every count or of the original, the unconfirmed switch or a mismatch not forgetting the token, verification asked on an unreadable focus, the label appended, `Unknown` allowed for add-word, the whole token added, a Backspace not dropping the last word, the correction not updating it, the manual mark off, no filter of the on-screen text, no score order, the worse identical layout kept, disabled languages allowed, the hotkey's hold, gap, reset and modifier rules, Shift kept by the counters, the buffer's marks not cleared). At first 7 survived, because verification of a readable field stood in for the rule, or no test had the case (the cycle ended by a focus change, identical texts with the better layout second, a disabled language); the tests were tightened or added. Two survive by design: the password-field and incomplete-token checks in `StartCycle`, which the buffer already guarantees (it keeps nothing there, and no previous token stands behind an incomplete current one); they stay as defence in depth.
- **Known limitations** (each owned by the ticket named): selection (029); the platform's Right Ctrl and alternatives (074), the interval from the settings (094); the tray command (091); journal actions on manual entries (092); the store persisting learned and manual words (060); case of learned entries (041).
- **CI:** [run 47326642647](https://github.com/AlexLikholay/lang-switcher/actions/runs/47326642647) (push) on `ca397e3`: both jobs green (Linux 81 s, Windows 118 s); on `ubuntu-latest` 1473 tests in 8 projects, on `windows-latest` 1905 in 11 (Core.Tests 747 on both), none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 029, 030, 032, 041, 060, 074, 091, 092, 094.
