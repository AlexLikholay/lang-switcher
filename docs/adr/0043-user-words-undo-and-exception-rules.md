# ADR-0043: The user's word overrides Evidence; an undo records no exception unless the user asks for it

Status: Accepted · 2026-12-20 (decisions of the user) · Amends ADR-0005, ADR-0013, ADR-0014, ADR-0025, ADR-0035 and the decision of
2026-12-01 on incomplete tokens (ticket 021)

## Context
Found by the user in ticket 091's manual round (2026-12-19), checked on the code and the real packs (2026-12-20):

- **A word of the user lexicon may stay as typed.** It is eligible, but still needs `T_act`. `фіваолдж` (`asdfjkl;` on US)
  has an Evidence of 11.25 in a field without history (`normal.verified` asks 10.75, `normal.unverified` 13), and 5.25 once
  the history holds English labels only, as the context prior weighs up to 6. Of 465 pairs of an out-of-lexicon word (the
  authored `oov-words`) and a layout, each word added to the user lexicon, `InsufficientEvidence` kept:

  | Context history | `normal.verified` | `normal.unverified` |
  |---|---|---|
  | none | 24, one of them `Ambiguous` (5 %) | 52, one of them `Ambiguous` (11 %) |
  | labels of the language typed in | 168 (36 %) | 285 (61 %) |

- **One undo forbids a word for good** (ADR-0013). Users delete a word to type it again, so ordinary words became exceptions.
- **A word typed again after a deletion is not converted.** A Backspace with no key of the token to take back leaves the next
  token incomplete, since its keys may join text the buffer never saw. The undo also labels the source language in the
  context history: in a field without other labels, en→uk conversions of ordinary words fall from 99.1 % to 96.6 %, ru→en
  from 99.5 % to 87.4 %.

## Decision

### 1. The user's word overrides Evidence
- A text candidate that is a word of the user lexicon (`manual` or `learned`) in one of its layouts' languages converts
  without reaching `T_act`, in every threshold set. The user chose the word, so its conversion is no false positive.
- Everything else holds: the token filter, the length rule, the veto, a word of another enabled language, exceptions, the
  Margin, the tie-break, the unseen twin, verification. A score that is not a number still converts nothing.
- Not for typo candidates, nor for the short word of a retroactive pair: there the user typed other keys than the word's.
- The weight of the user lexicon stays 10. Raising it (24 converts all 465 pairs) would also lift typo corrections into user
  words over their sets.

### 2. An undo only takes the correction back
- Backspace in the undo window restores the as-typed text and the layout, as before. By default it records **no exception**,
  neither a layout exception nor a typo exception.
- The correction's label is **removed** from the context history, not replaced by the source language: the same keys are then
  decided as they were the first time.

### 3. A word typed in place of a deleted one
A token whose keys follow a Backspace that took back no key of it stays *incomplete* unless one of these proves that it stands
alone:
- **By reading, where the text can be read:** before the conversion the verifier finds the token's text before the caret
  with white space or the start of the text right before it. Any other answer, `Unavailable` included, converts nothing.
  Such a token gives no typo hint and no context-history label.
- **By count, where it cannot be read:** the Backspaces deleted exactly the Space and the whole text of the previous token,
  itself complete, as it stood on screen. One more or one fewer proves nothing. Where the text can be read, the count does
  not replace the reading: an application may have added text of its own (a browser's address bar completes what is typed,
  and the first Backspace deletes the completion), which the count cannot know.

A token incomplete for another reason (a focus change, a layout switch within it, a fault) stays incomplete.

### 4. Two rules for automatic exceptions, both off by default
- **After N undos:** the N-th undo of the same correction records the exceptions an undo recorded until now (source `undo`).
  N is the user's, 1 to 10, 3 when the rule is turned on. The counters live **in memory only** (ADR-0027) and start again
  after a restart. Only undos count.
- **After a deletion in another way:** recorded at once, only when all of this holds:
  - the last correction's boundary was Space, and nothing was typed since, in the same focus;
  - the selection, read after the last input that could change it, is exactly the corrected word, with or without its Space;
  - the next input is Delete, a printable key, Ctrl+V or Shift+Insert.

  Several words, Ctrl+A over other text, a paste by mouse, a cut, a Backspace over the selection, a field that cannot be
  read, or a selection not read in time record nothing. The source is `undo`: the stored format does not change.
- **Typo corrections follow the same rules** with their typo exceptions. A combined correction records its layout exceptions,
  as its undo did (ADR-0035). Three ignored hints still record a typo exception.
- "Never like this" (tickets 085, 092) is the user's explicit choice and records at once, as before.
- The settings are fields of `UserSettings` (ticket 061); ticket 093 gives them their controls.

## Consequences
- A correction the user does not want comes back each time until the user turns the rule on or says "Never like this", whose
  window is ticket 092. The FP gates measure decisions without user data, so this ADR does not change them.
- Keys of a user word typed on purpose on another layout convert each time. None of the 24,985 tokens of the authored sets
  is such a case; corpora hold no user data, so golden cases guard the rule.
- The text verifier's port gains a question: whether the text stands alone before the caret.
- In fields whose text cannot be read (VS Code's editor gives other text), a word selected, deleted with Backspace and typed
  again stays as typed.
- Exceptions recorded before this ADR stay; no version was released.
- Delivered in two tickets: 033 (decisions 1–3, the rule of N undos, every setting but the deletion rule's) and 034 (the
  deletion rule, which must follow the selection on Windows).
- Not decided here: a token typed right after a click, Delete or a navigation key counts as complete, though it may join
  text next to the caret (ticket 021).
