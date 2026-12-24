# ADR-0065: A line break before the field is not the field's

Status: Accepted · 2026-12-24 (ticket 124; decision of the user, on the measurement below) · Amends ADR-0062, ADR-0064; ARCHITECTURE §6

## Context
ADR-0062 finds the end of a message that Enter did not end by reading: nothing may be before the first words. In Slack and Microsoft Teams that never holds, so a message
sent with the mouse, or left for another chat, judges the next one (reproduced by the user, 2026-12-24).

## Measurement before acceptance
A content-free probe on the dev machine (Windows 11, 2026-12-24): the text before the caret, read as the verifier reads it, beside the field's own text (UI Automation's
`DocumentRange` of the focused element).

| Application | Read before the first word | The field's own text before it | After Shift+Enter, own text before the word |
|---|---|---|---|
| Slack | LF, then the page's text | nothing | first line, LF |
| Microsoft Teams | LF, U+FFFC, LF, … of the page | nothing | first line, LF |
| Discord | LF, then the page's text | nothing (an empty field holds U+FEFF, gone with the first letter) | first line, LF |
| Telegram | nothing | nothing | first line, LF |
| Viber | nothing | nothing | first line, U+2029 |

- **The line break is not the field's.** In Chromium a text range moved back from the caret leaves its element and goes on into the page. Another chat gives the same picture.
- **Cost in Edge,** a field of 1 to 300 lines: comparing the range's start with the field's 0.1–0.6 ms at any length. Moving a range to the field's start 0.2–0.4 ms in a
  short field, up to 7.5 ms at 300 lines.
- **The comparison was wrong in Teams in 2 of 37 readings** (48 characters back into the page): it said "inside the field". That error keeps the history, as today.

## Decision
1. Where the character read right before the text is a line break, the reader compares the start of what it read with the start of the focused element's own text. If it
   lies before it, the text is read again from the element's start: nothing of the page is in it.
2. The answers of ADR-0064 then mean the field: `TextStart` in an empty Slack or Teams field, so the message before is over (ADR-0062), and `LineStart` after Shift+Enter.
3. A comparison that fails or says "inside" changes nothing: `LineStart`, as before.

## Consequences
- **No conversion becomes possible that was not:** a line break before a text already let it stand alone and start a sentence. Only the history of the message before ends.
- It holds for every Chromium field with the page's line break before it, without a list of applications.
- About 0.5 ms more for a word right after a line break, within the verifier's 30 ms; nothing for other words.
- An application whose own text range starts at the caret's line would show each line as a message of its own. None of the five does.

## Alternatives
- **Only line breaks before the word, however many, as the start of the text.** The page has other text before them; and it cannot tell a new line of the message.
- **Leave out the page's text before any word,** not only after a line break. Would also help a field right after its label (`Name:` and an input), but where an application
  reports its own text wrongly, a word joined to other text would look alone: a false positive.
- **Always read from the field's start.** Simpler, but slow in a long text.
- **A list of messengers.** Needs upkeep, and misses the others.
