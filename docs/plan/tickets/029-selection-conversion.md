# 029 — Selection conversion (Core) [cloud]

| Field | Value |
|---|---|
| Milestone | M2 — Core on the fake platform + golden pairs |
| Environment | `cloud` |
| Size | S |
| Status | Done |
| Blocked by | 028 |
| Blocks | 072 |

## Goal
Manual conversion of a UIA-reported (or clipboard-obtained) selection, per ADR-0025.

## Scope
**In**
- Triggered by the manual hotkey when `ISelectionReader` returns a non-empty selection within its timeout (and by the explicit "convert selection" hotkey through `IClipboardBridge`).
- Per word: detect the source layout by script (Cyrillic: letters unique to ru or uk, else the current or last manual layout of that script) and recover its key sequence via the inverse layout map.
- Each press converts the whole selection to the next target language; words already in the target's script stay; non-letters are preserved; the last step returns to the original.
- A documented maximum selection length; longer selections are ignored (fail-safe).
- Plan types over the selection; layout switches as in 028.
- **From 020:** `FakeTextSurface.Select(start, length)` sets the selection that `FakeSelectionReader` and `FakeClipboardBridge` read (each with `Delay` and an availability switch); a plan typed over the selection replaces it.
- **From 028:** `DecisionPolicy.ManualTargetsFor` gives the texts of a token's manual conversion (other installed layouts of enabled languages with a pack, other text than the text on screen, best score first, identical renderings as one text in its best layout); the engine's conversion cycle (`Engine.ConvertManuallyAsync`, `StartCycle`, `EndCycle`) types each press's text under no closing, closes the undo window and counts the text it ends on (learning, journal `IsManual`, context history). A selection cycles per press to the next target language (ADR-0025), so it needs its own texts, but the hotkey (`ManualConversionHotkey`), the cycle's end and its counting can be shared; decide whether a selection's conversion is learned (its words have no keys).

**Out:** UIA/clipboard implementation (072).

## References
ARCHITECTURE §5.6; ADR-0014, ADR-0025.

## Projects and interfaces
`Core` (selection converter), `Core.Tests` with `FakeSelectionReader` / `FakeClipboardBridge`.

## Acceptance criteria
- [x] `ghbdtn vbh` → `привет мир`; `руддщ цщкдв` → `hello world`. `SelectionConversionTests.GhbdtnVbh_Selected_DoubleRightCtrl_BecomesПриветМир_InRussian_TypedOverTheSelection` (the plan types over the selection under no closing), `РуддщЦщкдв_Selected_BecomesHelloWorld_InUs`, `ACyrillicWordOfLettersCommonToRussianAndUkrainian_IsConverted_…`; also `CapitalLetters_StayCapital`, `TheTexts_AreOrderedByScore_IdenticalTextsAreOne_InTheLayoutThatScoresBest`, `ALanguageDisabledInTheSettings_IsNoTarget`, `TheLayoutSwitchedTo_IsTheCurrentLayoutOfTheTargetLanguage_…` (2).
- [x] `привіт` (uk-only letter) → en `ghbdsn`. `Привіт_WithALetterOfUkrainianOnly_BecomesGhbdsn_InEnglish_ThoughRussianIsTheCurrentAndLastManualLayout`; the source layout's other rules: `AWordTwoLayoutsOfItsScriptTypeWithDifferentKeys_Stays_WhenNeitherIsCurrentNorTheLastManualOne`, `…_IsTypedWithTheKeysOfTheCurrentOrTheLastManualOne` (2), `ALayoutThatTypesALetterOutsideItsLanguagesAlphabet_IsNoSourceOfIt`, `AWordOfLettersOfNoOneLanguage_OrOfTwoScripts_OrOfALetterNoPackKnows_Stays` (3).
- [x] `hello мир` converted to ru → `руддщ мир` (Cyrillic word unchanged). `HelloМир_ToRussian_IsРуддщМир_TheCyrillicWordUnchanged_AndToEnglish_HelloVbh`.
- [x] Punctuation, digits and line breaks are preserved. `PunctuationDigitsAndLineBreaks_ArePreserved` (`\r\n`, `\n`, `\t`, edges, an inner `/`), `KeysBetweenLetters_TypeTheirLettersInTheTarget_KeysAtTheEdgesStay`, `ALetterThatTheTargetTypesAsPunctuation_IsConverted`, `AWordWithALetterWhoseKeyTheTargetLayoutDoesNotRender_StaysWhole`, `ASelectionWithNothingToConvert_ChangesNothing`.
- [x] Cycling returns exactly the original selection. `Cycling_ReturnsExactlyTheOriginal_InTheLayoutActiveBeforeTheFirstPress_DeletingEachTextBeforeTheNext` (a `\r\n` is one Backspace); `ALaterPress_VerifiesTheTextBeforeTheCaret_AndAMismatchEndsTheCycle`, `OnAFocusThatCannotReadItsText_ALaterPressIsNotVerified`, `ASwitchThatIsNotConfirmed_EndsTheCycle`.
- [x] Over-long selection → no change. `ASelectionOfTheMaximumLength_IsConverted_ALongerOne_IsNot_AndNothingElseHappens` (256 and 257 UTF-16 units), `ASelectionWithACharacterOutsideTheBasicPlane_IsNotConverted`.

## Test plan
Unit tests and fake-platform streams; golden pairs above.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason (28 of the 37 first `SelectionConversionTests` failed against stubs that compiled: no selection read, no command; the 9 that expect nothing to happen passed, as they should; 4 of the 9 Platform.Fake tests failed before `KeystrokeScript.Select` and the `\r\n` Backspace existed; the `FakePlatform` text overload was written with its test; 6 tests added after the mutations below)
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green (no skipped tests): 1524 tests on Linux in 8 projects
- [x] EvalHarness gates: n/a (EvalHarness arrives in 050)
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated (ARCHITECTURE §5.6; CONTEXT: selection conversion, source layout; tickets 032, 072, 074, 090, 092; ROADMAP board); commit message references `#029`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-04)
- **Decisions (user, 2026-12-04)**, asked before the tests were written:
  - *Counting:* nothing: no implicit learning, no journal entry, no context-history label (the keys are recovered, not typed); content-free counters only.
  - *Characters between letters* are converted where their key types letters in the target layout (`k.,jdm` → `любовь`); the edges of a word stay (`;tyf` → `;ена`, `,eltn` → `,удет`, `ghbdtn,` → `привет,`). The first question's option gave `;tyf` → `жена` as an example, which contradicted its own rule; asked again, the user chose inner characters only.
  - *Maximum length:* 256 UTF-16 units.
  - *Later presses:* Backspaces over the text the press before typed, a `\r\n` one; a selection with a character outside the BMP is not converted.
- **Read from the docs, not decided anew** (the safer reading where they say less):
  - A non-empty selection that does not convert changes nothing: the last word's Backspaces would delete the selection.
  - The selection is read only where the focus snapshot can read it (`CanReadSelection`), within 30 ms, the caller's deadline as for verification (ADR-0032); the clipboard copy within 100 ms (072 measures it). Password fields convert nothing; an unknown status is allowed, as in 028.
  - *Source layout:* "current or last manual layout of that script" is applied to every script; where neither is among the layouts that can be the source, any of them is taken when they all type the word with the same keys (ru and uk type their common letters alike), else the word stays.
  - *Target layout* of a language: the current, else the last manual layout of its script, else the first installed. *Order:* the sum of the converted words' scores with the context prior (as 028 orders by score), equal scores in installed order.
  - After a selection's text is typed the token buffer forgets what it holds and the next token is incomplete (it joins text the buffer never saw); the cycle closes the undo window.
- **Design** (Core internal unless said): `SelectionConversion` (`MaxLength`, `IsConvertible`, `Words`, `KeysOf`, `BackspacesFor`), `SelectionTarget`, `DecisionPolicy.SelectionTargetsFor`; `ConvertSelectionCommand` (an engine input); `Engine.ConvertSelection()` and a public constructor with `ISelectionReader` and `IClipboardBridge` (the two before read no selection); private `ConvertSelectionAsync`, `StartSelectionCycleAsync`, `ConvertSelectionStepAsync`, `MayConvert`, record `SelectionCycle`. Platform.Fake: `KeystrokeScript.Select(start, length)` (a mouse-down and the selection), `FakePlatform(installed, current, script, text)`, and a Backspace deletes a `\r\n` as one.
- **Tests:** Core.Tests 789 (42 more: `SelectionConversionTests` 42), Platform.Fake.Tests 689 (9 more). The solution has 1524 tests on Linux.
- **Checked:** 38 mutations, each reverted. 36 fail the tests meant for them (the undo window left open, a fallback to the last word, the buffer not forgotten, verification skipped or asked on an unreadable focus, password and unknown statuses, `CanReadSelection` ignored, the 30 ms deadline, an unconfirmed switch kept, the cycle not ended by keys, the clipboard path, the command converting a token, the length limit both ways, surrogates, the `\r\n` count, edges and inner characters both ways, the alphabet, disagreeing keys, no agreement fallback, the current and last manual source and target layouts, the same script converted, an unrendered letter kept, the original as a step, deduplication and its best layout, the score order, a disabled language). At first 6 survived (verification of a readable field stood in for the fallback rule; no test had the case of an inner key typing other punctuation, a layout typing letters outside its alphabet, an unrendered letter, a disabled language, the target layout's choice); tests were added. Two survive by design: Caps Lock entries in the inverse map (they type the letters Shift types in every committed snapshot) and the check that a word's source languages share one script (no two packs of different scripts share a letter); they stay as defence in depth.
- **Known limitations** (each owned by the ticket named): the platform's reader, bridge, line breaks and Backspace semantics (072); the chord and its swallowing (074); the hotkeys' settings (094); wiring (090).
- **CI:** [run 47335079789](https://github.com/AlexLikholay/lang-switcher/actions/runs/47335079789) (push) on `e0a8624`: both jobs green (Linux 104 s, Windows 99 s); on `ubuntu-latest` 1524 tests in 8 projects, on `windows-latest` 1956 in 11 (Core.Tests 789 on both), none failed or skipped.
- **Open for later tickets** (also noted in those tickets): 032, 072, 074, 090, 092.
