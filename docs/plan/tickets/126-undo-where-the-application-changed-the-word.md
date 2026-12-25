# 126 — Undo where the application changed the corrected word [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Done |
| Blocked by | 105, 118 |
| Blocks | 104 |

## Goal
In Word, at the start of a sentence, the second Backspace undoes a correction as it does everywhere else.

## Found (manual round of 118, 2026-12-25, Windows 11, Word)
- `ghbdtn␣` first in a line becomes `Привет␣`: Word makes the first letter of a sentence a capital once the Space comes. The second Backspace then deletes one letter instead of undoing.
  **In the middle of a sentence undo works** (the user, the same day), so the capital is the cause.
- *Why:* the undo asks the verifier whether the text before the caret ends with the correction's text (`привет`), finds `Привет`, and lets the Backspace through (`Engine.ReplacesTheBackspaceAsync`,
  `VerifyMismatch`). `UndoWindowTests.WhenTheApplicationChangedTheCorrectedText_TheUndoMismatches_AndTheBackspaceIsOrdinary` holds this behaviour. The log of the round has 3 `VerifyMismatch` in each of the two
  ten-minute periods concerned; it does not name the application.
- *Ruled out by the user's checks:* Word switching the keyboard layout to that of the text (the option is off, the tray's language does not change).
- *Probable, not checked:* the same with an apostrophe, as Word can type `’` for `'` (`don't`, 118).
- ADR-0044 already ignores the case of the first letter for the deletion rule, for the same reason.

## Scope
**In**
- The undo's verification takes the correction's text with its first letter in the other case, and `'`, `’` and `ʼ` as one character. The number of characters to delete does not change.
- Whether the same holds for the third Backspace (ADR-0051), the undo from the journal (ADR-0028), the conversion cycle and *accept typo fix*, which verify a text the application may have changed alike.
- Whether a *correction* may ignore the case of the first letter too: `cgfcb,j` at a sentence start in Word stays as typed, probably for the same reason (034, noted in 098).
- A new ADR (amends ADR-0008, ADR-0025 or ADR-0050), accepted by the user before code.

**Out:** any other change an application makes to the text: undo stays off there.

## References
ADR-0008, 0025, 0028, 0044, 0045, 0050, 0051, 0071; ARCHITECTURE §5.5 step 2, §5.6; tickets 027, 034, 071, 098, 105, 109.

## Projects and interfaces
`Core` (`Engine`, `ITextVerifier`), `Platform.Windows` (`CaretTextComparison`), `Platform.Fake`.

## Acceptance criteria
- [x] The ADR: ADR-0071, accepted by the user on 2026-12-25, before the code.
- [x] On the fake platform: `ghbdtn␣` that the application makes `Привет␣`, then two Backspaces, gives `ghbdtn` and the US layout; so does a word whose apostrophe the application changed. `UndoWindowTests.WhereTheApplicationCapitalisedTheCorrectedText_…`, `…ChangedTheApostrophe_…` (3); golden `undo/application-capitalised-it`.
- [x] Text that differs in anything else is still a mismatch, and the Backspace goes through. `UndoWindowTests.WhenTheApplicationChangedTheCorrectedText_…` (5); `CaretTextComparisonTests.AnyOtherChange_Differs` (8).
- [x] Manual round in Word: first in a line, in the middle of a sentence, `don't` (below).

## Test plan
Core tests with the text surface's autocorrect hook; `CaretTextComparison` tests with repeated runs (`docs/TEST-STABILITY.md` §2); the manual round in Word.

## Definition of Done (CLAUDE.md)
- [x] Acceptance criteria restated, tests listed, task list created
- [x] Tests written first and observed failing for the right reason
- [x] Smallest change that makes them pass
- [x] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [x] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [x] Docs updated; commit message references `#126`
- [x] Report: what was done, test counts, deferred items, open questions

## Implementation notes (2026-12-25)
- **Decisions of the user** (ADR-0071): the tolerance holds wherever verification is asked, automatic corrections included; `‘` (U+2018) counts as an apostrophe too.
- **What changed:** one comparison, `ITextVerifier.EndsWith` in `Platform.Abstractions`, used by `CaretTextComparison` and `FakeTextVerifier`. No engine code, threshold or plan changed.
- **`'nj` alone** still stays: the decision leaves it, as its `'` may open a quotation. In a pair (`'nj ltkfnm`) it converts.
- **Changed expectations of older tests,** each by ADR-0071; each keeps its mismatch with another difference, and the capital has a test of its own: the undo's mismatch (`UndoWindowTests`), the third Backspace's
  (`DeletionWindowTests`), a selection's later press (`SelectionConversionTests`), the fake verifier's (`FakeTextVerifierTests`).
- **Tests:** 5548 on Windows in 11 projects (5503 before), none failed or skipped, `RequiresDesktop` included. 29 of the new cases failed before the change.
- **Checked by mutation:** 5 in the comparison, each failing a test.
- **Stability self-check** (`docs/TEST-STABILITY.md` §1): the new tests compare strings or run on fake time; no check applies. **Repeated runs** (§2): the changed classes of Core.Tests and Platform.Fake.Tests 10 of 10 each, side by side;
  `CaretTextComparisonTests` 50 `windows-latest` runs, 0 failures ([51815856360](https://github.com/AlexLikholay/lang-switcher/actions/runs/51815856360)).
- **Manual round in Word** (the user, Windows 11, Release build of this branch, packs of its CI run), every line as expected: `ghbdtn␣` first in a line gives `Привет␣`, and two Backspaces restore `ghbdtn` and EN; the same after
  `hello␣`; `вщтэе␣` gives `don't␣`, and two Backspaces restore it and RU; `cgfcb,j␣` first in a line gives `Спасибо␣`; `gj'njve␣` in the middle gives `поэтому␣`.
- **CI:** [run 51815854243](https://github.com/AlexLikholay/lang-switcher/actions/runs/51815854243) (push) on `e9f9fae`: all 9 jobs green (both test jobs, packs, the five quality gates, perf gate);
  5548 tests in 11 projects on `windows-latest`, 4432 in 8 on `ubuntu-latest`, none failed or skipped.

### Open for later tickets
- 098: whether an application that capitalises while typing gives the capital back after a correction.
