# 126 — Undo where the application changed the corrected word [win]

| Field | Value |
|---|---|
| Milestone | M7 — App, UI, onboarding |
| Environment | `windows-local` |
| Size | S |
| Status | Todo |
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
- [ ] On the fake platform: `ghbdtn␣` that the application makes `Привет␣`, then two Backspaces, gives `ghbdtn` and the US layout; so does a word whose apostrophe the application changed.
- [ ] Text that differs in anything else is still a mismatch, and the Backspace goes through.
- [ ] Manual round in Word: first in a line, in the middle of a sentence, `don't`.

## Test plan
Core tests with the text surface's autocorrect hook; `CaretTextComparison` tests with repeated runs (`docs/TEST-STABILITY.md` §2); the manual round in Word.

## Definition of Done (CLAUDE.md)
- [ ] Acceptance criteria restated, tests listed, task list created
- [ ] Tests written first and observed failing for the right reason
- [ ] Smallest change that makes them pass
- [ ] `dotnet build -warnaserror` and `dotnet test` fully green on Windows incl. `RequiresDesktop`
- [ ] Self-review against this ticket, ARCHITECTURE and CLAUDE.md; no dead code or untracked TODOs
- [ ] Docs updated; commit message references `#126`
- [ ] Report: what was done, test counts, deferred items, open questions
