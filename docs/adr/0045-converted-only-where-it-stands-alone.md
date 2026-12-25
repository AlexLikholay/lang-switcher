# ADR-0045: A token is converted only where it is known to stand alone

Status: Accepted · 2026-12-20 (decisions of the user) · Amends ADR-0008 and ADR-0043, decision 3, and the decision of 2026-12-01 · Amended by ADR-0071
on the token after a buffer reset trigger (ticket 021)

## Context
Left open by ADR-0043: a token typed right after a buffer reset trigger counts as complete, though its keys may join text the
buffer never saw. Reproduced on the fake platform (ticket 035, `CaretPlacedTests`): `config` on the screen, then a click, a
navigation key, Delete, Escape, a function key, a key no layout map covers, a Ctrl, Alt or Win shortcut, foreign input or a
focus change, then `ghbdtn␣`, gives `configпривет␣` in all 11 cases. Verification does not notice: it asks only whether the
text before the caret *ends* with the token.

- An application that completes a word itself on Tab or Enter leaves the same join, with no reset trigger.
- The Windows verifier already reads one character more than the token, so asking whether it stands alone costs no read.
- Every ordinary application measured can be read (016, 071: Notepad, Word, Chrome, Edge, Firefox, Telegram, Slack, Discord,
  KeePassXC). VS Code's editor always mismatches. A field that cannot be read mostly has an unknown password status too, where
  nothing is corrected by default (ADR-0024).

## Decision

### 1. Where the text can be read: every token
Before any automatic conversion the verifier is asked whether the plan's expected text stands alone before the caret: white
space or the start of the text is right before it (`WordBeforeCaretIsAsync`). Other text there is a `Mismatch` and converts
nothing. This holds whatever came before the token, and for a retroactive pair as a whole. An undo, a manual conversion and
an accepted hint ask what they asked before: there the user chose the text.

### 2. Punctuation is no proof
A word typed right after a bracket or a quote that was already there stays as typed, as in ADR-0043. A bracket typed with the
word is part of the token, so `(ghbdtn␣` converts as before.

### 3. Where the text cannot be read, or the verifier gives no answer
A token is *unproved* when its first key came where the caret's surroundings are unknown: after a buffer reset trigger, a
focus change, or at the start. It is converted only on the verifier's `Ok`; without one it stays as typed
(`NoAction(VerifyUnavailable)`), in every threshold set.
- The token after the next word boundary is proved again: the boundary stands before it.
- The user's layout switch before a token's first key moves no caret, so it changes nothing.
- The count of ADR-0043 proves only that the token stands where the deleted one began: it is as proved as that one was.
- An unproved short word takes no part in a retroactive pair there; the long word may still convert alone.

### 4. What else an unproved token does
It is no incomplete token: it can be converted manually, gives typo hints and context-history labels, as before. None of these
changes text by itself. A token after a Backspace keeps ADR-0043's stricter rule.

## Consequences
- Keys joined to other text are no longer converted automatically in any field.
- Missed corrections, each still within reach of the manual conversion:
  - the first word after a bracket, a quote or a dash already there;
  - a word before which the application put something that is no white space by itself (a zero-width character, an emoji or a
    mention shown as an object);
  - in a field that cannot be read, the first word after each click, caret key, shortcut or focus change.
- Measured on the gate split (2026-12-20): with the verified sets and `pair` nothing changes. With `normal.unverified`, where
  every paragraph starts in a field of its own, correctable recall falls by 2.5 to 5.6 points (en→ru 99.8 → 95.5 %, ru→uk
  96.5 → 92.1 %), and wrong-language conversions en→ru rise from 0.15 to 0.46 per 10,000, below the 1 asked of the verified
  set: the first word no longer gives its label.
- No new read and no new latency. No threshold changes; the gates must stay green as they are.
- Tests that converted the first word of a field that cannot be read now type a word before it, or expect no action.
- Ticket 098 checks in real applications how often the new `Mismatch` stops a word that does stand alone.
