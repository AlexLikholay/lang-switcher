# ADR-0062: The context history ends with the message

Status: Accepted · 2026-12-24 (ticket 121; decision of the user, on the measurement below) · Amends ADR-0007, ADR-0026, ADR-0038; ARCHITECTURE §5.4 steps 6, 8, §5.5, §6, §11.1

## Context
The context history belongs to a focus context and lasts 10 minutes. A messenger that has one input for every chat, or one chat written
in two languages, carries the language of one message into the next: after eight Ukrainian words and Enter, `ult ns&␣` stays as typed and
`lj,hsq ltym␣` becomes `добрій день␣` (reproduced on the real packs). The user decided on 2026-12-24 that Enter clears the history of the field.

Two questions were open: messages that Enter does not end, and what the *last manual layout* does once there is no history.

## Measurement before acceptance
A prototype on the gate split: its documents of 2 to 30 words as messages, ten in one field, each ended by Enter, of one language or of two in
turn; set `pair`, the committed packs' sources and thresholds, the engine's switches refused. "Last manual" is a switch the user made before the
first message. Wrong: conversions to a wrong language per 10,000 words. Recall: of correctable tokens.

**Typed on US, wrong / recall %:**

| Messages | Last manual | As it is | Enter clears the history | It ends the last manual layout's say too |
|---|---|---|---|---|
| uk between ru ones | none | 143.9 / 43.5 | 1.7 / 98.8 | the same |
| uk between ru ones | ru | 151.1 / 39.7 | **87.2** / 98.1 | 1.7 / 98.8 |
| ru between uk ones | none | 6.4 / 97.1 | 0.2 / 99.8 | the same |
| ru between uk ones | uk | 23.1 / 92.1 | **31.5** / 99.4 | 5.9 / 99.7 |
| uk only | ru | 25.3 / 96.3 | **77.7** / 98.0 | 9.8 / 98.8 |
| ru only | uk | 3.9 / 99.3 | **31.7** / 99.4 | 3.2 / 99.7 |
| uk only | uk | 0 / 99.9 | 0.9 / 99.7 | 1.0 / 99.0 |
| ru only | ru | 0 / 100.0 | 0.2 / 100.0 | 0.3 / 99.8 |

Clearing the history alone makes an old manual switch **worse**: it then decides every message anew. What is left in the last column is mostly the
first message of the field, before any Enter.

**Other directions, last manual none, recall % before → after** (no wrong conversion in any):

| | ru→uk | uk→ru | ru→en | uk→en |
|---|---|---|---|---|
| Between messages of the other Cyrillic language | 90.5 → 97.0 | 90.6 → 95.9 | – | – |
| Between ru / uk messages | – | – | 96.7 / 98.3 → 97.6 | 98.7 / 96.6 → 97.2 |
| Messages of one language only | 98.4 → 97.2 | 98.1 → 96.1 | 98.8 → 97.6 | 99.2 → 97.3 |

**The cost** is in the last row, and in one-language messages typed on US: en→uk 99.85 → 98.93 with 0 → 9 wrong conversions in 86,878 words,
en→ru 99.98 → 99.79 with 0 → 3 in 95,052. Each message is then judged as a first one is today. Changes of clean text: 1 before and after.

**The first word of a field.** 15 % (en), 21 % (ru) and 24 % (uk) of the messages begin with a word of one key (`я`, `а`, `I`), whose boundary the
gate does not hold, so the engine decides nothing there. Were only such a first word that is held looked at, uk between ru ones would stay at
19.6 wrong and 90.0 % (an emulation).

## Decision
1. **Enter ends the message,** held by the gate or not: once the token it ends was decided, and labelled, the history of its focus context is dropped.
   So the correction by Enter itself still reads the message's history.
2. **Shift+Enter and Tab end nothing.** Shift+Enter is a new line of the same message in most messengers. Tab leaves the field or indents.
   Ctrl+Enter is a shortcut and a buffer reset trigger, as before; decision 3 finds the message after it.
3. **A message Enter did not end is found by reading.** Where the token buffer has nothing before the first held token of a message but words
   of one key, and the text can be read, the verifier is asked before the decision whether they and the token are all the text before the caret
   (`TextBeforeCaretIsAsync`, ADR-0056). On `Ok` the message before is over, and the token is decided without its history. This covers a message sent
   with the mouse or Ctrl+Enter, another chat opened in the same element, and a text deleted whole. On any other answer everything stays as it is.
   It is asked only where there is something to end (a history, or a last manual layout with a say).
4. **The end of a message also ends the say of the last manual layout about the language,** in the tie-break and for identical texts, until the
   user's next switch. It still picks between two layouts of *one* language (Ukrainian and Ukrainian (Enhanced)), and selection conversion reads it as before.
5. **Labels of an ended message are gone:** an undo from the journal or a manual conversion after it finds none to remove or replace.
6. **EvalHarness gains the message mode of the measurement** (`eval run --messages`): reported, not gated.

No weight, threshold or gate limit changes. The gate types each document in a field of its own without Enter, so its numbers should stay as they are.

## Consequences
- Who writes Russian and Ukrainian in one messenger gets each message judged by itself.
- **In a document each paragraph starts afresh,** as Enter ends it too. That is the cost row above.
- The read costs nothing where it answers `Ok`: the correction needs no second one for the same text. Otherwise it is one read more (at most 30 ms,
  within the gate's 150 ms), for the first word after a click, a caret key or a shortcut.
- Where the text cannot be read, only Enter ends a message; the 10 minutes still hold.
- A word that is one text in both languages (`так`) first in a message converts with US kept, as at session start (ADR-0026).
- Whether Telegram, Viber and Chromium messengers give each chat an element of its own no longer decides anything: decision 3 covers both cases. The
  manual round still checks one of each.

## Alternatives
- **Keep the last manual layout's say.** The smallest change, but the middle column: a switch made an hour ago would decide each message.
- **Enter only, no reading.** Simpler; a message sent with the mouse still judges the next one.
- **Ask about a first word that is held only.** A little less code; misses the 15–24 % of messages that begin with a word of one key.
- **A setting,** or no history at all: not taken in the ticket (the targets of ADR-0023 are missed without it).
