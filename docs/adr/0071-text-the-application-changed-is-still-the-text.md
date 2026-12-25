# ADR-0071: A capital first letter and a typographic apostrophe are still the same text

Status: Accepted · 2026-12-25 (ticket 126; decisions of the user) · Amends ADR-0008, ADR-0025, ADR-0028, ADR-0045, ADR-0050, ADR-0051; extends ADR-0044 to verification

## Context
Verification compares the text before the caret with the expected text exactly. Word changes text by itself: it makes the first letter of a sentence a capital once the Space comes, and types `’` for `'`. In the manual round
of 118, `ghbdtn␣` first in a line became `Привет␣`, and the second Backspace deleted a letter instead of undoing. In the middle of a sentence undo works.

The same exact comparison is behind the third Backspace (ADR-0051), the undo from the journal (ADR-0028), manual conversion, *accept typo fix* and every automatic correction. `cgfcb,j` first in a sentence stays as typed in Word
(034), most likely because Word capitalises it at the comma. By the same reasoning, not checked in Word, `gj'njve` (поэтому) stays wherever it is typed, as its `'` becomes `’`.

ADR-0044 already ignores the first letter's case for the deletion rule.

## Decision
1. **The text is the expected one** also where it differs only in
   - the case of its first letter (the first character of the expected text that is a letter);
   - which apostrophe it has: `'` (U+0027), `’` (U+2019) and `ʼ` (U+02BC) are one character, as in the lexicons, and so is `‘` (U+2018), which Word types for a `'` that starts a word (`'nj ltkfnm`, это делать: a pair, as `'nj` alone stays by the decision, not by verification).
2. **Everywhere verification is asked**, automatic corrections included. What must stand right before the text (ADR-0045, ADR-0064) stays as it is.
3. **Any other difference is a mismatch**, as before: another letter, the case of any other letter, another length.
4. The number of characters to delete does not change, as each change is one character for one. What is typed does not change either: an undo restores the text as typed (`ghbdtn`), and a correction types its own text, whose first letter
   the application may capitalise again.

## Consequences
- Undo works at a sentence start in Word, and after a word with an apostrophe.
- More automatic corrections happen in Word: those that ended in `VerifyMismatch` for one of these two reasons. The decision itself is unchanged: it is made from the keys, and the thresholds, vetoes and exceptions are the same.
- An application that capitalises a word while it is typed, and not again when it is replaced, shows the correction with a small letter.
- The journal's undo also accepts the corrected word with its first letter in the other case, right before the caret and standing alone.
