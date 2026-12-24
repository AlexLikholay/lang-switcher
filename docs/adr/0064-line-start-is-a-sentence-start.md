# ADR-0064: The start of a line is a sentence start

Status: Accepted · 2026-12-24 (ticket 120; decision of the user, after trying a prototype in Slack and Notepad) · Amends ADR-0056; ARCHITECTURE §5.4 step 2, §6, §15

## Context
ADR-0056 lets a word of the current language give way at a sentence start. Where the token buffer has nothing before the word, the text is read, and the word was a start only
with *nothing* before it in its field, "not even white space". In use that missed two starts (manual check of 120, Windows 11):

- **Slack:** in an empty field `vs␣` and `Lt nb&␣` stay as typed, while `lt nb&␣` converts. A conversion needs white space or nothing right before the word (ADR-0045), so Slack
  shows white space there. That it is a line break follows from the prototype, which accepts nothing else and works; the character itself was not looked at.
- **Notepad:** `Lt nb&␣` → `Де ти?␣`, Enter, the user's own switch back to US, `Lt nb&␣` stays. The switch resets the buffer, which forgets the Enter, and the line above is
  text before the word.

The buffer already takes a word right after Enter for a start. Only the reading was stricter.

## Decision
1. **The first word of a line is at a sentence start:** where the buffer has nothing before it, and the character right before it in the text read is a line break (LF, CR, the
   vertical tab of Word's manual line break, FF, NEL, U+2028, U+2029) or there is none. Any other white space is no start, as before.
2. **It ends no message.** ADR-0062 still asks for nothing at all before the first words: a new line after Shift+Enter is a line of the same message.
3. **One question for both:** `ITextVerifier.PlaceBeforeCaretAsync` answers `TextStart`, `LineStart`, `Elsewhere` or `Unknown` from the one read made before; it replaces
   `TextBeforeCaretIsAsync`. No reading is added.

## Consequences
- `vs␣` → `мы␣`, `vb␣` → `ми␣`, `Lt␣` → `Де␣`, `добрій␣` → `добрый␣`, and the pair of ADR-0056 work first in a line in Slack, and in any field after a click or the user's own switch.
- **In a code editor or a list** such a word first in a line converts too after a click there. Right after Enter it did already. The words are few: the lists of ADR-0056 and ADR-0063,
  and the pair's.
- **A message sent in Slack with the mouse, or left for another chat, is not seen to end** (decision 2 with the same line break): its history judges the next one, in the other chat too, as before this ADR. Reproduced by the user; ticket 124.
- EvalHarness types each document in an empty field, so its numbers do not change.

## Alternatives
- **Any white space before the word.** `hello  vs` after a click would be a start.
- **Only line breaks before the word, however many, as the start of the text.** Would serve ADR-0062 too, but needs a longer read, and does not help in Notepad.
- **Keep the Enter over the user's own switch.** Helps in Notepad only.
